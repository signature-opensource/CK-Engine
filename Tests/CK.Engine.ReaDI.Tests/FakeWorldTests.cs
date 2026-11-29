using CK.Core;
using CK.TypeCache;
using NUnit.Framework;
using Shouldly;
using System;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The fake world mimics the CKomposable space: the AppContext, its Apps, their parties and TypeScript targets,
/// with the chain of an App (the Poco type system, Cris, the serialization layer, JSON) and the stages of a
/// TypeScript target (its code, its resource space, Angular).
/// </summary>
[TestFixture]
public class FakeWorldTests
{
    static (GlobalTypeCache TypeCache, GenContext Gen) CreateWorld()
    {
        var typeCache = new GlobalTypeCache();
        // "Front" has everything, a party with two clients that declare "TypeScript".
        var front = new AppGenContext( typeCache, "Front",
                                       typeof( AppIdentityPackage ), typeof( CrisDirectory ), typeof( UserService ), typeof( OrderService ),
                                       typeof( PocoExchangeSupport ), typeof( PocoJsonSupport ),
                                       typeof( TypeScriptClientFeature ), typeof( NgAppClientFeature ),
                                       typeof( CrisAspNetPackage ), typeof( AuthPackage ), typeof( LoginComponent ) )
                    .AddParty( "Front" )
                    .AddTarget( "Site", typeof( TypeScriptClientFeature ), typeof( NgAppClientFeature ),
                                        typeof( CrisAspNetPackage ), typeof( AuthPackage ), typeof( LoginComponent ) )
                    .AddTarget( "MiniApp", typeof( TypeScriptClientFeature ), typeof( CrisAspNetPackage ) );
        // "Lib" has no AppIdentity (no party, no client), no Cris, no serialization: a TypeScript target written in the App.
        var lib = new AppGenContext( typeCache, "Lib",
                                     typeof( TypeScriptClientFeature ), typeof( CrisAspNetPackage ), typeof( AuthPackage ) )
                    .AddTarget( "Lib", typeof( TypeScriptClientFeature ), typeof( CrisAspNetPackage ), typeof( AuthPackage ) );
        return (typeCache, new GenContext( typeCache, front, lib ));
    }

    [Test]
    public async Task the_calls_of_the_fake_world_Async()
    {
        var (typeCache, gen) = CreateWorld();
        var engine = new ReaDIEngine( typeCache, gen, [new CoreHandler(), new PocoHandler()], gen.AllTypes ) { DebugMode = true };

        (await engine.RunAsync( TestHelper.Monitor )).ShouldBeTrue();

        string.Join( Environment.NewLine, engine.Calls ).ShouldBe( """
            CoreHandler.OpenApps -> App Front, App Lib
            App Front
              PocoHandler.Start -> PocoTypeSystemBuilder
              TypeScriptPackage[AuthPackage].RegisterPocoTypes
              TypeScriptPackage[CrisAspNetPackage].RegisterPocoTypes
              Cris[CrisDirectory].RegisterTypes
              PocoHandler.Lock -> PocoTypeSystem
              Cris[CrisDirectory].CreateRegistry -> CrisTypeRegistry
              CommandHandler[OrderService.Handle( ICreateOrderCommand )].Register
              PocoExchange[PocoExchangeSupport].Start -> PocoSerialization
              PocoJson[PocoJsonSupport].Generate -> PocoJsonSerialization
              CommandHandler[UserService.Handle( ICreateUserCommand )].Register
              CommandHandler[UserService.Handle( IDeleteUserCommand )].Register
              Cris[CrisDirectory].GenerateDirectory
              AppIdentity[AppIdentityPackage].OpenParties -> Party Front
              Party Front
                AppIdentity[AppIdentityPackage].GenerateComponents
              TypeScript[TypeScriptClientFeature].OpenTargets -> Target Site, Target MiniApp
              Target Site
                TypeScript[TypeScriptClientFeature].StartCode -> TypeScriptRoot
                NgApp[NgAppClientFeature].StartAngular -> AngularCodeGen
                TypeScript[TypeScriptClientFeature].StartSpace -> ResSpaceConfiguration
                TypeScriptPackage[AuthPackage].RegisterPackage
                TypeScriptPackage[CrisAspNetPackage].RegisterPackage
                NgComponent[LoginComponent].RegisterPackage
                TypeScript[TypeScriptClientFeature].Sort -> ResSpaceData
                TypeScriptPackage[CrisAspNetPackage].GenerateCode
                NgComponent[LoginComponent].GenerateCode
                NgProvider[LoginComponent].AddProvider
                TypeScriptPackage[AuthPackage].GenerateCode
                TypeScript[TypeScriptClientFeature].Publish -> TypeScriptCode
                TypeScript[TypeScriptClientFeature].StartInstall -> ResSpaceBuilder
                TypeScript[TypeScriptClientFeature].Install -> TypeScriptResult
                NgApp[NgAppClientFeature].Build
              Target MiniApp
                TypeScript[TypeScriptClientFeature].StartCode -> TypeScriptRoot
                TypeScript[TypeScriptClientFeature].StartSpace -> ResSpaceConfiguration
                TypeScriptPackage[CrisAspNetPackage].RegisterPackage
                TypeScript[TypeScriptClientFeature].Sort -> ResSpaceData
                TypeScriptPackage[CrisAspNetPackage].GenerateCode
                TypeScript[TypeScriptClientFeature].Publish -> TypeScriptCode
                TypeScript[TypeScriptClientFeature].StartInstall -> ResSpaceBuilder
                TypeScript[TypeScriptClientFeature].Install -> TypeScriptResult
              PocoExchange[PocoExchangeSupport].GenerateFilters
              CoreHandler.Emit
            App Lib
              PocoHandler.Start -> PocoTypeSystemBuilder
              TypeScriptPackage[AuthPackage].RegisterPocoTypes
              TypeScriptPackage[CrisAspNetPackage].RegisterPocoTypes
              PocoHandler.Lock -> PocoTypeSystem
              TypeScript[TypeScriptClientFeature].OpenTargets -> Target Lib
              Target Lib
                TypeScript[TypeScriptClientFeature].StartCode -> TypeScriptRoot
                TypeScript[TypeScriptClientFeature].StartSpace -> ResSpaceConfiguration
                TypeScriptPackage[AuthPackage].RegisterPackage
                TypeScriptPackage[CrisAspNetPackage].RegisterPackage
                TypeScript[TypeScriptClientFeature].Sort -> ResSpaceData
                TypeScriptPackage[CrisAspNetPackage].GenerateCode
                TypeScriptPackage[AuthPackage].GenerateCode
                TypeScript[TypeScriptClientFeature].Publish -> TypeScriptCode
                TypeScript[TypeScriptClientFeature].StartInstall -> ResSpaceBuilder
                TypeScript[TypeScriptClientFeature].Install -> TypeScriptResult
              CoreHandler.Emit
            """.ReplaceLineEndings() );
    }

    [Test]
    public async Task a_component_in_a_target_without_Angular_is_an_error_Async()
    {
        var typeCache = new GlobalTypeCache();
        // The target has the component but not the "NgApp" feature: nothing returns the AngularCodeGen there.
        var app = new AppGenContext( typeCache, "NoNg",
                                     typeof( TypeScriptClientFeature ), typeof( CrisAspNetPackage ), typeof( AuthPackage ), typeof( LoginComponent ) )
                    .AddTarget( "Broken", typeof( TypeScriptClientFeature ), typeof( CrisAspNetPackage ), typeof( AuthPackage ), typeof( LoginComponent ) );
        var gen = new GenContext( typeCache, app );
        var engine = new ReaDIEngine( typeCache, gen, [new CoreHandler(), new PocoHandler()], gen.AllTypes ) { DebugMode = true };

        using( TestHelper.Monitor.CollectTexts( out var logs ) )
        {
            (await engine.RunAsync( TestHelper.Monitor )).ShouldBeFalse();
            logs.ShouldContain( "'NgComponent[LoginComponent].GenerateCode' needs a 'AngularCodeGen': nothing returns it in 'Target Broken'." );
            logs.ShouldContain( "'NgProvider[LoginComponent].AddProvider' needs a 'AngularCodeGen': nothing returns it in 'Target Broken'." );
        }
        // The error is found when the target opens: none of its actions has been called.
        engine.Calls.ShouldNotContain( l => l.Contains( "StartCode" ) );
        // The App has failed: it is not closed.
        engine.Calls.ShouldNotContain( l => l.Contains( "CoreHandler.Emit" ) );
    }
}
