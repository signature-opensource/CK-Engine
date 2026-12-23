using CK.Core;
using CK.Setup;
using CK.TypeCache;
using NUnit.Framework;
using Shouldly;
using System.Linq;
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

    [CKTypeDefiner]
    public partial interface IGet<out TResult> : IPoco
    {
    }

    public partial interface IResult : IPoco
    {
        string Name { get; set; }
    }

    public partial interface IGetResult : IGet<IResult>
    {
    }

    [Test]
    public void excluding_the_generic_argument_of_an_abstract_excludes_its_primaries()
    {
        var cache = new GlobalTypeCache();
        var builder = new PocoTypeSystemBuilder( new ExtMemberInfoFactory() );
        builder.Initialize( TestHelper.Monitor, [cache.Get( typeof( IGetResult ) ), cache.Get( typeof( IResult ) )] ).ShouldBeTrue();
        var typeSystem = builder.Lock( TestHelper.Monitor );
        var getResult = typeSystem.FindByType<IPrimaryPocoType>( typeof( IGetResult ) ).ShouldNotBeNull();
        var result = typeSystem.FindByType( typeof( IResult ) ).ShouldNotBeNull();
        var getOfResult = getResult.AbstractTypes.Single( a => a.IsGenericType );

        var set = typeSystem.SetManager.EmptyExchangeable.Include( [getResult] );
        set.Contains( result ).ShouldBeTrue();
        set.Contains( getOfResult ).ShouldBeTrue();

        // IGet<IResult> requires IResult: it leaves, and IGetResult that requires all its abstract types (Rule 11) with it.
        var excluded = set.Exclude( [result] );
        excluded.Contains( getOfResult ).ShouldBeFalse();
        excluded.Contains( getResult ).ShouldBeFalse();

        // The same in one step (a frontier that includes the glob of an assembly and excludes the result).
        var frontier = typeSystem.SetManager.EmptyExchangeable.IncludeAndExclude( [getResult, result], [result] );
        frontier.Contains( getOfResult ).ShouldBeFalse();
        frontier.Contains( getResult ).ShouldBeFalse();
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
