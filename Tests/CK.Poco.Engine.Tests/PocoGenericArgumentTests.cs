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

    public partial interface IItem : IPoco { }

    public partial interface IDecl0 : ICmd<string> { }
    public partial interface IDecl1 : ICmd<string?> { }
    public partial interface IDecl2 : ICmd<List<string?>?> { }
    public partial interface IDecl3 : ICmd<string?[]> { }
    public partial interface IDecl4 : ICmd<Dictionary<string, List<int?>>> { }
    public partial interface IDecl5 : ICmd<int> { }
    public partial interface IDecl6 : ICmd<int?> { }
    public partial interface IDecl7 : ICmd<(string A, List<string>? B)> { }
    public partial interface IDecl8 : ICmd<(int, string)?> { }
    public partial interface IDecl9 : ICmd<(int A, (string B, int) C)> { }
    public partial interface IDecl10 : ICmd<IItem?> { }

    // The same declared types, on properties: the type system reads them with NullabilityInfoContext.
    static class Probes
    {
        public static string P0 => default!;
        public static string? P1 => default;
        public static List<string?>? P2 => default;
        public static string?[] P3 => default!;
        public static Dictionary<string, List<int?>> P4 => default!;
        public static int P5 => default;
        public static int? P6 => default;
        public static (string A, List<string>? B) P7 => default;
        public static (int, string)? P8 => default;
        public static (int A, (string B, int) C) P9 => default;
        public static IItem? P10 => default;
        public static List<(int A, string? B)> P11 => default!;
    }

    [CKTypeDefiner]
    public partial interface IListQuery<T> : ICmd<List<T>> { }

    public partial interface IThroughIntermediate : IListQuery<(int A, string? B)> { }

    [Test]
    public void a_base_reached_through_an_intermediate_generic_base_has_the_declared_argument()
    {
        var b = Build( typeof( IThroughIntermediate ) );
        var cmd = b.FindByType<IAbstractPocoType>( typeof( ICmd<List<(int, string)>> ) ).ShouldNotBeNull();
        b.FindByType<IPrimaryPocoType>( typeof( IThroughIntermediate ) ).ShouldNotBeNull()
         .GetDeclaredGenericArgument( cmd, 0 )
         .ShouldBeSameAs( b.Register( TestHelper.Monitor, typeof( Probes ).GetProperty( "P11" )! ) );
    }

    static IPocoType Declared( PocoTypeSystemBuilder builder, Type poco )
        => builder.FindByType<IPrimaryPocoType>( poco ).ShouldNotBeNull().GetDeclaredGenericArgument( Instance( builder, poco ), 0 );

    [TestCase( typeof( IDecl0 ), "P0" )]
    [TestCase( typeof( IDecl1 ), "P1" )]
    [TestCase( typeof( IDecl2 ), "P2" )]
    [TestCase( typeof( IDecl3 ), "P3" )]
    [TestCase( typeof( IDecl4 ), "P4" )]
    [TestCase( typeof( IDecl5 ), "P5" )]
    [TestCase( typeof( IDecl6 ), "P6" )]
    [TestCase( typeof( IDecl7 ), "P7" )]
    [TestCase( typeof( IDecl8 ), "P8" )]
    [TestCase( typeof( IDecl9 ), "P9" )]
    [TestCase( typeof( IDecl10 ), "P10" )]
    public void the_declared_argument_is_the_written_one( Type command, string probe )
    {
        var b = Build( command, typeof( IItem ) );
        // The type system caches a type per nullability and tuple names: the same object is the same type.
        Declared( b, command ).ShouldBeSameAs( b.Register( TestHelper.Monitor, typeof( Probes ).GetProperty( probe )! ) );
    }

    public partial interface INestedCmd : ICmd<ICmd<string>> { }

    [Test]
    public void a_generic_abstract_Poco_argument_keeps_its_nullability()
    {
        var b = Build( typeof( INestedCmd ), typeof( IDecl0 ) );
        var declared = Declared( b, typeof( INestedCmd ) );
        declared.Type.ShouldBe( typeof( ICmd<string> ) );
        declared.IsNullable.ShouldBeFalse();
    }

    [Test]
    public void a_set_that_includes_a_family_includes_its_declared_arguments()
    {
        var b = Build( typeof( IDecl7 ) );
        var declared = Declared( b, typeof( IDecl7 ) );
        declared.ShouldNotBeSameAs( Instance( b, typeof( IDecl7 ) ).GenericArguments[0].Type );
        var ts = b.Lock( TestHelper.Monitor );
        ts.SetManager.Empty.Include( [ts.FindByType( typeof( IDecl7 ) )!] ).Contains( declared ).ShouldBeTrue();
    }

    [CKTypeDefiner]
    public partial interface IBaseListQuery : ICmd<(int X, string? Y)> { }

    public partial interface IListQuery : IBaseListQuery { }

    public partial interface IListQueryExt : IListQuery, ICmd<(int X, string Y)> { }

    [Test]
    public void a_set_that_includes_a_family_includes_the_declared_arguments_of_its_abstract_bases()
    {
        var b = Build( typeof( IListQueryExt ) );
        var instance = Instance( b, typeof( IListQuery ) );
        var onBase = b.FindByType<IAbstractPocoType>( typeof( IBaseListQuery ) ).ShouldNotBeNull().GetDeclaredGenericArgument( instance, 0 );
        // Only the abstract base declares this one: no field nor shared argument reaches it.
        ((IRecordPocoType)onBase).Fields[1].Type.IsNullable.ShouldBeTrue();
        var ts = b.Lock( TestHelper.Monitor );
        ts.SetManager.Empty.Include( [ts.FindByType( typeof( IListQuery ) )!] ).Contains( onBase ).ShouldBeTrue();
    }

    [Test]
    public void a_set_rooted_on_an_abstract_base_includes_the_arguments_it_declares()
    {
        var b = Build( typeof( IListQueryExt ) );
        var instance = Instance( b, typeof( IListQuery ) );
        var onBase = b.FindByType<IAbstractPocoType>( typeof( IBaseListQuery ) ).ShouldNotBeNull().GetDeclaredGenericArgument( instance, 0 );
        var ts = b.Lock( TestHelper.Monitor );
        ts.SetManager.Empty.Include( [ts.FindByType( typeof( IBaseListQuery ) )!] ).Contains( onBase ).ShouldBeTrue();
    }

    [Test]
    public void an_abstract_base_that_no_family_implements_is_not_an_error()
    {
        // A library's abstract base in an App that doesn't implement it: its generic base isn't registered.
        var b = Build( typeof( IBaseQuery ), typeof( IListQueryExt ) );
        b.FindByType( typeof( ICmd<string> ) ).ShouldBeNull();
    }

    [CKTypeDefiner]
    public partial interface IBaseQuery : ICmd<string> { }

    public partial interface IMyQuery : IBaseQuery { }

    [Test]
    public void an_abstract_base_declares_for_its_families()
    {
        var b = Build( typeof( IMyQuery ) );
        var instance = Instance( b, typeof( IMyQuery ) );
        var my = Declared( b, typeof( IMyQuery ) );
        my.Type.ShouldBe( typeof( string ) );
        my.IsNullable.ShouldBeFalse();
        b.FindByType<IAbstractPocoType>( typeof( IBaseQuery ) ).ShouldNotBeNull()
         .GetDeclaredGenericArgument( instance, 0 ).ShouldBeSameAs( my );
    }

    [CKTypeDefiner]
    public partial interface IBaseItemQuery : ICmd<IItem?> { }

    public partial interface IItemQuery : IBaseItemQuery { }

    public partial interface IItemQueryExt : IItemQuery, ICmd<IItem> { }

    [Test]
    public void a_family_narrows_its_abstract_base()
    {
        var b = Build( typeof( IItemQueryExt ), typeof( IItem ) );
        var instance = Instance( b, typeof( IItemQuery ) );
        var onBase = b.FindByType<IAbstractPocoType>( typeof( IBaseItemQuery ) ).ShouldNotBeNull().GetDeclaredGenericArgument( instance, 0 );
        onBase.Type.ShouldBe( typeof( IItem ) );
        onBase.IsNullable.ShouldBeTrue();
        var onFamily = Declared( b, typeof( IItemQuery ) );
        onFamily.Type.ShouldBe( typeof( IItem ) );
        onFamily.IsNullable.ShouldBeFalse();
    }

#nullable disable
    public partial interface IOldCmd : ICmd<string> { }
#nullable restore

    [Test]
    public void without_attribute_the_shared_argument_applies()
    {
        var b = Build( typeof( IOldCmd ) );
        var declared = Declared( b, typeof( IOldCmd ) );
        declared.ShouldBeSameAs( Instance( b, typeof( IOldCmd ) ).GenericArguments[0].Type );
        declared.IsNullable.ShouldBeTrue();
    }

    public partial interface IItemCmd : ICmd<IItem?> { }
    public partial interface IItemCmdExt : IItemCmd, ICmd<IItem> { }

    // C# refuses other tuple names for one interface in an interface list (CS8140): only a hand-written attribute
    // can declare them, on an interface that declares no generic base itself.
    public partial interface ITupleMergeCmd : ICmd<(int, string)> { }
    [PocoGenericBase( typeof( ICmd<(int, string)> ), new byte[] { 0, 1 }, new string?[] { "A", "B" } )]
    public partial interface ITupleMergeCmdExt : ITupleMergeCmd { }

    [Test]
    public void the_merge_keeps_the_most_specialized()
    {
        var b = Build( typeof( IItemCmdExt ), typeof( ITupleMergeCmdExt ), typeof( IItem ) );
        var item = Declared( b, typeof( IItemCmd ) );
        item.Type.ShouldBe( typeof( IItem ) );
        item.IsNullable.ShouldBeFalse();
        var tuple = (IRecordPocoType)Declared( b, typeof( ITupleMergeCmd ) );
        tuple.Fields.Select( f => f.Name ).ShouldBe( ["A", "B"] );
    }

    public partial interface ICrossCmd : ICmd<(string?, string)> { }
    public partial interface ICrossCmdExt : ICrossCmd, ICmd<(string, string?)> { }

    public partial interface IOtherNamesCmd : ICmd<(int A, int B)> { }
    [PocoGenericBase( typeof( ICmd<(int, int)> ), new byte[] { 0 }, new string?[] { "X", "Y" } )]
    public partial interface IOtherNamesCmdExt : IOtherNamesCmd { }

    [TestCase( typeof( ICrossCmdExt ), "ICrossCmd" )]
    [TestCase( typeof( IOtherNamesCmdExt ), "IOtherNamesCmd" )]
    public void crossing_declarations_are_an_error( Type poco, string name )
    {
        var cache = new GlobalTypeCache();
        var builder = new PocoTypeSystemBuilder( new ExtMemberInfoFactory() );
        using( TestHelper.Monitor.CollectTexts( out var logs ) )
        {
            builder.Initialize( TestHelper.Monitor, [cache.Get( poco )] ).ShouldBeFalse();
            logs.ShouldContain( l => l.StartsWith( "Generic argument 'TResult' of '" )
                                     && l.Contains( $"PocoGenericArgumentTests.{name}'" )
                                     && l.EndsWith( "': these declarations are incompatible." ) );
        }
    }

    [PocoGenericBase( typeof( ICmd<string> ), new byte[] { 1, 1 }, new string?[] { } )]
    public partial interface IBadCmd : ICmd<string> { }

    [PocoGenericBase( typeof( ICmd<string> ), new byte[] { 1 }, new string?[] { } )]
    public partial interface INotABaseCmd : IPoco { }

    [TestCase( typeof( IBadCmd ), "Invalid [PocoGenericBase] on 'PocoGenericArgumentTests.IBadCmd': its flags or tuple names don't fit '" )]
    [TestCase( typeof( INotABaseCmd ), "Invalid [PocoGenericBase] on 'PocoGenericArgumentTests.INotABaseCmd': '" )]
    public void a_misfit_attribute_is_an_error( Type poco, string start )
    {
        var cache = new GlobalTypeCache();
        var builder = new PocoTypeSystemBuilder( new ExtMemberInfoFactory() );
        using( TestHelper.Monitor.CollectTexts( out var logs ) )
        {
            builder.Initialize( TestHelper.Monitor, [cache.Get( poco ), cache.Get( typeof( IDecl0 ) )] ).ShouldBeFalse();
            logs.ShouldContain( l => l.StartsWith( start ) );
        }
    }
}
