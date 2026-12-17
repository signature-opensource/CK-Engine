using CK.Core;
using CK.Setup;
using CK.TypeCache;
using NUnit.Framework;
using Shouldly;
using System;
using System.Collections.Generic;
using System.Linq;
using static CK.Testing.MonitorTestHelper;

namespace CK.Poco.Engine.Tests;

[TestFixture]
public partial class PocoGenericArgumentTests
{
    [CKTypeDefiner]
    public partial interface ICmd<out TResult> : IPoco { }

    [CKTypeDefiner]
    public partial interface ICmdNN<out TResult> : IPoco where TResult : notnull { }

    public partial interface IStringCmd : ICmd<string> { }
    public partial interface IListCmd : ICmd<List<string?>?> { }
    public partial interface IArrayCmd : ICmd<string?[]> { }
    public partial interface IDictionaryCmd : ICmd<Dictionary<string, List<int?>>> { }
    public partial interface ITupleCmd : ICmd<(string A, List<string>? B)> { }
    public partial interface INullableTupleCmd : ICmd<(int, string)?> { }
    public partial interface INullableIntCmd : ICmd<int?> { }
    public partial interface IIntCmd : ICmd<int> { }
    public partial interface INotNullStringCmd : ICmdNN<string> { }

    static PocoTypeSystemBuilder Build( params Type[] pocos )
    {
        var cache = new GlobalTypeCache();
        var builder = new PocoTypeSystemBuilder( new ExtMemberInfoFactory() );
        builder.Initialize( TestHelper.Monitor, pocos.Select( t => cache.Get( t ) ) ).ShouldBeTrue();
        return builder;
    }

    static IAbstractPocoType Instance( PocoTypeSystemBuilder builder, Type poco )
        => builder.FindByType<IPrimaryPocoType>( poco ).ShouldNotBeNull().AbstractTypes.Single( a => a.IsGenericType );

    static IPocoType SharedArgument( PocoTypeSystemBuilder builder, Type poco, int index = 0 )
        => Instance( builder, poco ).GenericArguments[index].Type;

    [Test]
    public void the_shared_instance_keeps_todays_arguments()
    {
        var b = Build( typeof( IStringCmd ), typeof( IListCmd ), typeof( IArrayCmd ), typeof( IDictionaryCmd ), typeof( ITupleCmd ),
                       typeof( INullableTupleCmd ), typeof( INullableIntCmd ), typeof( IIntCmd ), typeof( INotNullStringCmd ) );

        // A reference type at the root is nullable...
        var s = SharedArgument( b, typeof( IStringCmd ) );
        s.Type.ShouldBe( typeof( string ) );
        s.IsNullable.ShouldBeTrue();
        // ...unless the parameter has the notnull constraint.
        var nn = SharedArgument( b, typeof( INotNullStringCmd ) );
        nn.Type.ShouldBe( typeof( string ) );
        nn.IsNullable.ShouldBeFalse();

        // Every nested reference type is not-null, whatever the declaration.
        var l = (ICollectionPocoType)SharedArgument( b, typeof( IListCmd ) );
        l.IsNullable.ShouldBeTrue();
        l.ItemTypes[0].IsNullable.ShouldBeFalse();

        var a = (ICollectionPocoType)SharedArgument( b, typeof( IArrayCmd ) );
        a.IsNullable.ShouldBeTrue();
        a.ItemTypes[0].IsNullable.ShouldBeFalse();

        var d = (ICollectionPocoType)SharedArgument( b, typeof( IDictionaryCmd ) );
        d.IsNullable.ShouldBeTrue();
        d.ItemTypes[0].IsNullable.ShouldBeFalse();
        d.ItemTypes[1].IsNullable.ShouldBeFalse();
        // Value types are exact.
        ((ICollectionPocoType)d.ItemTypes[1]).ItemTypes[0].IsNullable.ShouldBeTrue();

        // Tuple names are lost.
        var t = (IRecordPocoType)SharedArgument( b, typeof( ITupleCmd ) );
        t.IsNullable.ShouldBeFalse();
        t.Fields.Select( f => f.IsUnnamed ).ShouldBe( [true, true] );
        t.Fields[0].Type.IsNullable.ShouldBeFalse();
        t.Fields[1].Type.IsNullable.ShouldBeFalse();
        ((ICollectionPocoType)t.Fields[1].Type).ItemTypes[0].IsNullable.ShouldBeFalse();

        SharedArgument( b, typeof( INullableTupleCmd ) ).IsNullable.ShouldBeTrue();

        var ni = SharedArgument( b, typeof( INullableIntCmd ) );
        ni.Type.ShouldBe( typeof( int? ) );
        ni.IsNullable.ShouldBeTrue();
        var i = SharedArgument( b, typeof( IIntCmd ) );
        i.Type.ShouldBe( typeof( int ) );
        i.IsNullable.ShouldBeFalse();
    }

    [CKTypeDefiner]
    public partial interface IBare<T1, T2> : IPoco { }

    public partial interface IUsesBare : IBare<string, int> { }

    [Test]
    public void a_generic_definition_needs_no_static_property()
    {
        var b = Build( typeof( IUsesBare ) );
        var t1 = SharedArgument( b, typeof( IUsesBare ), 0 );
        t1.Type.ShouldBe( typeof( string ) );
        t1.IsNullable.ShouldBeTrue();
        var t2 = SharedArgument( b, typeof( IUsesBare ), 1 );
        t2.Type.ShouldBe( typeof( int ) );
        t2.IsNullable.ShouldBeFalse();
    }
}
