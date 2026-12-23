using CK.Core;
using CK.Setup;
using CK.TypeCache;
using NUnit.Framework;
using Shouldly;
using static CK.Testing.MonitorTestHelper;

namespace CK.Poco.Engine.Tests;

[TestFixture]
public partial class PocoTypeSetTests
{
    [CKTypeDefiner]
    public partial interface IShape : IPoco
    {
        string Color { get; set; }
    }

    public partial interface ICircle : IShape
    {
        int Radius { get; set; }
    }

    public partial interface ISquare : IShape
    {
        int Side { get; set; }
    }

    [Test]
    public void excluding_the_last_primary_of_a_set_excludes_its_abstract_types()
    {
        var cache = new GlobalTypeCache();
        var builder = new PocoTypeSystemBuilder( new ExtMemberInfoFactory() );
        builder.Initialize( TestHelper.Monitor, [cache.Get( typeof( ICircle ) ), cache.Get( typeof( ISquare ) )] ).ShouldBeTrue();
        var typeSystem = builder.Lock( TestHelper.Monitor );
        var circle = typeSystem.FindByType( typeof( ICircle ) ).ShouldNotBeNull();
        var square = typeSystem.FindByType( typeof( ISquare ) ).ShouldNotBeNull();
        var shape = typeSystem.FindByType( typeof( IShape ) ).ShouldNotBeNull();
        var poco = typeSystem.FindByType( typeof( IPoco ) ).ShouldNotBeNull();

        // The set has one of the two primaries of IShape (and of IPoco).
        var set = typeSystem.SetManager.EmptyExchangeable.Include( [circle] );
        set.Contains( shape ).ShouldBeTrue();
        set.Contains( square ).ShouldBeFalse();

        // Excluding it excludes IShape and IPoco: their other primary is not in the set.
        var excluded = set.Exclude( [circle] );
        excluded.Contains( circle ).ShouldBeFalse();
        excluded.Contains( shape ).ShouldBeFalse();
        excluded.Contains( poco ).ShouldBeFalse();

        // The same in one step (a frontier that includes a named one and excludes its type).
        var frontier = set.IncludeAndExclude( [], [circle] );
        frontier.Contains( shape ).ShouldBeFalse();

        // With both primaries, IShape stays with the other one.
        var both = typeSystem.SetManager.EmptyExchangeable.IncludeAndExclude( [circle, square], [circle] );
        both.Contains( square ).ShouldBeTrue();
        both.Contains( shape ).ShouldBeTrue();
        both.Contains( circle ).ShouldBeFalse();
    }
}
