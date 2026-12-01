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
    /// Reads the configuration of a singleton of this App (<see cref="ConfigurationSectionAttribute"/> "Name"): the
    /// Compile view of its model (only its <see cref="ConfigurationLevel.Compile"/> values are read, see
    /// <c>ConfigurationModelReader.TryReadCompileView</c>), from its section <c>"Singletons:Name"</c> in the
    /// <see cref="Configuration"/>. Its model is the model parameter of its constructor, or the singleton itself when it
    /// is a configuration model (an <see cref="IConfigurationModel"/>: its own model).
    /// <para>
    /// A singleton has no activation: it is enabled when the App contains it, with its defaults without a section (its
    /// key can't be <c>false</c>). The model is null when the App doesn't contain it. Without configuration, the model has
    /// its defaults. The other configurable types (the features of the parties, the options) have their own place: the
    /// engine of their model reads them (see <see cref="Configuration"/>).
    /// </para>
    /// </summary>
    /// <typeparam name="TModel">The configuration model of the singleton.</typeparam>
    /// <param name="monitor">The monitor that receives the errors.</param>
    /// <param name="configurable">The singleton type.</param>
    /// <param name="model">The Compile view of the model, null when the singleton is not in this App or on error.</param>
    /// <returns>True on success (in this App or not), false on error (an invalid value, a <c>false</c> key, a type that is not a singleton).</returns>
    public bool TryReadConfiguration<TModel>( IActivityMonitor monitor, ICachedType configurable, out TModel? model ) where TModel : class
    {
        Throw.CheckNotNullArgument( monitor );
        Throw.CheckNotNullArgument( configurable );
        model = null;
        if( configurable.Type.IsDefined( typeof( ConfigurableRealObjectAttribute ), inherit: true ) )
        {
            monitor.Error( $"'{configurable.CSharpName}' is a configurable real object: it is configured by the AppContext (\"{AppContextConfiguration.RealObjectsKey}\"), the GenContext reads it." );
            return false;
        }
        if( !configurable.TryGetConfigurableType( monitor, out var attr ) ) return false;
        var singleton = configurable.Type.GetCustomAttribute<ConfigurationSectionAttribute>( inherit: false );
        if( singleton == null )
        {
            monitor.Error( attr == null
                            ? $"'{configurable.CSharpName}' is not a singleton ([ConfigurationSection]): it has no configuration in the App."
                            : $"The section of '{configurable.CSharpName}' ('{attr.Name}', [{attr.GetType().ToCSharpName()}]) is not a section of the App: the engine of its model reads it." );
            return false;
        }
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
        return ConfigurationReading.TryRead( monitor, configurable, _configuration, $"{AppContextConfiguration.SingletonsKey}:{singleton.Name}", TypeActivation.Required, "singleton", singleton.Name, null, out model );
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
