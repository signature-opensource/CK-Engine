using CK.CodeGen;
using CK.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CK.Setup;

public sealed partial class PocoTypeSystemBuilder
{
    // A generic argument as one interface declares it.
    sealed record Declaration( IPocoType Type, IExtNullabilityInfo Nullability, string?[] TupleNames, Type Declarer );

    // The declarations of one interface: its generic Poco bases' arguments.
    sealed record InterfaceDeclaration( IAbstractPocoType Instance, int Index, Declaration Declaration );

    bool InitializeDeclaredGenericArguments( IActivityMonitor monitor, PocoType.PrimaryPocoType[] primaries, List<IAbstractPocoType> abstracts )
    {
        bool success = true;
        // Each interface is read once: it may be shared by families and abstract Pocos.
        var cache = new Dictionary<Type, List<InterfaceDeclaration>?>();
        foreach( var p in primaries )
        {
            var interfaces = p.SecondaryTypes.Select( s => s.Type ).Prepend( p.Type ).Concat( p.AllAbstractTypes.Select( a => a.Type ) );
            var declared = Merge( monitor, interfaces, cache, ref success );
            if( declared != null ) p.SetDeclaredGenericArguments( declared );
        }
        foreach( var a in abstracts )
        {
            // A generic abstract Poco is an instance: what it declares applies to the Pocos that implement it.
            if( a.IsGenericType ) continue;
            var declared = Merge( monitor, a.AllGeneralizations.Select( g => g.Type ).Prepend( a.Type ), cache, ref success );
            if( declared != null ) ((PocoType.AbstractPocoType)a).SetDeclaredGenericArguments( declared );
        }
        return success;
    }

    Dictionary<(IAbstractPocoType, int), IPocoType>? Merge( IActivityMonitor monitor,
                                                            IEnumerable<Type> interfaces,
                                                            Dictionary<Type, List<InterfaceDeclaration>?> cache,
                                                            ref bool success )
    {
        Dictionary<(IAbstractPocoType, int), Declaration>? winners = null;
        foreach( var i in interfaces )
        {
            if( !cache.TryGetValue( i, out var declarations ) )
            {
                declarations = ReadDeclarations( monitor, i, ref success );
                cache.Add( i, declarations );
            }
            if( declarations == null ) continue;
            winners ??= new Dictionary<(IAbstractPocoType, int), Declaration>();
            foreach( var (instance, index, d) in declarations )
            {
                if( !winners.TryGetValue( (instance, index), out var w ) || Refines( d, w ) )
                {
                    winners[(instance, index)] = d;
                }
                else if( !Refines( w, d ) )
                {
                    monitor.Error( $"Generic argument '{instance.GenericArguments[index].Parameter.Name}' of '{instance.Type:C}' is declared as '{w.Type.CSharpName}' " +
                                   $"by '{w.Declarer:C}' and as '{d.Type.CSharpName}' by '{d.Declarer:C}': these declarations are incompatible." );
                    success = false;
                }
            }
        }
        return winners?.ToDictionary( kv => kv.Key, kv => kv.Value.Type );
    }

    List<InterfaceDeclaration>? ReadDeclarations( IActivityMonitor monitor, Type i, ref bool success )
    {
        List<InterfaceDeclaration>? result = null;
        foreach( var a in i.GetCustomAttributes<PocoGenericBaseAttribute>( false ) )
        {
            var b = a.GenericBase;
            if( !i.GetInterfaces().Contains( b ) || !typeof( IPoco ).IsAssignableFrom( b ) )
            {
                monitor.Error( $"Invalid [PocoGenericBase] on '{i:C}': '{b:C}' is not one of its generic Poco bases." );
                success = false;
                continue;
            }
            var registered = FindByType( b );
            // A generic Poco base that no family implements isn't registered: nobody can ask for its arguments.
            if( registered == null ) continue;
            if( registered.NonNullable is not IAbstractPocoType instance || !instance.IsGenericType )
            {
                monitor.Error( $"Invalid [PocoGenericBase] on '{i:C}': '{b:C}' is not one of its generic Poco bases." );
                success = false;
                continue;
            }
            var args = b.GetGenericArguments();
            var decoded = new (IExtNullabilityInfo Nullability, string?[] Names)[args.Length];
            bool fit;
            try
            {
                int flag = 0;
                int name = 0;
                for( int iArg = 0; iArg < args.Length; ++iArg )
                {
                    var nullability = ExtNullabilityInfo.FromFlags( args[iArg], a.Flags, ref flag );
                    // Each argument takes the names of its own tuples (none when no tuple has a name).
                    int count = a.TupleNames.Length == 0 ? 0 : TupleElementCount( args[iArg] );
                    if( name + count > a.TupleNames.Length ) throw new ArgumentException( "Too few tuple names." );
                    decoded[iArg] = (nullability, a.TupleNames[name..(name + count)]);
                    name += count;
                }
                fit = flag == a.Flags.Length && name == a.TupleNames.Length;
            }
            catch( ArgumentException )
            {
                fit = false;
            }
            if( !fit )
            {
                monitor.Error( $"Invalid [PocoGenericBase] on '{i:C}': its flags or tuple names don't fit '{b:C}'." );
                success = false;
                continue;
            }
            for( int iArg = 0; iArg < args.Length; ++iArg )
            {
                var (nullability, names) = decoded[iArg];
                var info = new ExtGenericArgumentInfo( args[iArg],
                                                       nullability,
                                                       names,
                                                       $"generic argument '{instance.GenericArguments[iArg].Parameter.Name}' of '{b:C}' declared by '{i:C}'" );
                var t = Register( monitor, info );
                if( t == null )
                {
                    success = false;
                    continue;
                }
                (result ??= new List<InterfaceDeclaration>()).Add( new InterfaceDeclaration( instance, iArg, new Declaration( t, nullability, names, i ) ) );
            }
        }
        return result;
    }

    // shortcut: a tuple of more than 7 elements counts as its 7 first ones and a nested tuple (the generator writes no
    // attribute for them), upgrade when a hand-written attribute needs one.
    static int TupleElementCount( Type t )
    {
        if( t.IsArray ) return TupleElementCount( t.GetElementType()! );
        if( !t.IsGenericType ) return 0;
        var args = t.GetGenericArguments();
        int count = t.IsValueTuple() ? args.Length : 0;
        foreach( var a in args ) count += TupleElementCount( a );
        return count;
    }

    // True when a is at least as specialized as b: not-null wherever b is not-null, and b's name wherever b has one.
    static bool Refines( Declaration a, Declaration b )
    {
        for( int i = 0; i < b.TupleNames.Length; ++i )
        {
            if( b.TupleNames[i] != null && (a.TupleNames.Length == 0 || a.TupleNames[i] != b.TupleNames[i]) ) return false;
        }
        return Refines( a.Nullability, b.Nullability );

        static bool Refines( IExtNullabilityInfo a, IExtNullabilityInfo b )
        {
            if( a.IsNullable && !b.IsNullable ) return false;
            if( a.ElementType != null ) return Refines( a.ElementType, b.ElementType! );
            for( int i = 0; i < a.GenericTypeArguments.Count; ++i )
            {
                if( !Refines( a.GenericTypeArguments[i], b.GenericTypeArguments[i] ) ) return false;
            }
            return true;
        }
    }
}
