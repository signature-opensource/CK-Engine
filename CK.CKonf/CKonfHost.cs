using CK.Core;
using CK.TypeCache;
using CK.TypeSet;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;

namespace CK.Setup;

/// <summary>
/// The host of the configurator's plugins (see <see cref="ICKonfPlugin"/>): it finds them in the CKonf assemblies of an
/// assembly analysis, computes the context of an App as the build does (<see cref="CreateApp"/>) and runs the analyzers
/// of a section (<see cref="Analyze"/>).
/// <para>
/// The configurator's worker runs the host and the plugins of the profile of the edited solution: their rules are the
/// ones of the packages that the solution uses.
/// </para>
/// </summary>
public sealed class CKonfHost
{
    readonly IReadOnlyList<ICKonfPlugin> _plugins;
    readonly Dictionary<Type, List<ICKonfSectionAnalyzer>> _analyzers;
    // The types of the Apps by engine configuration (its Xml), the last ones created (see CreateApp).
    readonly Dictionary<string, CKonfAppTypes> _types;
    readonly Queue<string> _typesOrder;

    /// <summary>
    /// The number of engine configurations whose types (<see cref="CreateApp"/>) are kept: 8.
    /// </summary>
    public const int TypesCacheSize = 8;

    CKonfHost( List<ICKonfPlugin> plugins, Dictionary<Type, List<ICKonfSectionAnalyzer>> analyzers )
    {
        _plugins = plugins;
        _analyzers = analyzers;
        _types = new Dictionary<string, CKonfAppTypes>( StringComparer.Ordinal );
        _typesOrder = new Queue<string>();
    }

    /// <summary>
    /// Gets the plugins, in the dependency order of their assemblies.
    /// </summary>
    public IReadOnlyList<ICKonfPlugin> Plugins => _plugins;

    /// <summary>
    /// Gets the configuration models that have analyzers.
    /// </summary>
    public IReadOnlyCollection<Type> Models => _analyzers.Keys;

    /// <summary>
    /// Gets the analyzers of a configuration model, in the dependency order of their assemblies (empty when it has none).
    /// </summary>
    /// <param name="model">The configuration model.</param>
    /// <returns>Its analyzers.</returns>
    public IReadOnlyList<ICKonfSectionAnalyzer> GetAnalyzers( Type model ) => _analyzers.TryGetValue( model, out var a ) ? a : [];

    /// <summary>
    /// Creates the host of the plugins of the CKonf assemblies of an assembly analysis (<see cref="AssemblyKind.CKonf"/>):
    /// each public class of these assemblies that implements <see cref="ICKonfPlugin"/> and has a public parameterless
    /// constructor is created and registers its analyzers. A plugin that fails is an error and is skipped.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="assemblies">The assembly analysis (the folder of the worker).</param>
    /// <returns>The host.</returns>
    public static CKonfHost Create( IActivityMonitor monitor, AssemblyCache.Result assemblies )
    {
        Throw.CheckNotNullArgument( monitor );
        Throw.CheckNotNullArgument( assemblies );
        var plugins = new List<ICKonfPlugin>();
        var analyzers = new Dictionary<Type, List<ICKonfSectionAnalyzer>>();
        using( monitor.OpenInfo( "Discovering the configurator's plugins." ) )
        {
            var registry = new Registry( analyzers );
            foreach( var a in OrderByDependencies( assemblies.AssemblyCache.Assemblies.Values.Distinct().Where( a => a.Kind.IsCKonf() ) ) )
            {
                foreach( var t in GetExportedTypes( monitor, a.Assembly ) )
                {
                    if( !t.IsClass || t.IsAbstract || t.IsGenericTypeDefinition || !typeof( ICKonfPlugin ).IsAssignableFrom( t ) ) continue;
                    if( t.GetConstructor( Type.EmptyTypes ) == null )
                    {
                        monitor.Error( $"The configurator's plugin '{t.ToCSharpName()}' has no public parameterless constructor: it is skipped." );
                        continue;
                    }
                    try
                    {
                        var plugin = (ICKonfPlugin)Activator.CreateInstance( t )!;
                        plugin.Register( registry );
                        plugins.Add( plugin );
                    }
                    catch( Exception ex )
                    {
                        monitor.Error( $"The configurator's plugin '{t.ToCSharpName()}' failed: it is skipped.", ex );
                    }
                }
            }
            monitor.CloseGroup( $"{plugins.Count} plugins, {analyzers.Values.Sum( l => l.Count )} analyzers of {analyzers.Count} models." );
        }
        return new CKonfHost( plugins, analyzers );

        static IEnumerable<Type> GetExportedTypes( IActivityMonitor monitor, Assembly a )
        {
            try
            {
                return a.GetExportedTypes();
            }
            catch( ReflectionTypeLoadException ex )
            {
                monitor.Warn( $"Some types of '{a.GetName().Name}' can't be loaded: they are skipped.", ex );
                return ex.Types.OfType<Type>();
            }
        }
    }

    // The CKonf assemblies, each one after the ones it references (at any depth), then by name.
    static List<CachedAssembly> OrderByDependencies( IEnumerable<CachedAssembly> assemblies )
    {
        var set = new HashSet<CachedAssembly>( assemblies );
        var result = new List<CachedAssembly>( set.Count );
        var visited = new HashSet<CachedAssembly>();
        foreach( var a in set.OrderBy( a => a.Name, StringComparer.Ordinal ) ) Visit( a );
        return result;

        void Visit( CachedAssembly a )
        {
            if( !visited.Add( a ) ) return;
            foreach( var r in a.RawReferencedAssemblies.OrderBy( r => r.Name, StringComparer.Ordinal ) )
            {
                Visit( r );
            }
            if( set.Contains( a ) ) result.Add( a );
        }
    }

    sealed class Registry : ICKonfRegistry
    {
        readonly Dictionary<Type, List<ICKonfSectionAnalyzer>> _analyzers;

        public Registry( Dictionary<Type, List<ICKonfSectionAnalyzer>> analyzers ) => _analyzers = analyzers;


        public void AddAnalyzer<TModel>( ICKonfSectionAnalyzer analyzer ) where TModel : class
        {
            Throw.CheckNotNullArgument( analyzer );
            if( !_analyzers.TryGetValue( typeof( TModel ), out var list ) )
            {
                list = new List<ICKonfSectionAnalyzer>();
                _analyzers.Add( typeof( TModel ), list );
            }
            list.Add( analyzer );
        }
    }

    /// <summary>
    /// Creates the context of an App: its types are computed as the build computes them, by the
    /// <see cref="BinPathTypeGroup"/> of a configuration that has the BinPath of the App (its folder, its packages, its
    /// exclusions, its type sets).
    /// <para>
    /// The types and the Poco type system are kept for the same engine configuration (the last <see cref="TypesCacheSize"/>
    /// ones): an App created again with another configuration (an edit) reuses them. Its cache for the plugins
    /// (<see cref="ICKonfApp.GetOrAdd{T}"/>) is new: what the plugins compute depends on the configuration.
    /// </para>
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="name">The name of the App ("$Front").</param>
    /// <param name="configuration">The configuration of the App in the edited view.</param>
    /// <param name="engineConfiguration">The engine configuration that has the single BinPath of the App.</param>
    /// <param name="assemblies">A previous analysis of the assemblies of the same BinPath, to reuse.</param>
    /// <returns>The App, null on error.</returns>
    public ICKonfApp? CreateApp( IActivityMonitor monitor,
                                 string name,
                                 ImmutableConfigurationSection configuration,
                                 EngineConfiguration engineConfiguration,
                                 AssemblyCache.Result? assemblies = null )
    {
        Throw.CheckNotNullArgument( monitor );
        Throw.CheckNotNullOrWhiteSpaceArgument( name );
        Throw.CheckNotNullArgument( configuration );
        Throw.CheckNotNullArgument( engineConfiguration );
        Throw.CheckArgument( "The engine configuration has the single BinPath of the App.", engineConfiguration.BinPaths.Count == 1 );
        var key = engineConfiguration.ToXml().ToString( SaveOptions.DisableFormatting );
        lock( _types )
        {
            if( _types.TryGetValue( key, out var types ) ) return new CKonfApp( name, configuration, types );
        }
        using( monitor.OpenInfo( $"Computing the types of the App '{name}'." ) )
        {
            var groups = BinPathTypeGroup.Run( monitor, engineConfiguration, assemblies );
            if( groups == null || !groups.Success ) return null;
            var types = new CKonfAppTypes( groups.Groups.Single() );
            lock( _types )
            {
                if( _types.TryAdd( key, types ) )
                {
                    _typesOrder.Enqueue( key );
                    if( _typesOrder.Count > TypesCacheSize ) _types.Remove( _typesOrder.Dequeue() );
                }
                else types = _types[key];
            }
            return new CKonfApp( name, configuration, types );
        }
    }

    /// <summary>
    /// Runs the analyzers of the model of a section, in the dependency order of their assemblies. An analyzer that throws
    /// adds an error to the report (the others run).
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="section">The section to analyze.</param>
    /// <returns>The report (empty when the model has no analyzer).</returns>
    public CKonfReport Analyze( IActivityMonitor monitor, CKonfSection section )
    {
        Throw.CheckNotNullArgument( monitor );
        Throw.CheckNotNullArgument( section );
        var report = new CKonfReport();
        foreach( var analyzer in GetAnalyzers( section.Model ) )
        {
            try
            {
                analyzer.Analyze( monitor, section, report );
            }
            catch( Exception ex )
            {
                var name = analyzer.GetType().ToCSharpName();
                monitor.Error( $"The analyzer '{name}' failed on {section}.", ex );
                report.AddProblem( section.Path, LogLevel.Error, $"The analyzer '{name}' failed: {ex.Message}" );
            }
        }
        return report;
    }
}
