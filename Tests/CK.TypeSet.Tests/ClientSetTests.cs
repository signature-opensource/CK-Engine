using CK.Core;
using CK.Setup;
using NUnit.Framework;
using Shouldly;
using System;
using System.Linq;
using static CK.Testing.MonitorTestHelper;

namespace CK.TypeSet.Tests;

/// <summary>
/// The configurable roots of a set (the declared features of a client and their options) and its "*, Assembly" (the
/// types of the assembly in the spaces of its declared features).
/// </summary>
[TestFixture]
public class ClientSetTests
{
    public interface IWebSpaceKindAttribute : ISpaceKindAttribute { }

    [AttributeUsage( AttributeTargets.Class, Inherited = false )]
    public sealed class WebPackageAttribute : Attribute, IWebSpaceKindAttribute { }

    // A client feature: a configurable package of the "Client" section kind, with its space.
    [AttributeUsage( AttributeTargets.Class, Inherited = false )]
    public sealed class TestClientFeatureAttribute : Attribute, IConfigurablePackageAttribute
    {
        public TestClientFeatureAttribute( string name ) => Name = name;

        public string Name { get; }

        public string? ParentSectionKind => "Client";

        public Type? Space { get; init; }
    }

    // An option of a client feature (in the section of its owner).
    [AttributeUsage( AttributeTargets.Class, Inherited = false )]
    public sealed class TestClientOptionAttribute : Attribute, IConfigurableOptionAttribute
    {
        public TestClientOptionAttribute( string name, bool optOut = false )
        {
            Name = name;
            OptOut = optOut;
        }

        public string Name { get; }

        public bool OptOut { get; }

        public Type OwnerKind => typeof( IResourceGroup );

        public string? CallerFilePath => null;
    }

    [TestClientFeature( "Web", Space = typeof( IWebSpaceKindAttribute ) )]
    public class WebFeature : IResourceGroup { }

    [TestClientFeature( "Other" )]
    public class OtherFeature : IResourceGroup { }

    [TestClientOption( "Fast" )]
    public class FastOption : IResourceGroup, IConfigurableOption<WebFeature> { }

    [TestClientOption( "Cache", optOut: true )]
    public class CacheOption : IResourceGroup, IConfigurableOption<WebFeature> { }

    [WebPackage]
    public class WebPage : IResourceGroup { }

    public class PlainPackage : IResourceGroup { }

    public class AppService : IRealObject { }

    static EngineConfiguration Create( TypeSetConfiguration client )
    {
        var c = new EngineConfiguration();
        c.FirstBinPath.Types.Add( typeof( WebFeature ) );
        c.FirstBinPath.Types.Add( typeof( OtherFeature ) );
        c.FirstBinPath.Types.Add( typeof( FastOption ) );
        c.FirstBinPath.Types.Add( typeof( CacheOption ) );
        c.FirstBinPath.Types.Add( typeof( WebPage ) );
        c.FirstBinPath.Types.Add( typeof( PlainPackage ) );
        c.FirstBinPath.Types.Add( typeof( AppService ) );
        c.FirstBinPath.AddTypeSet( client );
        return c;
    }

    static Type[] Members( TypeSetConfiguration client )
    {
        var result = BinPathTypeGroup.Run( TestHelper.Monitor, Create( client ) ).ShouldNotBeNull();
        result.Success.ShouldBeTrue();
        return result.Groups.ShouldHaveSingleItem().TypeSets[client.Name].Select( t => t.Type ).ToArray();
    }

    static TypeSetConfiguration Client( params (string Key, bool Value)[] keys )
    {
        var c = new TypeSetConfiguration( "App" ) { RootSectionKind = "Client" };
        foreach( var (k, v) in keys ) c.DeclaredKeys.Add( k, v );
        return c;
    }

    [Test]
    public void the_declared_features_and_their_enabled_options_are_roots_of_a_restricted_set()
    {
        // A restricted set (its "Types"): the declared feature comes in, with its options declared true and its opt-out
        // ones; the services of the App are not members of a client's set.
        var client = Client( ("Web", true), ("Web:Fast", true) );
        client.Types.Add( typeof( PlainPackage ) );
        Members( client ).ShouldBe( [typeof( PlainPackage ), typeof( WebFeature ), typeof( FastOption ), typeof( CacheOption )], ignoreOrder: true );

        // An opt-out option turned off; an opt-in option not declared.
        client = Client( ("Web", true), ("Web:Cache", false) );
        client.Types.Add( typeof( PlainPackage ) );
        Members( client ).ShouldBe( [typeof( PlainPackage ), typeof( WebFeature )], ignoreOrder: true );

        // A feature turned off is no root; a key that names no configurable type is ignored.
        client = Client( ("Web", false), ("Unknown", true) );
        client.Types.Add( typeof( PlainPackage ) );
        Members( client ).ShouldBe( [typeof( PlainPackage )] );

        // An excluded declared feature is not a root (the engine of the client reports it, with its configuration path).
        client = Client( ("Web", true) );
        client.Types.Add( typeof( PlainPackage ) );
        client.ExcludedTypes.Add( typeof( WebFeature ) );
        Members( client ).ShouldBe( [typeof( PlainPackage )] );
    }

    [Test]
    public void the_declared_features_do_not_restrict_a_set()
    {
        // Without "Types", the set has all the packages of its parent (the declared features are among them), not its
        // services.
        Members( Client( ("Web", true) ) )
            .ShouldBe( [typeof( WebFeature ), typeof( OtherFeature ), typeof( FastOption ), typeof( CacheOption ), typeof( WebPage ), typeof( PlainPackage )],
                       ignoreOrder: true );
    }

    [Test]
    public void an_assembly_glob_brings_the_types_of_the_assembly_in_the_spaces_of_the_declared_features()
    {
        var assembly = typeof( ClientSetTests ).Assembly.GetName().Name!;
        var client = Client( ("Web", true) );
        client.Assemblies.Add( assembly );
        Members( client ).ShouldBe( [typeof( WebPage ), typeof( WebFeature ), typeof( CacheOption )], ignoreOrder: true );

        // A type of a glob can be excluded.
        client.ExcludedTypes.Add( typeof( WebPage ) );
        Members( client ).ShouldBe( [typeof( WebFeature ), typeof( CacheOption )], ignoreOrder: true );

        // Without a feature of the space, the glob brings nothing (a warning) and still restricts the set.
        client = Client( ("Other", true) );
        client.Assemblies.Add( assembly );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            Members( client ).ShouldBe( [typeof( OtherFeature )] );
            texts.ShouldContain( t => t.Contains( $"\"*, {assembly}\" of TypeSet 'App' brings no type" ) );
        }
    }

    [Test]
    public void the_configurable_roots_and_the_globs_are_in_the_signature()
    {
        var a = BinPathTypeGroup.Run( TestHelper.Monitor, Create( Client( ("Web", true) ) ) ).ShouldNotBeNull();
        var b = BinPathTypeGroup.Run( TestHelper.Monitor, Create( Client( ("Web", false) ) ) ).ShouldNotBeNull();
        a.Signature.ShouldNotBe( b.Signature );
        var withGlob = Client( ("Web", true) );
        withGlob.Assemblies.Add( "Acme" );
        var c = BinPathTypeGroup.Run( TestHelper.Monitor, Create( withGlob ) ).ShouldNotBeNull();
        c.Signature.ShouldNotBe( a.Signature );
    }
}
