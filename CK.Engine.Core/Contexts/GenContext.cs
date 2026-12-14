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
    readonly IReadOnlyDictionary<string, string> _developmentSecrets;
    // The configurable real objects of the run (the unified group), null until computed.
    IReadOnlyList<ConfigurableType>? _realObjects;

    /// <summary>
    /// Initializes a new root context: one <see cref="AppGenContext"/> per group, with a new code workspace.
    /// This is called by the engine (CK.Engine) that runs the groups.
    /// </summary>
    /// <param name="typeGroups">The groups of the BinPaths: the first one is the unified one.</param>
    /// <param name="configuration">
    /// The configuration of the AppContext (the "ckonf.jsonc" of its Builder as the Builder read it: see
    /// <c>AppContextConfiguration.Configuration</c>), null when there is none (a test, a "CKSetup.xml"): the configurable
    /// types then have their defaults. Each App finds its section in it (see <see cref="AppGenContext.Configuration"/>).
    /// </param>
    /// <param name="developmentSecrets">
    /// The secrets of the development (the "#Dev/Secrets.json" of the solution, see
    /// <c>AppContextConfiguration.TryLoadDevSecrets</c>): the build-time reading of a configurable real object resolves
    /// the secrets that are not burnt with them (see <see cref="TryReadBuildConfiguration{T}"/>). None by default.
    /// </param>
    /// <param name="isDeploymentBuild">Whether the run is the build of a deployment (see <see cref="IsDeploymentBuild"/>).</param>
    public GenContext( IReadOnlyList<BinPathTypeGroup> typeGroups,
                       IConfiguration? configuration = null,
                       IReadOnlyDictionary<string, string>? developmentSecrets = null,
                       bool isDeploymentBuild = false )
    {
        Throw.CheckNotNullArgument( typeGroups );
        _configuration = ConfigurationReading.ToSection( configuration );
        _developmentSecrets = developmentSecrets ?? new Dictionary<string, string>();
        IsDeploymentBuild = isDeploymentBuild;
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
    /// Gets the configuration of the AppContext (the root of its "ckonf.jsonc"), null when the run has none.
    /// <para>
    /// The handlers read the configuration of a configurable real object with <see cref="TryReadConfiguration{T}"/>
    /// and <see cref="TryReadBuildConfiguration{T}"/>, the one of a configurable singleton with
    /// <see cref="AppGenContext.TryReadConfiguration{T}"/>. The engine of a model whose configurable types have their own
    /// place (the features of the parties, their options) finds their sections itself (from
    /// <see cref="AppGenContext.Configuration"/>, with <c>ConfigurableTypePresence</c> and <c>ConfigurationModelReader</c>).
    /// </para>
    /// </summary>
    public ImmutableConfigurationSection? Configuration => _configuration;

    /// <summary>
    /// Gets whether the run is the build of a deployment (a Builder generated for it, see <c>CentralDeployment</c>): it
    /// never acts on the external world of the development (a database) and never reads a secret that is not burnt.
    /// </summary>
    public bool IsDeploymentBuild { get; }

    /// <summary>
    /// Reads the configuration of a configurable real object (an <see cref="IConfigurableRealObject"/> named by its
    /// <see cref="ConfigurableRealObjectAttribute"/>; its section is the root key <c>"Name"</c> of the
    /// <see cref="Configuration"/>): the Compile view of its model (only its <see cref="ConfigurationLevel.Compile"/>
    /// values are read, see <c>ConfigurationModelReader.TryReadCompileView</c>), the source of the generated code.
    /// <para>
    /// A configurable real object is its own model: the model is an instance of its most specialized type in the run (the
    /// only leaf class of the unified group derived from the decorated one, see <see cref="TryGetRealObjects"/>). It has
    /// no activation: the model has its defaults without a section, it is null when no App holds
    /// <typeparamref name="T"/>, its key can't be <c>false</c>.
    /// </para>
    /// </summary>
    /// <typeparam name="T">The configurable real object: the decorated class or one of its specializations.</typeparam>
    /// <param name="monitor">The monitor that receives the errors.</param>
    /// <param name="model">The Compile view of the model, null when no App holds it or on error.</param>
    /// <returns>True on success (in the run or not), false on error (an invalid value, a <c>false</c> key, not a configurable real object).</returns>
    public bool TryReadConfiguration<T>( IActivityMonitor monitor, out T? model ) where T : class
    {
        Throw.CheckNotNullArgument( monitor );
        return TryReadRealObject( monitor, buildView: false, out model );
    }

    /// <summary>
    /// Reads the whole model of a configurable real object with the values of the build's environment, for an action on
    /// the external world at build time (the setup of a database): never a source of generated code (that is
    /// <see cref="TryReadConfiguration{T}"/>, the Compile view). The model is validated.
    /// <para>
    /// Its secrets (the handles of its section, <c>{ "$SECRET": "Name" }</c>) are resolved by the reading:
    /// <list type="bullet">
    ///   <item>a burnt value (a <c>[Compile]</c> secret, or a value locked to Compile by a <c>"$LOCK"</c>) is the one that
    ///   the builder burnt (the <c>CompiledValues</c> of the Apps: their secret is already resolved, in a development build
    ///   and in the build of a deployment);</item>
    ///   <item>a secret that is not burnt comes from the development secrets in a development build; it is an error in the
    ///   build of a deployment (<see cref="IsDeploymentBuild"/>: its value belongs to the deployed host). A missing
    ///   optional secret (<c>"$SECRET?"</c>) leaves its value absent.</item>
    /// </list>
    /// </para>
    /// </summary>
    /// <typeparam name="T">The configurable real object: the decorated class or one of its specializations.</typeparam>
    /// <param name="monitor">The monitor that receives the errors.</param>
    /// <param name="model">The whole model, null when no App holds it or on error.</param>
    /// <returns>True on success (in the run or not), false on error (an invalid value, a secret that can't be resolved...).</returns>
    public bool TryReadBuildConfiguration<T>( IActivityMonitor monitor, out T? model ) where T : class
    {
        Throw.CheckNotNullArgument( monitor );
        return TryReadRealObject( monitor, buildView: true, out model );
    }

    /// <summary>
    /// Gets the configurable real objects of the run: the ones of the unified group (it holds the real objects of all the
    /// Apps), checked by <c>ConfigurableTypes.TryCollect</c> (their errors are logged once). The
    /// <see cref="ConfigurableType.Type"/> of each one is its most specialized type in the AppContext; an App may hold a
    /// less specialized one (see <see cref="AppGenContext.TryGetConfigurableTypes"/>).
    /// </summary>
    /// <param name="monitor">The monitor that receives the errors.</param>
    /// <param name="realObjects">The configurable real objects of the run, ordered by their name.</param>
    /// <returns>True on success, false on error.</returns>
    public bool TryGetRealObjects( IActivityMonitor monitor, out IReadOnlyList<ConfigurableType> realObjects )
    {
        Throw.CheckNotNullArgument( monitor );
        if( !_apps[0].TryGetConfigurableTypes( monitor, out var all ) )
        {
            realObjects = [];
            return false;
        }
        realObjects = _realObjects ??= all.Where( c => c.Kind == ConfigurableTypeKind.RealObject ).ToArray();
        return true;
    }

    bool TryReadRealObject<T>( IActivityMonitor monitor, bool buildView, out T? model ) where T : class
    {
        model = null;
        if( !typeof( IConfigurableRealObject ).IsAssignableFrom( typeof( T ) ) )
        {
            monitor.Error( $"'{typeof( T ).ToCSharpName()}' is not a configurable real object (IConfigurableRealObject): the AppContext configures its real objects only (an App reads its configurable singletons)." );
            return false;
        }
        if( !TryGetRealObjects( monitor, out var all ) ) return false;
        var r = ConfigurationReading.Find( all, ConfigurableTypeKind.RealObject, typeof( T ) );
        if( r == null ) return true;
        Func<ImmutableConfigurationSection, ImmutableConfigurationSection?>? resolve = buildView
                                                                                        ? section => TryResolveSecrets( monitor, r, section, out var resolved ) ? resolved : null
                                                                                        : null;
        if( !ConfigurationReading.TryRead( monitor, r, _configuration, compileView: !buildView, resolve, out var o ) ) return false;
        model = (T?)o;
        return true;
    }

    // The section of a real object whose handles are replaced by their values (see TryReadBuildConfiguration).
    bool TryResolveSecrets( IActivityMonitor monitor, ConfigurableType r, ImmutableConfigurationSection section, out ImmutableConfigurationSection? resolved )
    {
        resolved = section;
        var values = section.AsEnumerable( makePathsRelative: true ).ToList();
        var handles = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
        // The development defaults of the handles, by the path of their value.
        var devDefaults = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
        foreach( var (relative, value) in values )
        {
            if( ConfigurationSecret.IsHandlePath( relative, out var valuePath ) ) handles.Add( valuePath );
            else if( value != null && ConfigurationSecret.IsDevDefaultPath( relative, out valuePath ) ) devDefaults[valuePath] = value;
        }
        if( handles.Count == 0 ) return true;
        bool success = true;
        var result = new List<KeyValuePair<string, string?>>();
        foreach( var (relative, value) in values )
        {
            if( !ConfigurationSecret.IsHandlePath( relative, out var valuePath, out var isOptional ) )
            {
                // The object of a handle is replaced by the value (its development default goes with it).
                if( (value != null || !handles.Contains( relative ))
                    && !(ConfigurationSecret.IsDevDefaultPath( relative, out var defaulted ) && handles.Contains( defaulted )) )
                {
                    result.Add( new( relative, value ) );
                }
                continue;
            }
            // The section of a real object is a root key of the host: its name.
            var hostPath = $"{r.Name}:{valuePath}";
            var name = value ?? "";
            // A burnt value: the builder resolved its secret (the development secrets or the folder of the deployment).
            var burnt = _apps.Where( a => !a.IsUnifiedPure )
                             .SelectMany( a => a.Group.Configurations )
                             .FirstOrDefault( b => b.CompiledValues.ContainsKey( hostPath ) );
            if( burnt != null )
            {
                if( burnt.CompiledValues[hostPath] is string v ) result.Add( new( valuePath, v ) );
                continue;
            }
            var where = $"\"{section.Path}:{valuePath}\" is the secret '{name}' that the build needs";
            if( IsDeploymentBuild )
            {
                monitor.Error( $"{where}: the build of a deployment never reads a secret (its value is given to the deployed host) unless it is burnt (a \"$LOCK\" to Compile)." );
                success = false;
                continue;
            }
            if( name.Contains( '{' ) )
            {
                monitor.Error( $"{where}: its name uses the placeholders of the instances of a fleet, and the build is the one of all its instances." );
                success = false;
                continue;
            }
            var secret = _developmentSecrets.FirstOrDefault( kv => kv.Key.Equals( name, StringComparison.OrdinalIgnoreCase ) ).Value;
            if( secret != null )
            {
                result.Add( new( valuePath, secret ) );
                continue;
            }
            // The development default of the handle: the lowest priority.
            if( devDefaults.TryGetValue( valuePath, out var devDefault ) )
            {
                monitor.Info( $"{where}: it is missing from \"#Dev/{ConfigurationSecret.DevFileName}\", its development default is used." );
                result.Add( new( valuePath, devDefault ) );
                continue;
            }
            if( isOptional ) continue;
            monitor.Error( $"{where}: its value is missing from \"#Dev/{ConfigurationSecret.DevFileName}\" (its root is the content of the \"{ConfigurationSecret.SectionName}\" section)." );
            success = false;
        }
        if( !success ) return false;
        var m = new MutableConfigurationSection( section.Path );
        m.Add( result );
        resolved = new ImmutableConfigurationSection( m );
        return true;
    }
}
