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
    public sealed class TestModel : IConfigurationModel
    {
        [Compile]
        public string Name { get; init; } = "Default";

        [Compile]
        public int Count { get; init; } = 1;

        // Not a Compile value: never read by the Compile view.
        public string? Other { get; init; }
    }

    [ConfigurationSection( "Test" )]
    public sealed class TestSingleton
    {
        public TestSingleton( TestModel configuration ) => Configuration = configuration;

        public TestModel Configuration { get; }
    }

    // A singleton that is its own model.
    [ConfigurationSection( "Self" )]
    public sealed class SelfModel : IConfigurationModel
    {
        [Compile]
        public string Name { get; init; } = "Default";

        // Not a Compile value: never read by the Compile view.
        public string? Other { get; init; }
    }

    // A configurable real object: its own model, configured by the AppContext.
    [ConfigurableRealObject( "Server" )]
    public class TestServer : IRealObject, IConfigurationModel
    {
        [Compile]
        public string Name { get; init; } = "Default";

        // Not a Compile value: never read by the Compile view.
        public string? Other { get; init; }

        [ConfigurationSecret]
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

    [ConfigurationSection( "Own" )]
    public sealed class WithOwnProperties
    {
        [Run]
        public int Value { get; set; }
    }

    /// <summary>
    /// A handler that reads the configuration of the singleton in each App.
    /// </summary>
    [ReaDI]
    public sealed class Reader
    {
        public readonly List<TestModel?> Models = new();

        [ReaDI]
        public void Read( IActivityMonitor monitor, AppGenContext app )
        {
            if( app.TryReadConfiguration<TestModel>( monitor, app.Group.TypeCache.Get( typeof( TestSingleton ) ), out var model ) )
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
            { "App": { "Singletons": { "Test": { "Name": "Configured", "Other": "Not read" } } } }
            """ ), typeof( TestSingleton ) );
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
    [TestCase( """{ "App": { "Singletons": { "Test": true } } }""" )]
    [TestCase( """{ "App": { "Singletons": { "Test": {} } } }""" )]
    public void a_singleton_without_section_has_its_defaults( string? json )
    {
        var gen = CreateGenContext( json != null ? Ckonf( json ) : null, typeof( TestSingleton ) );
        var app = gen.Apps[0];
        app.TryReadConfiguration<TestModel>( TestHelper.Monitor, app.Group.TypeCache.Get( typeof( TestSingleton ) ), out var model ).ShouldBeTrue();
        model.ShouldNotBeNull().Name.ShouldBe( "Default" );
        model.Count.ShouldBe( 1 );
    }

    [Test]
    public void a_singleton_cannot_be_false()
    {
        var gen = CreateGenContext( Ckonf( """{ "App": { "Singletons": { "Test": false } } }""" ), typeof( TestSingleton ) );
        var app = gen.Apps[0];
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            app.TryReadConfiguration<TestModel>( TestHelper.Monitor, app.Group.TypeCache.Get( typeof( TestSingleton ) ), out var model ).ShouldBeFalse();
            model.ShouldBeNull();
            texts.ShouldContain( "The singleton 'Test' is required: it can't be false." );
        }
    }

    [Test]
    public void an_invalid_value_is_an_error()
    {
        var gen = CreateGenContext( Ckonf( """{ "App": { "Singletons": { "Test": { "Count": "Not a number", "Unknown": 3 } } } }""" ), typeof( TestSingleton ) );
        var app = gen.Apps[0];
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            app.TryReadConfiguration<TestModel>( TestHelper.Monitor, app.Group.TypeCache.Get( typeof( TestSingleton ) ), out var model ).ShouldBeFalse();
            model.ShouldBeNull();
            texts.ShouldContain( t => t.Contains( "ckonf:App:Singletons:Test:Count" ) );
            texts.ShouldContain( t => t.Contains( "Unknown" ) );
        }
    }

    [Test]
    public void a_type_that_is_not_in_the_App_is_disabled()
    {
        var gen = CreateGenContext( Ckonf( """{ "App": { "Singletons": { "Test": { "Name": "Configured" } } } }""" ), typeof( TestServer ) );
        var app = gen.Apps[0];
        app.TryReadConfiguration<TestModel>( TestHelper.Monitor, app.Group.TypeCache.Get( typeof( TestSingleton ) ), out var model ).ShouldBeTrue();
        model.ShouldBeNull();
    }

    [Test]
    public void the_configuration_can_be_any_IConfiguration()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection( new Dictionary<string, string?>
        {
            ["Apps:0:Name"] = "$Other",
            ["Apps:0:Singletons:Test:Name"] = "Other",
            // The test BinPath is "First": its App is "$First" (its .App project is "First.App").
            ["Apps:1:Name"] = "$First",
            ["Apps:1:Singletons:Test:Name"] = "First"
        } ).Build();
        var gen = CreateGenContext( configuration, typeof( TestSingleton ) );
        var app = gen.Apps[0];
        app.Group.Configurations[0].Name.ShouldBe( "First" );
        app.Configuration.ShouldNotBeNull().Path.ShouldBe( "ckonf:Apps:1" );
        app.TryReadConfiguration<TestModel>( TestHelper.Monitor, app.Group.TypeCache.Get( typeof( TestSingleton ) ), out var model ).ShouldBeTrue();
        model.ShouldNotBeNull().Name.ShouldBe( "First" );
    }

    [TestCase( null, "Default" )]
    [TestCase( """{ "App": { "Singletons": { "Self": { "Name": "Configured", "Other": "Not read" } } } }""", "Configured" )]
    public void a_singleton_can_be_its_own_model( string? json, string expectedName )
    {
        var gen = CreateGenContext( json != null ? Ckonf( json ) : null, typeof( SelfModel ) );
        var app = gen.Apps[0];
        app.TryReadConfiguration<SelfModel>( TestHelper.Monitor, app.Group.TypeCache.Get( typeof( SelfModel ) ), out var model ).ShouldBeTrue();
        model.ShouldNotBeNull().Name.ShouldBe( expectedName );
        model.Other.ShouldBeNull( "Only the Compile values are read." );
    }

    [Test]
    public void only_a_configuration_model_is_read()
    {
        var gen = CreateGenContext( null, typeof( WithOwnProperties ), typeof( TestSingleton ) );
        var app = gen.Apps[0];
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            app.TryReadConfiguration<TestModel>( TestHelper.Monitor, app.Group.TypeCache.Get( typeof( WithOwnProperties ) ), out _ ).ShouldBeFalse();
            texts.ShouldContain( t => t.Contains( "its own properties" ) );
            app.TryReadConfiguration<object>( TestHelper.Monitor, app.Group.TypeCache.Get( typeof( TestSingleton ) ), out _ ).ShouldBeFalse();
            texts.ShouldContain( t => t.Contains( "is configured by the model" ) );
        }
    }

    [Test]
    public void a_configurable_real_object_is_read_by_the_GenContext()
    {
        var gen = CreateGenContext( Ckonf( """{ "RealObjects": { "Server": { "Name": "Configured", "Other": "Not read" } }, "App": {} }""" ), typeof( TestServer ) );
        var type = gen.Apps[0].Group.TypeCache.Get( typeof( TestServer ) );
        gen.TryReadConfiguration<TestServer>( TestHelper.Monitor, type, out var model ).ShouldBeTrue();
        model.ShouldNotBeNull().Name.ShouldBe( "Configured" );
        model.Other.ShouldBeNull( "Only the Compile values are read." );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            // An App reads its singletons only.
            gen.Apps[0].TryReadConfiguration<TestServer>( TestHelper.Monitor, type, out _ ).ShouldBeFalse();
            texts.ShouldContain( t => t.Contains( "is a configurable real object: it is configured by the AppContext" ) );
        }
    }

    [Test]
    public void the_model_of_a_real_object_is_its_most_specialized_type()
    {
        var gen = CreateGenContext( Ckonf( """{ "RealObjects": { "Server": { "Name": "Configured", "Port": 443 } }, "App": {} }""" ),
                                    typeof( TestServer ),
                                    typeof( SpecializedServer ) );
        // The engine of the decorated type reads it: the instance is the specialization.
        gen.TryReadConfiguration<TestServer>( TestHelper.Monitor, gen.Apps[0].Group.TypeCache.Get( typeof( TestServer ) ), out var model ).ShouldBeTrue();
        var specialized = model.ShouldBeOfType<SpecializedServer>();
        specialized.Name.ShouldBe( "Configured" );
        specialized.Port.ShouldBe( 443 );
    }

    [TestCase( null )]
    [TestCase( """{ "App": {} }""" )]
    [TestCase( """{ "RealObjects": { "Server": true }, "App": {} }""" )]
    public void a_real_object_without_section_has_its_defaults( string? json )
    {
        var gen = CreateGenContext( json != null ? Ckonf( json ) : null, typeof( TestServer ) );
        gen.TryReadConfiguration<TestServer>( TestHelper.Monitor, gen.Apps[0].Group.TypeCache.Get( typeof( TestServer ) ), out var model ).ShouldBeTrue();
        model.ShouldNotBeNull().Name.ShouldBe( "Default" );
    }

    [Test]
    public void a_real_object_cannot_be_false_and_is_null_when_it_is_in_no_App()
    {
        var gen = CreateGenContext( Ckonf( """{ "RealObjects": { "Server": false }, "App": {} }""" ), typeof( TestServer ) );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            gen.TryReadConfiguration<TestServer>( TestHelper.Monitor, gen.Apps[0].Group.TypeCache.Get( typeof( TestServer ) ), out _ ).ShouldBeFalse();
            texts.ShouldContain( "The real object 'Server' is required: it can't be false." );
        }
        var without = CreateGenContext( Ckonf( """{ "RealObjects": { "Server": { "Name": "Configured" } }, "App": {} }""" ), typeof( TestSingleton ) );
        without.TryReadConfiguration<TestServer>( TestHelper.Monitor, without.Apps[0].Group.TypeCache.Get( typeof( TestServer ) ), out var model ).ShouldBeTrue();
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
        const string json = """{ "RealObjects": { "Server": { "Name": "Configured", "Other": "Read", "Secret": { "$SECRET": "Server:Key" } } }, "App": {} }""";
        var gen = CreateBuildContext( json, new Dictionary<string, string> { { "server:key", "dev-value" } }, false );
        var type = gen.Apps[0].Group.TypeCache.Get( typeof( TestServer ) );
        gen.TryReadBuildConfiguration<TestServer>( TestHelper.Monitor, type, out var model ).ShouldBeTrue();
        model.ShouldNotBeNull().Name.ShouldBe( "Configured" );
        model.Other.ShouldBe( "Read" );
        model.Secret.ShouldNotBeNull().Value.ShouldBe( "dev-value" );
        // The Compile view is the source of the generated code: the secret is not read.
        gen.TryReadConfiguration<TestServer>( TestHelper.Monitor, type, out var compileView ).ShouldBeTrue();
        compileView.ShouldNotBeNull().Secret.ShouldBeNull();
        compileView.Other.ShouldBeNull();
    }

    [Test]
    public void a_burnt_secret_is_read_from_the_compiled_values_also_in_a_deployment_build()
    {
        const string json = """{ "RealObjects": { "Server": { "Secret": { "$SECRET": "Server:Key" } } }, "App": {} }""";
        var gen = CreateBuildContext( json, null, isDeploymentBuild: true, burnt: ("RealObjects:Server:Secret", "burnt-value") );
        gen.IsDeploymentBuild.ShouldBeTrue();
        gen.TryReadBuildConfiguration<TestServer>( TestHelper.Monitor, gen.Apps[0].Group.TypeCache.Get( typeof( TestServer ) ), out var model ).ShouldBeTrue();
        model.ShouldNotBeNull().Secret.ShouldNotBeNull().Value.ShouldBe( "burnt-value" );
    }

    [TestCase( true, "the build of a deployment never reads a secret" )]
    [TestCase( false, "its value is missing from \"#Dev/" )]
    public void a_secret_that_is_not_burnt_is_a_development_secret( bool isDeploymentBuild, string expected )
    {
        const string json = """{ "RealObjects": { "Server": { "Secret": { "$SECRET": "Server:Key" } } }, "App": {} }""";
        var gen = CreateBuildContext( json, new Dictionary<string, string> { { "Other", "x" } }, isDeploymentBuild );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            gen.TryReadBuildConfiguration<TestServer>( TestHelper.Monitor, gen.Apps[0].Group.TypeCache.Get( typeof( TestServer ) ), out var model ).ShouldBeFalse();
            model.ShouldBeNull();
            texts.ShouldContain( t => t.Contains( "\"ckonf:RealObjects:Server:Secret\" is the secret 'Server:Key' that the build needs" ) && t.Contains( expected ) );
        }
    }

    [Test]
    public void the_build_reading_validates_the_model_and_an_optional_secret_may_be_missing()
    {
        var gen = CreateBuildContext( """{ "RealObjects": { "Server": { "Other": "Invalid" } }, "App": {} }""", null, false );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            gen.TryReadBuildConfiguration<TestServer>( TestHelper.Monitor, gen.Apps[0].Group.TypeCache.Get( typeof( TestServer ) ), out _ ).ShouldBeFalse();
            texts.ShouldContain( t => t.Contains( "'ckonf:RealObjects:Server:Other' is invalid." ) );
        }
        var optional = CreateBuildContext( """{ "RealObjects": { "Server": { "Secret": { "$SECRET?": "Server:Key" } } }, "App": {} }""", null, false );
        optional.TryReadBuildConfiguration<TestServer>( TestHelper.Monitor, optional.Apps[0].Group.TypeCache.Get( typeof( TestServer ) ), out var model ).ShouldBeTrue();
        model.ShouldNotBeNull().Secret.ShouldBeNull();
    }
}
