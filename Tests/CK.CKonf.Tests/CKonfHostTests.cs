using CK.Core;
using CK.Setup;
using CK.TypeCache;
using NUnit.Framework;
using Shouldly;
using System;
using System.Collections.Generic;
using System.Linq;
using static CK.Testing.MonitorTestHelper;

namespace CK.CKonf.Tests;

// A configuration model and its analyzers (this test assembly references CK.CKonf.Abstractions: it is a CKonf assembly).
public sealed class SampleModel
{
    public IReadOnlyList<string> Names { get; init; } = [];
}

public sealed class SamplePlugin : ICKonfPlugin
{
    public void Register( ICKonfRegistry registry )
    {
        registry.AddAnalyzer<SampleModel>( new NamesAnalyzer() );
        registry.AddAnalyzer<SampleModel>( new FailingAnalyzer() );
        registry.AddAnalyzer<SampleModel>( new CountAnalyzer() );
    }

    // Each name is an entry: "Unknown" is unknown.
    sealed class NamesAnalyzer : ICKonfSectionAnalyzer
    {
        public void Analyze( IActivityMonitor monitor, CKonfSection section, CKonfReport report )
        {
            foreach( var c in section.Value.GetSection( "Names" ).GetChildren() )
            {
                bool unknown = c.Value == "Unknown";
                report.AddEntry( c.Path, "Name", state: unknown ? CKonfEntryState.Unknown : CKonfEntryState.Known );
                if( unknown ) report.AddProblem( c.Path, LogLevel.Error, $"'{c.Value}' is unknown: remove it.", CKonfReport.RemoveEntryFix );
            }
        }
    }

    sealed class FailingAnalyzer : ICKonfSectionAnalyzer
    {
        public void Analyze( IActivityMonitor monitor, CKonfSection section, CKonfReport report )
        {
            if( section.Value.GetSection( "Names" ).GetChildren().Any( c => c.Value == "Boom" ) ) throw new InvalidOperationException( "Boom!" );
        }
    }

    // Shares an object between the analyzers of the App.
    sealed class CountAnalyzer : ICKonfSectionAnalyzer
    {
        public void Analyze( IActivityMonitor monitor, CKonfSection section, CKonfReport report )
        {
            var shared = section.App.GetOrAdd( monitor, ( m, app ) => new Shared() );
            shared.Count++;
            report.AddPreview( "Count", $"{section.Value.GetSection( "Names" ).GetChildren().Count()} names, analysis {shared.Count}." );
        }
    }

    sealed class Shared
    {
        public int Count;
    }
}

// Not a plugin: no public parameterless constructor.
public sealed class BadPlugin : ICKonfPlugin
{
    public BadPlugin( int notAPlugin ) { }

    public void Register( ICKonfRegistry registry ) { }
}

public enum Color { Red, Green }

[AlsoRegisterType<Color>]
public partial interface IThing : IPoco
{
    string Name { get; set; }
}

[TestFixture]
public class CKonfHostTests
{
    static AssemblyCache.Result AnalyzeTestFolder()
    {
        var config = new EngineConfiguration();
        config.FirstBinPath.Path = TestHelper.BinFolder;
        config.FirstBinPath.DiscoverAssembliesFromPath = true;
        var result = AssemblyCache.Run( TestHelper.Monitor, config );
        result.Success.ShouldBeTrue();
        return result;
    }

    static CachedAssembly Find( AssemblyCache.Result r, string name ) => r.AssemblyCache.Assemblies.Values.Distinct().Single( a => a.Name == name );

    [Test]
    public void a_downstream_analyzer_refines_the_state_of_an_entry()
    {
        var report = new CKonfReport();
        report.AddEntry( "S:Types:0", "Type", "Command (Internal)." );
        report.SetEntryState( "S:Types:0", CKonfEntryState.Refused ).ShouldBeTrue();
        report.Entries.Single().ShouldBe( new CKonfEntry( "S:Types:0", "Type", "Command (Internal).", CKonfEntryState.Refused ) );
        report.SetEntryState( "S:Types:1", CKonfEntryState.Refused ).ShouldBeFalse();
    }

    [Test]
    public void a_downstream_analyzer_replaces_a_preview()
    {
        var report = new CKonfReport();
        report.AddPreview( "Commands", "A" );
        report.AddPreview( "Commands", "B" );
        report.AddPreview( "Other", "C" );
        report.RemovePreviews( "Commands" ).ShouldBe( 2 );
        report.AddPreview( "Commands", "A" );
        report.Previews.Select( p => (p.Group, p.Text) ).ShouldBe( [("Other", "C"), ("Commands", "A")] );
        report.RemovePreviews( "None" ).ShouldBe( 0 );
    }

    [Test]
    public void a_section_is_drawn_and_a_downstream_analyzer_replaces_the_drawing()
    {
        var report = new CKonfReport();
        report.Drawing.ShouldBeNull();
        report.Draw( CKonfShape.Database, "SQL Server" ).AddItem( "db", "default", "S:Db" );
        report.Drawing.ShouldNotBeNull().Size.ShouldBe( CKonfSize.Medium );
        report.Drawing.Items.ShouldBe( [new CKonfDrawingItem( CKonfShape.Database, "db", "default", "S:Db" )] );

        var cloud = report.Draw( CKonfShape.Cloud, "Azure", CKonfSize.Big );
        cloud.AddItem( CKonfShape.Queue, "invoices" );
        report.Drawing.ShouldBeSameAs( cloud );
        cloud.Items.ShouldBe( [new CKonfDrawingItem( CKonfShape.Queue, "invoices", null, null )] );
    }

    [Test]
    public void the_contract_and_the_assemblies_that_reference_it_are_CKonf_engines()
    {
        var r = AnalyzeTestFolder();
        Find( r, "CK.CKonf.Abstractions" ).Kind.ShouldBe( AssemblyKind.CKonf | AssemblyKind.Engine );
        Find( r, "CK.CKonf" ).Kind.ShouldBe( AssemblyKind.CKonf | AssemblyKind.Engine );
        Find( r, "CK.CKonf.Tests" ).Kind.ShouldBe( AssemblyKind.CKonf | AssemblyKind.Engine );
        // An engine is not a CKonf.
        Find( r, "CK.Poco.Engine" ).Kind.ShouldBe( AssemblyKind.Engine );
    }

    [Test]
    public void the_plugins_are_found_and_register_their_analyzers()
    {
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            var host = CKonfHost.Create( TestHelper.Monitor, AnalyzeTestFolder() );
            host.Plugins.Select( p => p.GetType() ).ShouldBe( [typeof( SamplePlugin )] );
            host.Models.ShouldBe( [typeof( SampleModel )] );
            host.GetAnalyzers( typeof( SampleModel ) ).Select( a => a.GetType().Name ).ShouldBe( ["NamesAnalyzer", "FailingAnalyzer", "CountAnalyzer"] );
            host.GetAnalyzers( typeof( string ) ).ShouldBeEmpty();
            texts.ShouldContain( "The configurator's plugin 'CK.CKonf.Tests.BadPlugin' has no public parameterless constructor: it is skipped." );
        }
    }

    [Test]
    public void the_App_has_the_types_of_its_BinPath_and_its_Poco_type_system()
    {
        var assemblies = AnalyzeTestFolder();
        var host = CKonfHost.Create( TestHelper.Monitor, assemblies );
        var engine = new EngineConfiguration();
        engine.FirstBinPath.Path = TestHelper.BinFolder;
        engine.FirstBinPath.Types.Add( typeof( IThing ) );
        var clientSet = new TypeSetConfiguration( "Client" );
        clientSet.Types.Add( typeof( IThing ) );
        engine.FirstBinPath.AddTypeSet( clientSet );
        var app = host.CreateApp( TestHelper.Monitor, "$App", Section( "Apps:$App", """{ "Name": "$App" }""" ), engine ).ShouldNotBeNull();
        // The named type sets of the BinPath, computed.
        app.BinPath.FindTypeSet( "Client" ).ShouldBeSameAs( clientSet );
        app.TypeSets["Client"].Select( t => t.Type ).ShouldContain( typeof( IThing ) );
        app.Name.ShouldBe( "$App" );
        app.Configuration["Name"].ShouldBe( "$App" );
        app.Types.Select( t => t.Type ).ShouldContain( typeof( IThing ) );
        app.Assemblies.Select( a => a.Name ).ShouldContain( "CK.CKonf.Tests" );

        var typeSystem = app.GetPocoTypeSystem( TestHelper.Monitor ).ShouldNotBeNull();
        typeSystem.FindByType<IPrimaryPocoType>( typeof( IThing ) ).ShouldNotBeNull();
        // The [AlsoRegisterType] of the types of the App are registered as the build does.
        typeSystem.FindByType( typeof( Color ) ).ShouldNotBeNull();
        // Built once.
        app.GetPocoTypeSystem( TestHelper.Monitor ).ShouldBeSameAs( typeSystem );
    }

    [Test]
    public void an_App_created_again_reuses_the_types_of_its_engine_configuration()
    {
        var host = CKonfHost.Create( TestHelper.Monitor, AnalyzeTestFolder() );
        static EngineConfiguration Engine( bool withColor )
        {
            var engine = new EngineConfiguration();
            engine.FirstBinPath.Path = TestHelper.BinFolder;
            engine.FirstBinPath.Types.Add( typeof( IThing ) );
            if( withColor ) engine.FirstBinPath.Types.Add( typeof( Color ) );
            return engine;
        }
        var app = host.CreateApp( TestHelper.Monitor, "$App", Section( "Apps:$App", """{ "V": 1 }""" ), Engine( false ) ).ShouldNotBeNull();
        var typeSystem = app.GetPocoTypeSystem( TestHelper.Monitor ).ShouldNotBeNull();
        var shared = app.GetOrAdd( TestHelper.Monitor, ( m, a ) => new object() );

        // An edit: the same engine configuration (another instance), another configuration.
        var edited = host.CreateApp( TestHelper.Monitor, "$App", Section( "Apps:$App", """{ "V": 2 }""" ), Engine( false ) ).ShouldNotBeNull();
        edited.Configuration["V"].ShouldBe( "2" );
        edited.Types.ShouldBeSameAs( app.Types );
        edited.GetPocoTypeSystem( TestHelper.Monitor ).ShouldBeSameAs( typeSystem );
        // The cache of the plugins depends on the configuration: it is new.
        edited.GetOrAdd( TestHelper.Monitor, ( m, a ) => new object() ).ShouldNotBeSameAs( shared );

        // Another engine configuration: other types.
        var other = host.CreateApp( TestHelper.Monitor, "$App", Section( "Apps:$App", "{}" ), Engine( true ) ).ShouldNotBeNull();
        other.GetPocoTypeSystem( TestHelper.Monitor ).ShouldNotBeSameAs( typeSystem );
    }

    [Test]
    public void the_analyzers_of_a_model_run_in_order_and_a_failing_one_is_an_error_of_the_section()
    {
        var host = CKonfHost.Create( TestHelper.Monitor, AnalyzeTestFolder() );
        var engine = new EngineConfiguration();
        engine.FirstBinPath.Path = TestHelper.BinFolder;
        var app = host.CreateApp( TestHelper.Monitor, "$App", Section( "Apps:$App", "{}" ), engine ).ShouldNotBeNull();

        var report = host.Analyze( TestHelper.Monitor, new CKonfSection( Section( "Apps:$App:Sample", """{ "Names": [ "A", "Unknown" ] }""" ), typeof( SampleModel ), null, app ) );
        report.Entries.ShouldBe( [new CKonfEntry( "Apps:$App:Sample:Names:0", "Name", null, CKonfEntryState.Known ),
                                  new CKonfEntry( "Apps:$App:Sample:Names:1", "Name", null, CKonfEntryState.Unknown )] );
        report.Problems.ShouldBe( [new CKonfProblem( "Apps:$App:Sample:Names:1", LogLevel.Error, "'Unknown' is unknown: remove it.", CKonfReport.RemoveEntryFix, null )] );
        report.Previews.Single().Text.ShouldBe( "2 names, analysis 1." );

        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            report = host.Analyze( TestHelper.Monitor, new CKonfSection( Section( "Apps:$App:Sample", """{ "Names": [ "Boom" ] }""" ), typeof( SampleModel ), null, app ) );
            report.Problems.Single().Message.ShouldBe( "The analyzer 'CK.CKonf.Tests.SamplePlugin.FailingAnalyzer' failed: Boom!" );
            report.HasError.ShouldBeTrue();
            texts.ShouldContain( "The analyzer 'CK.CKonf.Tests.SamplePlugin.FailingAnalyzer' failed on 'Apps:$App:Sample' (SampleModel)." );
        }
        // The analyzers after a failing one run, and the shared object of the App is the same.
        report.Previews.Single().Text.ShouldBe( "1 names, analysis 2." );
    }

    static ImmutableConfigurationSection Section( string path, string json )
    {
        var m = new MutableConfigurationSection( path );
        m.AddJson( json );
        return new ImmutableConfigurationSection( m );
    }
}
