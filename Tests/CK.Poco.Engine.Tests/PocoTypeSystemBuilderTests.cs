using CK.Core;
using CK.Setup;
using CK.TypeCache;
using NUnit.Framework;
using Shouldly;
using System;
using System.Linq;
using static CK.Testing.MonitorTestHelper;

namespace CK.Poco.Engine.Tests;

[TestFixture]
public partial class PocoTypeSystemBuilderTests
{
    [CKTypeDefiner]
    public partial interface INamed : IPoco
    {
        string Name { get; set; }
    }

    public partial interface IPerson : INamed
    {
    }

    public partial interface IPersonWithAge : IPerson
    {
        int Age { get; set; }
    }

    [CKTypeDefiner]
    public partial interface INotImplemented : IPoco
    {
    }

    [Test]
    public void the_families_and_the_abstract_IPoco_are_discovered_from_the_type_cache()
    {
        var cache = new GlobalTypeCache();
        var builder = new PocoTypeSystemBuilder( new ExtMemberInfoFactory() );
        // IPerson is discovered from its secondary interface.
        builder.Initialize( TestHelper.Monitor, [cache.Get( typeof( IPersonWithAge ) ), cache.Get( typeof( INotImplemented ) )] )
               .ShouldBeTrue();

        var person = builder.FindByType<IPrimaryPocoType>( typeof( IPerson ) ).ShouldNotBeNull();
        person.SecondaryTypes.Select( s => s.Type ).ShouldBe( [typeof( IPersonWithAge )] );
        person.Fields.Select( f => f.Name ).ShouldBe( ["Name", "Age"], ignoreOrder: true );

        var named = builder.FindByType<IAbstractPocoType>( typeof( INamed ) ).ShouldNotBeNull();
        named.PrimaryPocoTypes.Select( p => p.Type ).ShouldBe( [typeof( IPerson )] );
        // A definer is registered even when no family implements it.
        builder.FindByType<IAbstractPocoType>( typeof( INotImplemented ) ).ShouldNotBeNull().PrimaryPocoTypes.Count.ShouldBe( 0 );
        builder.FindByType<IAbstractPocoType>( typeof( IPoco ) ).ShouldNotBeNull().PrimaryPocoTypes.Select( p => p.Type ).ShouldBe( [typeof( IPerson )] );
    }

    [Test]
    public void the_locked_type_system_is_the_builder_one()
    {
        var cache = new GlobalTypeCache();
        var builder = new PocoTypeSystemBuilder( new ExtMemberInfoFactory() );
        builder.Initialize( TestHelper.Monitor, [cache.Get( typeof( IPerson ) )] ).ShouldBeTrue();
        // A type that no IPoco reaches can be registered until the lock.
        builder.RegisterOblivious( TestHelper.Monitor, typeof( Guid ) ).ShouldNotBeNull();

        var typeSystem = builder.Lock( TestHelper.Monitor );
        builder.IsLocked.ShouldBeTrue();
        ReferenceEquals( builder.Lock( TestHelper.Monitor ), typeSystem ).ShouldBeTrue();
        typeSystem.FindByType<IPrimaryPocoType>( typeof( IPerson ) ).ShouldNotBeNull();
        typeSystem.FindByType( typeof( Guid ) ).ShouldNotBeNull();
        Util.Invokable( () => builder.RegisterOblivious( TestHelper.Monitor, typeof( DateTime ) ) ).ShouldThrow<InvalidOperationException>();
    }

    public partial interface IExcludedBase : IPoco
    {
    }

    [ExcludedCKType]
    public partial interface IExcluded : IExcludedBase
    {
    }

    [Test]
    public void an_excluded_interface_must_not_be_provided()
    {
        var cache = new GlobalTypeCache();
        var builder = new PocoTypeSystemBuilder( new ExtMemberInfoFactory() );
        Util.Invokable( () => builder.Initialize( TestHelper.Monitor, [cache.Get( typeof( IExcluded ) )] ) )
            .ShouldThrow<ArgumentException>();
    }

    public partial interface IFamilyA : IPoco
    {
    }

    public partial interface IFamilyB : IPoco
    {
    }

    public partial interface IBothFamilies : IFamilyA, IFamilyB
    {
    }

    [Test]
    public void an_interface_cannot_extend_two_families()
    {
        var cache = new GlobalTypeCache();
        var builder = new PocoTypeSystemBuilder( new ExtMemberInfoFactory() );
        using( TestHelper.Monitor.CollectTexts( out var logs ) )
        {
            // The fatal error is detected by the caller (the legacy collector watches its monitor).
            builder.Initialize( TestHelper.Monitor, [cache.Get( typeof( IBothFamilies ) )] );
            logs.ShouldContain( "Poco interface 'CK.Poco.Engine.Tests.PocoTypeSystemBuilderTests.IBothFamilies' extends both 'IFamilyA' and 'IFamilyB' (via 'IFamilyB')." );
        }
    }
}
