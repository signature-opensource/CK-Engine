using CK.CodeGen;
using CK.Core;
using CK.TypeCache;
using CK.TypeSet;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.InteropServices;

namespace CK.Setup;

/// <summary>
/// Root generation context that contains all the applications to generate: the root scope of the ReaDI run, whose
/// <see cref="Apps"/> are its child scope instances.
/// </summary>
public sealed class GenContext
{
    readonly ImmutableArray<AppGenContext> _apps;
    readonly ImmutableConfigurationSection? _configuration;
    // The configurable real objects of the run (the unified group), null until computed, empty on error.
    IReadOnlyList<ConfigurableRealObject>? _realObjects;
    bool _realObjectsError;

    /// <summary>
    /// Initializes a new root context: one <see cref="AppGenContext"/> per group, with a new code workspace.
    /// This is called by the engine (CK.Engine) that runs the groups.
    /// </summary>
    /// <param name="typeGroups">The groups of the BinPaths: the first one is the unified one.</param>
    /// <param name="configuration">
    /// The configuration of the AppContext (the "ckonf.json" of its Builder as the Builder read it: see
    /// <c>AppContextConfiguration.Configuration</c>), null when there is none (a test, a "CKSetup.xml"): the configurable
    /// types then have their defaults. Each App finds its section in it (see <see cref="AppGenContext.Configuration"/>).
    /// </param>
    public GenContext( IReadOnlyList<BinPathTypeGroup> typeGroups, IConfiguration? configuration = null )
    {
        Throw.CheckNotNullArgument( typeGroups );
        _configuration = ConfigurationReading.ToSection( configuration );
        var apps = new AppGenContext[typeGroups.Count];
        for( int i = 0; i < apps.Length; ++i )
        {
            var g = typeGroups[i];
            // The purely unified group has no App; a group that unifies several BinPaths takes the first one's.
            var appSection = _configuration != null && !g.IsUnifiedPure
                                ? AppContextConfiguration.FindAppSection( _configuration, g.Configurations[0].Name )
                                : null;
            apps[i] = new AppGenContext( apps.Length, g, CodeWorkspace.Create(), i == 0 ? null : apps[0].Memory, appSection );
        }

        _apps = ImmutableCollectionsMarshal.AsImmutableArray( apps );
    }

    /// <summary>
    /// Gets the Application contexts to generate.
    /// </summary>
    public ImmutableArray<AppGenContext> Apps => _apps;

    /// <summary>
    /// Gets the configuration of the AppContext (the root of its "ckonf.json"), null when the run has none.
    /// <para>
    /// The handlers read the configuration of a configurable type with <see cref="TryReadConfiguration{TModel}"/>. The
    /// engine of a model whose configurable types have their own place (the features of the parties, their options) finds
    /// their sections itself (from <see cref="AppGenContext.Configuration"/>, with <c>ConfigurableTypePresence</c> and
    /// <c>ConfigurationModelReader</c>).
    /// </para>
    /// </summary>
    public ImmutableConfigurationSection? Configuration => _configuration;

    /// <summary>
    /// Reads the configuration of a configurable real object (<see cref="ConfigurableRealObjectAttribute"/>, its section
    /// <c>"RealObjects:Name"</c> at the root of the <see cref="Configuration"/>) or of an AppContext aspect
    /// (<see cref="AppContextAspectAttribute"/>, its section <c>"Aspects:Name"</c>): the Compile view of its model (only
    /// its <see cref="ConfigurationLevel.Compile"/> values are read, see <c>ConfigurationModelReader.TryReadCompileView</c>).
    /// <para>
    /// A configurable real object is its own model: the model is an instance of its most specialized type in the run (the
    /// only leaf class of the unified group derived from the decorated one, see <c>ConfigurableRealObjects</c>), that
    /// <typeparamref name="TModel"/> must accept. It has no activation: the model has its defaults without a section, it
    /// is null when the real object is in no App, its key can't be <c>false</c>.
    /// </para>
    /// <para>
    /// The model is null when the aspect is disabled: it is in no App, or the presence rule (<c>ConfigurableTypePresence</c>)
    /// says so (an Optional aspect without its key, a <c>false</c> key). Without configuration, the rule applies to an
    /// empty one: the model has its defaults, or is null for an Optional aspect.
    /// </para>
    /// </summary>
    /// <typeparam name="TModel">The configuration model of the aspect (the model parameter of its constructor).</typeparam>
    /// <param name="monitor">The monitor that receives the errors.</param>
    /// <param name="configurable">The aspect type.</param>
    /// <param name="model">The Compile view of the model, null when the aspect is disabled or on error.</param>
    /// <returns>True on success (enabled or not), false on error (an invalid value, a <c>false</c> Required aspect, not an AppContext aspect).</returns>
    public bool TryReadConfiguration<TModel>( IActivityMonitor monitor, ICachedType configurable, out TModel? model ) where TModel : class
    {
        Throw.CheckNotNullArgument( monitor );
        Throw.CheckNotNullArgument( configurable );
        model = null;
        if( configurable.Type.IsDefined( typeof( ConfigurableRealObjectAttribute ), inherit: true ) )
        {
            return TryReadRealObject( monitor, configurable, compileView: true, out model );
        }
        if( !configurable.TryGetConfigurableType( monitor, out var attr ) ) return false;
        if( attr is not AppContextAspectAttribute )
        {
            monitor.Error( $"'{configurable.CSharpName}' is not an AppContext aspect: the configuration of the AppContext configures the AppContext aspects only (an App reads its own configurable types)." );
            return false;
        }
        if( !_apps.Any( a => a.Contains( configurable ) ) ) return true;
        var options = ConfigurationReading.GetOptionNames( monitor, _apps.SelectMany( a => a.Group.ConfigurableTypes ).Distinct(), configurable.Type ).ToList();
        return ConfigurationReading.TryRead( monitor, configurable, _configuration, $"Aspects:{attr.Name}", attr.Activation, "AppContext aspect", attr.Name, options, out model );
    }

    /// <summary>
    /// Gets the configurable real objects of the run: the ones of the unified group (it holds the real objects of all the
    /// Apps), checked by <c>ConfigurableRealObjects.TryCollect</c> (their errors are logged once).
    /// </summary>
    /// <param name="monitor">The monitor that receives the errors.</param>
    /// <param name="realObjects">The configurable real objects of the run.</param>
    /// <returns>True on success, false on error.</returns>
    public bool TryGetRealObjects( IActivityMonitor monitor, out IReadOnlyList<ConfigurableRealObject> realObjects )
    {
        Throw.CheckNotNullArgument( monitor );
        if( _realObjects == null )
        {
            _realObjectsError = !ConfigurableRealObjects.TryCollect( monitor, _apps[0].Group.ConfiguredTypes.AllTypes.Select( t => t.Type ), out var r );
            _realObjects = _realObjectsError ? [] : r;
        }
        else if( _realObjectsError )
        {
            monitor.Error( "The configurable real objects of the run are invalid (see the previous errors)." );
        }
        realObjects = _realObjects;
        return !_realObjectsError;
    }

    bool TryReadRealObject<TModel>( IActivityMonitor monitor, ICachedType configurable, bool compileView, out TModel? model ) where TModel : class
    {
        model = null;
        if( !TryGetRealObject( monitor, configurable, typeof( TModel ), out var r ) ) return false;
        if( r == null ) return true;
        var key = _configuration?.TryGetSection( r.SectionPath );
        if( !ConfigurableTypePresence.TryGetPresence( monitor, key, TypeActivation.Required, "real object", r.Name, out _ ) ) return false;
        var path = key?.Path ?? (_configuration != null ? $"{_configuration.Path}:{r.SectionPath}" : r.SectionPath);
        if( !ConfigurationModelDescription.TryGet( r.Type, out var description, out var error ) )
        {
            monitor.Error( $"Invalid configuration model of the real object '{r.Name}'. {error}" );
            return false;
        }
        var collector = new UserMessageCollector( new CurrentCultureInfo( new TranslationService(), NormalizedCultureInfo.CodeDefault ) );
        var o = ConfigurationModelReader.TryRead( description, [ConfigurableTypePresence.GetSection( key )], path, collector, compileView: compileView );
        collector.DumpLogs( monitor );
        model = (TModel?)o;
        return o != null;
    }

    // Finds the configurable real object of a type (the decorated one or a specialization): null when it is in no App.
    bool TryGetRealObject( IActivityMonitor monitor, ICachedType configurable, Type modelType, out ConfigurableRealObject? realObject )
    {
        realObject = null;
        if( !TryGetRealObjects( monitor, out var all ) ) return false;
        realObject = all.FirstOrDefault( r => r.DecoratedType.IsAssignableFrom( configurable.Type ) );
        if( realObject != null && !modelType.IsAssignableFrom( realObject.Type ) )
        {
            monitor.Error( $"The real object '{realObject.Name}' is configured by its most specialized type '{realObject.Type.ToCSharpName()}' that is not a '{modelType.ToCSharpName()}'." );
            return false;
        }
        return true;
    }
}
