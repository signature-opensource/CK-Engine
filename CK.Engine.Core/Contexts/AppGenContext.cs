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
    // The configurable real objects and singletons of the App, null until computed, empty on error.
    IReadOnlyList<ConfigurableType>? _configurableTypes;
    bool _configurableTypesError;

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
    /// <c>"App"</c> for the single App of an AppContext, its App in <c>"Apps"</c> (keyed by its name) otherwise (a group that
    /// unifies several BinPaths has the section of the first one). Null without configuration and for the purely unified
    /// App.
    /// <para>
    /// The handlers read the configuration of a configurable singleton with <see cref="TryReadConfiguration{T}"/>. The
    /// engine of a model whose configurable types have their own place (the features of the parties, their options) finds
    /// their sections itself, from this one (with <c>ConfigurableTypePresence</c> and <c>ConfigurationModelReader</c>).
    /// </para>
    /// </summary>
    public ImmutableConfigurationSection? Configuration => _configuration;

    /// <summary>
    /// Gets the configurable real objects and the configurable singletons of this App (the configurable types without
    /// activation of its type set), checked by <c>ConfigurableTypes.TryCollect</c> (their errors are logged once). The
    /// <see cref="ConfigurableType.Type"/> of each one is its most specialized type in this App: its model here.
    /// </summary>
    /// <param name="monitor">The monitor that receives the errors.</param>
    /// <param name="configurableTypes">The configurable types of this App, ordered by their name.</param>
    /// <returns>True on success, false on error.</returns>
    public bool TryGetConfigurableTypes( IActivityMonitor monitor, out IReadOnlyList<ConfigurableType> configurableTypes )
    {
        Throw.CheckNotNullArgument( monitor );
        if( _configurableTypes == null )
        {
            _configurableTypesError = !ConfigurableTypes.TryCollect( monitor, _group.ConfiguredTypes.AllTypes.Select( t => t.Type ), out var all );
            _configurableTypes = _configurableTypesError ? [] : all;
        }
        else if( _configurableTypesError )
        {
            monitor.Error( $"The configurable real objects and singletons of '{_group.GroupName}' are invalid (see the previous errors)." );
        }
        configurableTypes = _configurableTypes;
        return !_configurableTypesError;
    }

    /// <summary>
    /// Reads the configuration of a configurable singleton of this App (an <see cref="IConfigurableSingletonAutoService"/>
    /// named by its <see cref="ConfigurableSingletonAttribute"/>): the Compile view of its model (only its
    /// <see cref="ConfigurationLevel.Compile"/> values are read, see <c>ConfigurationModelReader.TryReadCompileView</c>),
    /// from its section, the root key <c>"Name"</c> of the <see cref="Configuration"/>.
    /// <para>
    /// A configurable singleton is its own model: the model is an instance of its most specialized type in this App (the
    /// only leaf class of the App derived from the decorated one, see <see cref="TryGetConfigurableTypes"/>). It has no
    /// activation: it is enabled when the App contains it, with its defaults without a section (its key can't be
    /// <c>false</c>). The model is null when the App doesn't contain <typeparamref name="T"/>. Without configuration, the
    /// model has its defaults.
    /// </para>
    /// <para>
    /// A configurable real object is read by the <see cref="GenContext"/> (the AppContext configures it). The configurable
    /// packages (the features of the parties, the options) have their own place: the engine of their model reads them
    /// (see <see cref="Configuration"/>).
    /// </para>
    /// </summary>
    /// <typeparam name="T">The configurable singleton: the decorated class or one of its specializations.</typeparam>
    /// <param name="monitor">The monitor that receives the errors.</param>
    /// <param name="model">The Compile view of the model, null when the singleton is not in this App or on error.</param>
    /// <returns>True on success (in this App or not), false on error (an invalid value, a <c>false</c> key, a type that is not a configurable singleton).</returns>
    public bool TryReadConfiguration<T>( IActivityMonitor monitor, out T? model ) where T : class
    {
        Throw.CheckNotNullArgument( monitor );
        model = null;
        if( typeof( IConfigurableRealObject ).IsAssignableFrom( typeof( T ) ) )
        {
            monitor.Error( $"'{typeof( T ).ToCSharpName()}' is a configurable real object: it is configured by the AppContext, the GenContext reads it." );
            return false;
        }
        if( !typeof( IConfigurableSingletonAutoService ).IsAssignableFrom( typeof( T ) ) )
        {
            monitor.Error( $"'{typeof( T ).ToCSharpName()}' is not a configurable singleton (IConfigurableSingletonAutoService): it has no section in the App (a feature or an option is read by the engine of its model)." );
            return false;
        }
        if( !TryGetConfigurableTypes( monitor, out var all ) ) return false;
        var c = ConfigurationReading.Find( all, ConfigurableTypeKind.Singleton, typeof( T ) );
        if( c == null ) return true;
        if( !ConfigurationReading.TryRead( monitor, c, _configuration, compileView: true, null, out var o ) ) return false;
        model = (T?)o;
        return true;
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
