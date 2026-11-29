using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace CK.Engine.ReaDI;

enum MarkerKind
{
    Starting,
    Ending,
    OnError,
    Closed
}

static class TypeKinds
{
    public static bool TryGetMarker( Type t, out MarkerKind kind, [NotNullWhen( true )] out Type? arg )
    {
        kind = default;
        arg = null;
        if( !t.IsGenericType || t.IsGenericTypeDefinition ) return false;
        var d = t.GetGenericTypeDefinition();
        if( d == typeof( Starting<> ) ) kind = MarkerKind.Starting;
        else if( d == typeof( Ending<> ) ) kind = MarkerKind.Ending;
        else if( d == typeof( OnError<> ) ) kind = MarkerKind.OnError;
        else if( d == typeof( Closed<> ) ) kind = MarkerKind.Closed;
        else return false;
        arg = t.GetGenericArguments()[0];
        return true;
    }

    /// <summary>
    /// Gets the parents that a type declares with <see cref="IReaDIScope{TParent}"/> (a valid scope type has one).
    /// </summary>
    public static List<Type> GetDeclaredParents( Type t )
    {
        var parents = new List<Type>();
        foreach( var i in t.GetInterfaces() )
        {
            if( i.IsGenericType && i.GetGenericTypeDefinition() == typeof( IReaDIScope<> ) )
            {
                parents.Add( i.GetGenericArguments()[0] );
            }
        }
        return parents;
    }

    /// <summary>
    /// A type of the .NET runtime is never a product: a product is a type made for it.
    /// </summary>
    public static bool IsRuntimeType( Type t )
    {
        return t.Namespace is string ns && (ns == "System" || ns.StartsWith( "System.", StringComparison.Ordinal ));
    }

    /// <summary>
    /// Gets the T of a type that is an IEnumerable&lt;T&gt; (an array, a list, an ImmutableArray&lt;T&gt;...).
    /// </summary>
    public static Type? GetEnumerableItemType( Type t )
    {
        if( t.IsArray ) return t.GetElementType();
        if( t.IsGenericType && t.GetGenericTypeDefinition() == typeof( IEnumerable<> ) )
        {
            return t.GetGenericArguments()[0];
        }
        foreach( var i in t.GetInterfaces() )
        {
            if( i.IsGenericType && i.GetGenericTypeDefinition() == typeof( IEnumerable<> ) )
            {
                return i.GetGenericArguments()[0];
            }
        }
        return null;
    }
}
