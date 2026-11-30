using CK.CodeGen;
using CK.Core;
using CK.Engine.ReaDI;
using CK.TypeCache;
using CK.TypeSet;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;

namespace CK.Setup;

/// <summary>
/// The App level generation context for a <see cref="BinPathTypeGroup"/>: a ReaDI scope under the <see cref="GenContext"/>.
/// The implementation of an engine attribute is called in an App only when the App contains the type that it decorates.
/// </summary>
public sealed class AppGenContext : IReaDIScope<GenContext>
{
    readonly int _appCount;
    readonly BinPathTypeGroup _group;
    readonly ICodeWorkspace _code;
    readonly IReadOnlyDictionary<object, object>? _unifiedMemory;
    readonly Dictionary<object, object> _memory;
    readonly ImmutableConfigurationSection? _configuration;

    internal AppGenContext( int appContextCount,
                            BinPathTypeGroup group,
                            ICodeWorkspace code,
                            IReadOnlyDictionary<object, object>? unifiedMemory,
                            ImmutableConfigurationSection? configuration )
    {
        _appCount = appContextCount;
        _group = group;
        _code = code;
        _unifiedMemory = unifiedMemory;
        _memory = new Dictionary<object, object>();
        _configuration = configuration;
    }

    /// <summary>
    /// Gets the section of this App in the configuration of the AppContext (<see cref="GenContext.Configuration"/>):
    /// <c>"App"</c> for the single App of an AppContext, the item of <c>"Apps"</c> of its BinPath otherwise (a group that
    /// unifies several BinPaths has the section of the first one). Null without configuration and for the purely unified
    /// App.
    /// <para>
    /// The handlers read the configuration of a configurable type with <see cref="TryReadConfiguration{TModel}"/>. The
    /// engine of a model whose configurable types have their own place (the features of the parties, their options) finds
    /// their sections itself, from this one (with <c>ConfigurableTypePresence</c> and <c>ConfigurationModelReader</c>).
    /// </para>
    /// </summary>
    public ImmutableConfigurationSection? Configuration => _configuration;

    /// <summary>
    /// Reads the configuration of a configurable type of this App: the Compile view of its model (only its
    /// <see cref="ConfigurationLevel.Compile"/> values are read, see <c>ConfigurationModelReader.TryReadCompileView</c>),
    /// from its section in the <see cref="Configuration"/>:
    /// <list type="bullet">
    ///     <item>a singleton (<see cref="ConfigurationSectionAttribute"/> "Name"): <c>"Singletons:Name"</c>; it has no
    ///     activation: it is enabled when the App contains it, with its defaults without a section (its key can't be <c>false</c>);</item>
    ///     <item>an App aspect (<see cref="AppAspectAttribute"/>): <c>"Aspects:Name"</c>, enabled by the presence rule
    ///     (<c>ConfigurableTypePresence</c>): an Optional aspect without its key, a <c>false</c> key are disabled.</item>
    /// </list>
    /// The other configurable types (the features of the parties, the options) have their own place: the engine of their
    /// model reads them (see <see cref="Configuration"/>). The model is null when the type is disabled (it is not in this
    /// App, or its key says so). Without configuration, the rule applies to an empty one: the model has its defaults, or is
    /// null for an Optional aspect.
    /// </summary>
    /// <typeparam name="TModel">The configuration model of the type (the model parameter of its constructor).</typeparam>
    /// <param name="monitor">The monitor that receives the errors.</param>
    /// <param name="configurable">The configurable type.</param>
    /// <param name="model">The Compile view of the model, null when the type is disabled or on error.</param>
    /// <returns>True on success (enabled or not), false on error (an invalid value, a <c>false</c> Required type, a type whose section is not the App's).</returns>
    public bool TryReadConfiguration<TModel>( IActivityMonitor monitor, ICachedType configurable, out TModel? model ) where TModel : class
    {
        Throw.CheckNotNullArgument( monitor );
        Throw.CheckNotNullArgument( configurable );
        model = null;
        if( !configurable.TryGetConfigurableType( monitor, out var attr ) ) return false;
        var singleton = configurable.Type.GetCustomAttribute<ConfigurationSectionAttribute>( inherit: false );
        if( singleton != null )
        {
            if( attr != null )
            {
                monitor.Error( $"'{configurable.CSharpName}' is a singleton ([ConfigurationSection( \"{singleton.Name}\" )]) and a configurable type ('{attr.Name}'): a type has one configuration." );
                return false;
            }
            if( string.IsNullOrWhiteSpace( singleton.Name ) || singleton.Name.Contains( ':' ) )
            {
                monitor.Error( $"Invalid [ConfigurationSection( \"{singleton.Name}\" )] on '{configurable.CSharpName}': a section is a key of the singletons of the App." );
                return false;
            }
            if( !Contains( configurable ) ) return true;
            return ConfigurationReading.TryRead( monitor, configurable, _configuration, $"Singletons:{singleton.Name}", TypeActivation.Required, "singleton", singleton.Name, null, out model );
        }
        if( attr is not AppAspectAttribute )
        {
            monitor.Error( attr == null
                            ? $"'{configurable.CSharpName}' is neither a singleton ([ConfigurationSection]) nor a configurable type: it has no configuration."
                            : $"The section of '{configurable.CSharpName}' ('{attr.Name}', [{attr.GetType().ToCSharpName()}]) is not a section of the App: the engine of its model reads it." );
            return false;
        }
        if( !Contains( configurable ) ) return true;
        var options = ConfigurationReading.GetOptionNames( monitor, _group.ConfigurableTypes, configurable.Type ).ToList();
        return ConfigurationReading.TryRead( monitor, configurable, _configuration, $"Aspects:{attr.Name}", attr.Activation, "App aspect", attr.Name, options, out model );
    }

    /// <summary>
    /// Gets the count of <see cref="AppGenContext"/> that must be built.
    /// </summary>
    public int AppCount => _appCount;

    /// <summary>
    /// The application (or group of similar applications) that is being built.
    /// </summary>
    public BinPathTypeGroup Group => _group;

    /// <summary>
    /// The target C# code workspace.
    /// </summary>
    public ICodeWorkspace Code => _code;

    /// <summary>
    /// Gets whether this context is the purely unified one.
    /// <para>
    /// A purely unified context has no IAutoService, only IPoco and IRealObject (it is not
    /// a real application): its <see cref="Code"/> is useless but its <see cref="Memory"/>
    /// becomes the <see cref="UnifiedMemory"/> of the other application contexts.
    /// </para>
    /// </summary>
    public bool IsUnifiedPure => _group.IsUnifiedPure;

    /// <summary>
    /// Gets whether this is the unified context: it is the first one to run and it is guaranteed to contain all
    /// the IPoco and IRealObject of all the other contexts. Its <see cref="UnifiedMemory"/> is null: its own
    /// <see cref="Memory"/> will be the unified's one of the other contexts.
    /// </summary>
    [MemberNotNullWhen( false, nameof( UnifiedMemory ) )]
    public bool IsUnified => _unifiedMemory == null;

    /// <summary>
    /// Gets the unified memory if this context is not the unified one, null otherwise.
    /// </summary>
    public IReadOnlyDictionary<object, object>? UnifiedMemory => _unifiedMemory;

    /// <summary>
    /// Gets this context's memory.
    /// <para>
    /// Using this as a shared context between participants is possible, but the real purpose of this memory is
    /// to become the <see cref="UnifiedMemory"/> of the other application contexts when this <see cref="IsUnified"/> is true.
    /// </para>
    /// </summary>
    public Dictionary<object, object> Memory => _memory;

    /// <summary>
    /// Gets whether the type is one of the types of this App (<see cref="BinPathTypeGroup.ConfiguredTypes"/>).
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>True if this App contains the type.</returns>
    public bool Contains( ICachedType type ) => _group.ConfiguredTypes.AllTypes.Contains( type );

    /// <summary>
    /// Overridden to return "App '<see cref="BinPathTypeGroup.GroupName"/>'".
    /// </summary>
    public override string ToString() => $"App '{_group.GroupName}'";
}
