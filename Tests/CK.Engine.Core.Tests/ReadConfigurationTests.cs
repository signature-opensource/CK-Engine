using CK.Core;
using CK.Engine.ReaDI;
using CK.Setup;
using CK.TypeSet;
using Microsoft.Extensions.Configuration;
using NUnit.Framework;
using Shouldly;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.Engine.Core.Tests;

[TestFixture]
public class ReadConfigurationTests
{
    // A configurable singleton: its own model, configured by its App.
    [ConfigurableSingleton( "Test" )]
    public class TestSettings : IConfigurableSingletonAutoService
    {
        [Compile]
        public string Name { get; init; } = "Default";

        [Compile]
        public int Count { get; init; } = 1;

        // Not a Compile value: never read by the Compile view.
        public string? Other { get; init; }
    }

    public class SpecializedSettings : TestSettings
    {
        [Compile]
        public int Level { get; init; } = 3;
    }

    // A configuration model that is not a configurable type.
    public sealed class PlainModel : IConfigurationModel
    {
        [Compile]
        public string Name { get; init; } = "Default";
    }

    // A configurable real object: its own model, configured by the AppContext.
    [ConfigurableRealObject( "Server" )]
    public class TestServer : IConfigurableRealObject
    {
        [Compile]
        public string Name { get; init; } = "Default";

        // Not a Compile value: never read by the Compile view.
        public string? Other { get; init; }

        // A secret: its type says it.
        public ConfigurationSecretValue? Secret { get; init; }

        public virtual void Validate( IConfigurationValidationContext context )
        {
            if( Other == "Invalid" ) context.Error( $"'{context.Path}:Other' is invalid." );
        }
    }

    public class SpecializedServer : TestServer
    {
        [Compile]
        public int Port { get; init; } = 80;
    }

    /// <summary>
    /// A handler that reads the configuration of the singleton in each App.
    /// </summary>
    [ReaDI]
    public sealed class Reader
    {
        public readonly List<TestSettings?> Models = new();

        [ReaDI]
        public void Read( IActivityMonitor monitor, AppGenContext app )
        {
            if( app.TryReadConfiguration<TestSettings>( monitor, out var model ) )
            {
                Models.Add( model );
            }
        }
    }

    static GenContext CreateGenContext( IConfiguration? configuration, params System.Type[] types )
    {
        var engine = new EngineConfiguration();
        foreach( var t in types ) engine.FirstBinPath.Types.Add( t );
        var groups = BinPathTypeGroup.Run( TestHelper.Monitor, engine ).ShouldNotBeNull();
        groups.Success.ShouldBeTrue();
        return new GenContext( groups.Groups, configuration );
    }

    static ImmutableConfigurationSection Ckonf( string json ) => ImmutableConfigurationSection.CreateFromJson( "ckonf", json );

    [Test]
    public async Task a_handler_reads_the_Compile_view_of_a_singleton_Async()
    {
        var gen = CreateGenContext( Ckonf( """
            { "App": { "Test": { "Name": "Configured", "Other": "Not read" } } }
            """ ), typeof( TestSettings ) );
        var reader = new Reader();
        var readi = new ReaDIEngine( gen.Apps[0].Group.TypeCache,
                                     gen,
                                     [new EngineCoreHandler(), reader],
                                     gen.Apps.SelectMany( a => a.Group.ConfiguredTypes.AllTypes ) )
        {
            DebugMode = true
        };
        (await readi.RunAsync( TestHelper.Monitor )).ShouldBeTrue();
        var model = reader.Models.ShouldHaveSingleItem().ShouldNotBeNull();
        model.Name.ShouldBe( "Configured" );
        model.Count.ShouldBe( 1, "The default." );
        model.Other.ShouldBeNull( "Only the Compile values are read." );
    }

    [TestCase( null )]
    [TestCase( """{ "App": {} }""" )]
    [TestCase( """{ "App": { "Test": true } }""" )]
    [TestCase( """{ "App": { "Test": {} } }""" )]
    public void a_singleton_without_section_has_its_defaults( string? json )
    {
        var gen = CreateGenContext( json != null ? Ckonf( json ) : null, typeof( TestSettings ) );
        gen.Apps[0].TryReadConfiguration<TestSettings>( TestHelper.Monitor, out var model ).ShouldBeTrue();
        model.ShouldNotBeNull().Name.ShouldBe( "Default" );
        model.Count.ShouldBe( 1 );
    }

    [Test]
    public void a_singleton_cannot_be_false()
    {
        var gen = CreateGenContext( Ckonf( """{ "App": { "Test": false } }""" ), typeof( TestSettings ) );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            gen.Apps[0].TryReadConfiguration<TestSettings>( TestHelper.Monitor, out var model ).ShouldBeFalse();
            model.ShouldBeNull();
            texts.ShouldContain( "The singleton 'Test' can't be false." );
        }
    }

    [Test]
    public void an_invalid_value_is_an_error()
    {
        var gen = CreateGenContext( Ckonf( """{ "App": { "Test": { "Count": "Not a number", "Unknown": 3 } } }""" ), typeof( TestSettings ) );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            gen.Apps[0].TryReadConfiguration<TestSettings>( TestHelper.Monitor, out var model ).ShouldBeFalse();
            model.ShouldBeNull();
            // The section of a singleton is a root key of its App.
            texts.ShouldContain( t => t.Contains( "ckonf:App:Test:Count" ) );
            texts.ShouldContain( t => t.Contains( "Unknown" ) );
        }
    }

    [Test]
    public void a_singleton_that_is_not_in_the_App_is_not_read()
    {
        var gen = CreateGenContext( Ckonf( """{ "App": { "Test": { "Name": "Configured" } } }""" ), typeof( TestServer ) );
        gen.Apps[0].TryReadConfiguration<TestSettings>( TestHelper.Monitor, out var model ).ShouldBeTrue();
        model.ShouldBeNull();
    }

    [Test]
    public void the_configuration_can_be_any_IConfiguration()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection( new Dictionary<string, string?>
        {
            ["Apps:0:Name"] = "$Other",
            ["Apps:0:Test:Name"] = "Other",
            // The test BinPath is "First": its App is "$First" (its .App project is "First.App").
            ["Apps:1:Name"] = "$First",
            ["Apps:1:Test:Name"] = "First"
        } ).Build();
        var gen = CreateGenContext( configuration, typeof( TestSettings ) );
        var app = gen.Apps[0];
        app.Group.Configurations[0].Name.ShouldBe( "First" );
        app.Configuration.ShouldNotBeNull().Path.ShouldBe( "ckonf:Apps:1" );
        app.TryReadConfiguration<TestSettings>( TestHelper.Monitor, out var model ).ShouldBeTrue();
        model.ShouldNotBeNull().Name.ShouldBe( "First" );
    }

    [Test]
    public void the_model_of_a_singleton_is_its_most_specialized_type_in_the_App()
    {
        var gen = CreateGenContext( Ckonf( """{ "App": { "Test": { "Name": "Configured", "Level": 5 } } }""" ),
                                    typeof( TestSettings ),
                                    typeof( SpecializedSettings ) );
        var app = gen.Apps[0];
        // The engine of the decorated type reads it: the instance is the specialization.
        app.TryReadConfiguration<TestSettings>( TestHelper.Monitor, out var model ).ShouldBeTrue();
        var specialized = model.ShouldBeOfType<SpecializedSettings>();
        specialized.Name.ShouldBe( "Configured" );
        specialized.Level.ShouldBe( 5 );
        // And so does the engine of the specialization.
        app.TryReadConfiguration<SpecializedSettings>( TestHelper.Monitor, out var same ).ShouldBeTrue();
        same.ShouldNotBeNull().Level.ShouldBe( 5 );

        // An App that holds the base only doesn't configure the specialization: its key is unknown.
        var baseOnly = CreateGenContext( Ckonf( """{ "App": { "Test": { "Name": "Configured" } } }""" ), typeof( TestSettings ) );
        baseOnly.Apps[0].TryReadConfiguration<SpecializedSettings>( TestHelper.Monitor, out var none ).ShouldBeTrue();
        none.ShouldBeNull();
        baseOnly.Apps[0].TryReadConfiguration<TestSettings>( TestHelper.Monitor, out model ).ShouldBeTrue();
        model.ShouldNotBeNull().GetType().ShouldBe( typeof( TestSettings ) );
    }

    [Test]
    public void an_App_reads_its_configurable_singletons_and_the_AppContext_its_real_objects()
    {
        var gen = CreateGenContext( null, typeof( TestSettings ), typeof( TestServer ) );
        var app = gen.Apps[0];
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            app.TryReadConfiguration<PlainModel>( TestHelper.Monitor, out _ ).ShouldBeFalse();
            texts.ShouldContain( t => t.Contains( "ReadConfigurationTests.PlainModel' is not a configurable singleton (IConfigurableSingletonAutoService)" ) );
            app.TryReadConfiguration<TestServer>( TestHelper.Monitor, out _ ).ShouldBeFalse();
            texts.ShouldContain( t => t.Contains( "is a configurable real object: it is configured by the AppContext" ) );
            gen.TryReadConfiguration<TestSettings>( TestHelper.Monitor, out _ ).ShouldBeFalse();
            texts.ShouldContain( t => t.Contains( "ReadConfigurationTests.TestSettings' is not a configurable real object (IConfigurableRealObject)" ) );
            gen.TryReadBuildConfiguration<PlainModel>( TestHelper.Monitor, out _ ).ShouldBeFalse();
        }
        // The configurable types of the App, and the real objects of the run.
        app.TryGetConfigurableTypes( TestHelper.Monitor, out var all ).ShouldBeTrue();
        all.Select( c => (c.Name, c.Kind) ).ShouldBe( [("Server", ConfigurableTypeKind.RealObject), ("Test", ConfigurableTypeKind.Singleton)] );
        gen.TryGetRealObjects( TestHelper.Monitor, out var realObjects ).ShouldBeTrue();
        realObjects.ShouldHaveSingleItem().Type.ShouldBe( typeof( TestServer ) );
    }

    [Test]
    public void a_configurable_real_object_is_read_by_the_GenContext()
    {
        var gen = CreateGenContext( Ckonf( """{ "Server": { "Name": "Configured", "Other": "Not read" }, "App": {} }""" ), typeof( TestServer ) );
        gen.TryReadConfiguration<TestServer>( TestHelper.Monitor, out var model ).ShouldBeTrue();
        model.ShouldNotBeNull().Name.ShouldBe( "Configured" );
        model.Other.ShouldBeNull( "Only the Compile values are read." );
    }

    [Test]
    public void the_model_of_a_real_object_is_its_most_specialized_type()
    {
        var gen = CreateGenContext( Ckonf( """{ "Server": { "Name": "Configured", "Port": 443 }, "App": {} }""" ),
                                    typeof( TestServer ),
                                    typeof( SpecializedServer ) );
        // The engine of the decorated type reads it: the instance is the specialization.
        gen.TryReadConfiguration<TestServer>( TestHelper.Monitor, out var model ).ShouldBeTrue();
        var specialized = model.ShouldBeOfType<SpecializedServer>();
        specialized.Name.ShouldBe( "Configured" );
        specialized.Port.ShouldBe( 443 );
        gen.TryReadConfiguration<SpecializedServer>( TestHelper.Monitor, out var same ).ShouldBeTrue();
        same.ShouldNotBeNull().Port.ShouldBe( 443 );
    }

    [TestCase( null )]
    [TestCase( """{ "App": {} }""" )]
    [TestCase( """{ "Server": true, "App": {} }""" )]
    public void a_real_object_without_section_has_its_defaults( string? json )
    {
        var gen = CreateGenContext( json != null ? Ckonf( json ) : null, typeof( TestServer ) );
        gen.TryReadConfiguration<TestServer>( TestHelper.Monitor, out var model ).ShouldBeTrue();
        model.ShouldNotBeNull().Name.ShouldBe( "Default" );
    }

    [Test]
    public void a_real_object_cannot_be_false_and_is_null_when_it_is_in_no_App()
    {
        var gen = CreateGenContext( Ckonf( """{ "Server": false, "App": {} }""" ), typeof( TestServer ) );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            gen.TryReadConfiguration<TestServer>( TestHelper.Monitor, out _ ).ShouldBeFalse();
            texts.ShouldContain( "The real object 'Server' can't be false." );
        }
        var without = CreateGenContext( Ckonf( """{ "Server": { "Name": "Configured" }, "App": {} }""" ), typeof( TestSettings ) );
        without.TryReadConfiguration<TestServer>( TestHelper.Monitor, out var model ).ShouldBeTrue();
        model.ShouldBeNull();
    }

    static GenContext CreateBuildContext( string json, IReadOnlyDictionary<string, string>? secrets, bool isDeploymentBuild, (string Path, string? Value)? burnt = null )
    {
        var engine = new EngineConfiguration();
        engine.FirstBinPath.Types.Add( typeof( TestServer ) );
        if( burnt is { } b ) engine.FirstBinPath.CompiledValues[b.Path] = b.Value;
        var groups = BinPathTypeGroup.Run( TestHelper.Monitor, engine ).ShouldNotBeNull();
        groups.Success.ShouldBeTrue();
        return new GenContext( groups.Groups, Ckonf( json ), secrets, isDeploymentBuild );
    }

    [Test]
    public void the_build_reading_reads_the_whole_model_and_resolves_its_secrets()
    {
        const string json = """{ "Server": { "Name": "Configured", "Other": "Read", "Secret": { "$SECRET": "Server:Key" } }, "App": {} }""";
        var gen = CreateBuildContext( json, new Dictionary<string, string> { { "server:key", "dev-value" } }, false );
        gen.TryReadBuildConfiguration<TestServer>( TestHelper.Monitor, out var model ).ShouldBeTrue();
        model.ShouldNotBeNull().Name.ShouldBe( "Configured" );
        model.Other.ShouldBe( "Read" );
        model.Secret.ShouldNotBeNull().Value.ShouldBe( "dev-value" );
        // The Compile view is the source of the generated code: the secret is not read.
        gen.TryReadConfiguration<TestServer>( TestHelper.Monitor, out var compileView ).ShouldBeTrue();
        compileView.ShouldNotBeNull().Secret.ShouldBeNull();
        compileView.Other.ShouldBeNull();
    }

    [Test]
    public void a_burnt_secret_is_read_from_the_compiled_values_also_in_a_deployment_build()
    {
        const string json = """{ "Server": { "Secret": { "$SECRET": "Server:Key" } }, "App": {} }""";
        // The path of a burnt value is its path in the host: the section of a real object is a root key.
        var gen = CreateBuildContext( json, null, isDeploymentBuild: true, burnt: ("Server:Secret", "burnt-value") );
        gen.IsDeploymentBuild.ShouldBeTrue();
        gen.TryReadBuildConfiguration<TestServer>( TestHelper.Monitor, out var model ).ShouldBeTrue();
        model.ShouldNotBeNull().Secret.ShouldNotBeNull().Value.ShouldBe( "burnt-value" );
    }

    [TestCase( true, "the build of a deployment never reads a secret" )]
    [TestCase( false, "its value is missing from \"#Dev/" )]
    public void a_secret_that_is_not_burnt_is_a_development_secret( bool isDeploymentBuild, string expected )
    {
        const string json = """{ "Server": { "Secret": { "$SECRET": "Server:Key" } }, "App": {} }""";
        var gen = CreateBuildContext( json, new Dictionary<string, string> { { "Other", "x" } }, isDeploymentBuild );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            gen.TryReadBuildConfiguration<TestServer>( TestHelper.Monitor, out var model ).ShouldBeFalse();
            model.ShouldBeNull();
            texts.ShouldContain( t => t.Contains( "\"ckonf:Server:Secret\" is the secret 'Server:Key' that the build needs" ) && t.Contains( expected ) );
        }
    }

    [Test]
    public void the_development_build_uses_the_development_default_of_a_missing_secret()
    {
        const string json = """{ "Server": { "Secret": { "$SECRET": "Server:Key", "$DEV_DEFAULT": "default-value" } }, "App": {} }""";
        var gen = CreateBuildContext( json, null, false );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            gen.TryReadBuildConfiguration<TestServer>( TestHelper.Monitor, out var model ).ShouldBeTrue();
            model.ShouldNotBeNull().Secret.ShouldNotBeNull().Value.ShouldBe( "default-value" );
            texts.ShouldContain( t => t.Contains( "is missing from \"#Dev/Secrets.json\", its development default is used." ) );
        }
        // A development secret wins.
        gen = CreateBuildContext( json, new Dictionary<string, string> { { "Server:Key", "dev-value" } }, false );
        gen.TryReadBuildConfiguration<TestServer>( TestHelper.Monitor, out var given ).ShouldBeTrue();
        given.ShouldNotBeNull().Secret.ShouldNotBeNull().Value.ShouldBe( "dev-value" );
        // A deployment build never uses it.
        gen = CreateBuildContext( json, null, isDeploymentBuild: true );
        gen.TryReadBuildConfiguration<TestServer>( TestHelper.Monitor, out _ ).ShouldBeFalse();
    }

    [Test]
    public void the_build_reading_validates_the_model_and_an_optional_secret_may_be_missing()
    {
        var gen = CreateBuildContext( """{ "Server": { "Other": "Invalid" }, "App": {} }""", null, false );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            gen.TryReadBuildConfiguration<TestServer>( TestHelper.Monitor, out _ ).ShouldBeFalse();
            texts.ShouldContain( t => t.Contains( "'ckonf:Server:Other' is invalid." ) );
        }
        var optional = CreateBuildContext( """{ "Server": { "Secret": { "$SECRET?": "Server:Key" } }, "App": {} }""", null, false );
        optional.TryReadBuildConfiguration<TestServer>( TestHelper.Monitor, out var model ).ShouldBeTrue();
        model.ShouldNotBeNull().Secret.ShouldBeNull();
    }
}
