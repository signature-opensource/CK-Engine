using CK.Core;
using CK.TypeCache;
using CK.Setup;
using NUnit.Framework;
using Shouldly;
using System.Linq;
using System.Xml.Linq;
using static CK.Testing.MonitorTestHelper;

namespace CK.TypeSet.Tests;

[TestFixture]
public class TypeSetTests
{
    public class RootObject : IRealObject
    {
    }

    public class OtherObject : IRealObject
    {
    }

    [AlsoRegisterType<AlsoRegistered>]
    public class WithAlso : IRealObject
    {
    }

    public class AlsoRegistered : IRealObject
    {
    }

    public class AddedBySet : IRealObject
    {
    }

    [Test]
    public void a_set_is_its_written_types_plus_the_AlsoRegisterType_of_its_members_not_the_other_types_of_its_parent()
    {
        var configuration = new EngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( RootObject ) );
        configuration.FirstBinPath.Types.Add( typeof( OtherObject ) );
        configuration.FirstBinPath.Types.Add( typeof( WithAlso ) );
        var party = new TypeSetConfiguration( "$Party" );
        party.Types.Add( typeof( RootObject ) );
        party.Types.Add( typeof( WithAlso ) );
        configuration.FirstBinPath.AddTypeSet( party );

        var result = BinPathTypeGroup.Run( TestHelper.Monitor, configuration ).ShouldNotBeNull();
        result.Success.ShouldBeTrue();
        var g = result.Groups.ShouldHaveSingleItem();
        g.ConfiguredTypes.AllTypes.Select( cT => cT.Type ).ShouldBe( [typeof( RootObject ), typeof( OtherObject ), typeof( WithAlso ), typeof( AlsoRegistered )], ignoreOrder: true );
        g.TypeSets["$party"].Select( cT => cT.Type ).ShouldBe( [typeof( RootObject ), typeof( WithAlso ), typeof( AlsoRegistered )], ignoreOrder: true );
    }

    [Test]
    public void an_AlsoRegisterType_cannot_bring_back_an_excluded_type()
    {
        var configuration = new EngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( RootObject ) );
        configuration.FirstBinPath.Types.Add( typeof( WithAlso ) );
        var party = new TypeSetConfiguration( "$Party" );
        party.Types.Add( typeof( RootObject ) );
        party.Types.Add( typeof( WithAlso ) );
        party.ExcludedTypes.Add( typeof( AlsoRegistered ) );
        configuration.FirstBinPath.AddTypeSet( party );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            BinPathTypeGroup.Run( TestHelper.Monitor, configuration ).ShouldNotBeNull().Success.ShouldBeFalse();
            texts.ShouldContain( t => t.Contains( "is excluded from TypeSet '$Party' (by" ) && t.Contains( "requires it (" ) );
        }
        // Excluding the type that requires it too resolves the conflict.
        party.ExcludedTypes.Add( typeof( WithAlso ) );
        var g = BinPathTypeGroup.Run( TestHelper.Monitor, configuration ).ShouldNotBeNull().Groups.ShouldHaveSingleItem();
        g.TypeSets["$Party"].Select( cT => cT.Type ).ShouldBe( [typeof( RootObject )] );

        // The same at the BinPath level.
        configuration = new EngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( WithAlso ) );
        configuration.FirstBinPath.ExcludedTypes.Add( typeof( AlsoRegistered ) );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            BinPathTypeGroup.Run( TestHelper.Monitor, configuration ).ShouldNotBeNull().Success.ShouldBeFalse();
            texts.ShouldContain( t => t.Contains( "is excluded from BinPath" ) && t.Contains( "requires it (" ) );
        }
    }

    [OptionalAlsoRegisterType<OptionalTarget, TargetWithAlso>]
    public class WithOptionalAlso : IRealObject
    {
    }

    public class OptionalTarget : IRealObject
    {
    }

    [AlsoRegisterType<AlsoOfTarget>]
    public class TargetWithAlso : IRealObject
    {
    }

    public class AlsoOfTarget : IRealObject
    {
    }

    [Test]
    public void an_OptionalAlsoRegisterType_target_is_added_with_its_closure_unless_it_is_excluded()
    {
        var configuration = new EngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( WithOptionalAlso ) );
        var party = new TypeSetConfiguration( "$Party" );
        party.Types.Add( typeof( WithOptionalAlso ) );
        party.ExcludedTypes.Add( typeof( OptionalTarget ) );
        configuration.FirstBinPath.AddTypeSet( party );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            var result = BinPathTypeGroup.Run( TestHelper.Monitor, configuration ).ShouldNotBeNull();
            result.Success.ShouldBeTrue();
            var g = result.Groups.ShouldHaveSingleItem();
            // The targets come with their closure (AlsoOfTarget).
            g.ConfiguredTypes.AllTypes.Select( cT => cT.Type )
                .ShouldBe( [typeof( WithOptionalAlso ), typeof( OptionalTarget ), typeof( TargetWithAlso ), typeof( AlsoOfTarget )], ignoreOrder: true );
            // An excluded target is not an error: it is not added.
            g.TypeSets["$Party"].Select( cT => cT.Type )
                .ShouldBe( [typeof( WithOptionalAlso ), typeof( TargetWithAlso ), typeof( AlsoOfTarget )], ignoreOrder: true );
            texts.ShouldContain( t => t.Contains( "is not added to TypeSet '$Party'" ) );
        }
        // At the BinPath level: a target whose [AlsoRegisterType] is excluded is not added either.
        configuration = new EngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( WithOptionalAlso ) );
        configuration.FirstBinPath.ExcludedTypes.Add( typeof( AlsoOfTarget ) );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            var single = BinPathTypeGroup.Run( TestHelper.Monitor, configuration ).ShouldNotBeNull();
            single.Success.ShouldBeTrue();
            single.Groups.ShouldHaveSingleItem().ConfiguredTypes.AllTypes.Select( cT => cT.Type )
                  .ShouldBe( [typeof( WithOptionalAlso ), typeof( OptionalTarget )], ignoreOrder: true );
            texts.ShouldContain( t => t.Contains( "is not added to BinPath 'First'" ) && t.Contains( "its [AlsoRegisterType<AlsoOfTarget>]" ) );
        }
    }

    public interface IRepository<T> { }
    public class UserRepository : IRepository<string>, IRealObject { }
    public class SpecializedObject : RootObject { }

    [Test]
    public void an_exclusion_excludes_everything_that_is_the_excluded_type()
    {
        var configuration = new EngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( SpecializedObject ) );
        configuration.FirstBinPath.Types.Add( typeof( OtherObject ) );
        configuration.FirstBinPath.Types.Add( typeof( UserRepository ) );
        var party = new TypeSetConfiguration( "$Party" );
        party.Types.Add( typeof( OtherObject ) );
        party.Types.Add( typeof( UserRepository ) );
        party.Types.Add( typeof( SpecializedObject ) );
        party.ExcludedTypes.Add( typeof( RootObject ) );
        configuration.FirstBinPath.AddTypeSet( party );
        var g = BinPathTypeGroup.Run( TestHelper.Monitor, configuration ).ShouldNotBeNull().Groups.ShouldHaveSingleItem();
        g.TypeSets["$Party"].Select( cT => cT.Type ).ShouldBe( [typeof( OtherObject ), typeof( UserRepository )], ignoreOrder: true );

        // At the BinPath level, with a generic type definition.
        configuration.FirstBinPath.ExcludedTypes.Add( typeof( IRepository<> ) );
        g = BinPathTypeGroup.Run( TestHelper.Monitor, configuration ).ShouldNotBeNull().Groups.ShouldHaveSingleItem();
        g.ConfiguredTypes.AllTypes.Select( cT => cT.Type ).ShouldBe( [typeof( SpecializedObject ), typeof( OtherObject )], ignoreOrder: true );
    }
    [Test]
    public void the_types_of_a_set_are_added_to_the_BinPath()
    {
        var configuration = new EngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( RootObject ) );
        var client = new TypeSetConfiguration( "MiniApp" );
        client.Types.Add( typeof( AddedBySet ) );
        configuration.FirstBinPath.AddTypeSet( client );
        configuration.FirstBinPath.AddTypeSet( new TypeSetConfiguration( "Other" ) );

        var result = BinPathTypeGroup.Run( TestHelper.Monitor, configuration ).ShouldNotBeNull();
        result.Success.ShouldBeTrue();
        var g = result.Groups.ShouldHaveSingleItem();
        g.ConfiguredTypes.AllTypes.Select( cT => cT.Type ).ShouldBe( [typeof( RootObject ), typeof( AddedBySet )], ignoreOrder: true );
        g.TypeSets["MiniApp"].Select( cT => cT.Type ).ShouldBe( [typeof( AddedBySet )] );
        g.TypeSets["Other"].ShouldBeEmpty( "The types propagate upward (to the BinPath, to a parent set), never to a sibling set." );
    }

    [Test]
    public void a_set_cannot_add_a_type_that_the_BinPath_excludes()
    {
        var configuration = new EngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( RootObject ) );
        configuration.FirstBinPath.ExcludedTypes.Add( typeof( AddedBySet ) );
        var client = new TypeSetConfiguration( "MiniApp" );
        client.Types.Add( typeof( AddedBySet ) );
        configuration.FirstBinPath.AddTypeSet( client );

        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            BinPathTypeGroup.Run( TestHelper.Monitor, configuration ).ShouldBeNull();
            texts.ShouldContain( t => t.Contains( "adds the type" ) && t.Contains( "that the BinPath excludes (by" ) );
        }
    }

    [Test]
    public void the_sets_are_in_the_signature_and_the_xml()
    {
        static EngineConfiguration Create( bool exclude )
        {
            var c = new EngineConfiguration();
            c.FirstBinPath.Types.Add( typeof( RootObject ) );
            c.FirstBinPath.Types.Add( typeof( OtherObject ) );
            var s = new TypeSetConfiguration( "$Party" );
            if( exclude ) s.ExcludedTypes.Add( typeof( OtherObject ) );
            c.FirstBinPath.AddTypeSet( s );
            return c;
        }
        var a = BinPathTypeGroup.Run( TestHelper.Monitor, Create( false ) ).ShouldNotBeNull();
        var b = BinPathTypeGroup.Run( TestHelper.Monitor, Create( true ) ).ShouldNotBeNull();
        a.Signature.ShouldNotBe( b.Signature );

        var xml = Create( true ).ToXml();
        var back = new EngineConfiguration( xml );
        var set = back.FirstBinPath.FindTypeSet( "$party" ).ShouldNotBeNull();
        set.ExcludedTypes.ShouldBe( [typeof( OtherObject )] );
        XElement.DeepEquals( back.ToXml(), xml ).ShouldBeTrue();
    }

    [Test]
    public void a_set_can_have_a_parent()
    {
        var c = new EngineConfiguration();
        c.FirstBinPath.Types.Add( typeof( RootObject ) );
        c.FirstBinPath.AddTypeSet( new TypeSetConfiguration( "$Party" ) );
        c.FirstBinPath.AddTypeSet( new TypeSetConfiguration( "App" ) { Parent = "$Party" } );
        var back = new EngineConfiguration( c.ToXml() );
        back.FirstBinPath.FindTypeSet( "App" ).ShouldNotBeNull().Parent.ShouldBe( "$Party" );
        BinPathTypeGroup.Run( TestHelper.Monitor, back ).ShouldNotBeNull().Success.ShouldBeTrue();

        c.FirstBinPath.AddTypeSet( new TypeSetConfiguration( "Orphan" ) { Parent = "$Nobody" } );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            BinPathTypeGroup.Run( TestHelper.Monitor, c ).ShouldBeNull();
            texts.ShouldContain( t => t.Contains( "The parent '$Nobody' of TypeSet 'Orphan'" ) );
        }
    }

    public class SomeObject : IRealObject { }

    public class NotInTheBinPath : IRealObject { }

    [Test]
    public void an_excluded_type_that_excludes_nothing_is_a_warning()
    {
        var configuration = new EngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( SomeObject ) );
        configuration.FirstBinPath.ExcludedTypes.Add( typeof( NotInTheBinPath ) );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            BinPathTypeGroup.Run( TestHelper.Monitor, configuration ).ShouldNotBeNull().Success.ShouldBeTrue();
            texts.ShouldContain( t => t.Contains( "excludes 1 type(s) that exclude no type of it" ) && t.Contains( "NotInTheBinPath" ) );
        }
    }
}