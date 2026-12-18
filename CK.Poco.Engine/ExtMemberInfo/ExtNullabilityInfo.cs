using CK.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

namespace CK.Setup;

sealed class ExtNullabilityInfo : IExtNullabilityInfo
{
    readonly Type _type;
    readonly object _subTypes;
    readonly bool _isNullable;
    readonly bool _useReadState;
    readonly bool _homogeneous;

    internal ExtNullabilityInfo( NullabilityInfo nInfo, bool useReadState, bool singleState )
    {
        if( (_type = nInfo.Type).IsByRef ) _type = _type.GetElementType()!;
        _useReadState = useReadState;
        _isNullable = useReadState ? nInfo.ReadState != NullabilityState.NotNull : nInfo.WriteState != NullabilityState.NotNull;
        _homogeneous = singleState || nInfo.ReadState == nInfo.WriteState;
        if( nInfo.ElementType != null )
        {
            var s = new ExtNullabilityInfo( nInfo.ElementType, useReadState, true );
            _subTypes = s;
        }
        else if( nInfo.GenericTypeArguments.Length > 0 )
        {
            var a = new IExtNullabilityInfo[nInfo.GenericTypeArguments.Length];
            for( int i = 0; i < nInfo.GenericTypeArguments.Length; ++i )
            {
                var s = new ExtNullabilityInfo( nInfo.GenericTypeArguments[i], useReadState, true );
                a[i] = s;
            }
            _subTypes = a;
        }
        else
        {
            _subTypes = Array.Empty<ExtNullabilityInfo>();
        }
    }

    /// <summary>
    /// "Fake" builder: reference types are all nullable.
    /// </summary>
    /// <param name="type">The root type.</param>
    public ExtNullabilityInfo( Type type )
    {
        _type = type;
        _useReadState = true;
        _homogeneous = true;
        if( type.IsValueType )
        {
            if( type.IsGenericType )
            {
                var tGen = type.GetGenericTypeDefinition();
                var args = type.GetGenericArguments();
                if( tGen == typeof( Nullable<> ) )
                {
                    _subTypes = new[] { new ExtNullabilityInfo( args[0], false ) };
                    _isNullable = true;
                }
                else
                {
                    _isNullable = false;
                    _subTypes = CreateFromArgs( args );
                }
            }
            else
            {
                _subTypes = Array.Empty<ExtNullabilityInfo>();
                _isNullable = false;
            }
        }
        else
        {
            _isNullable = true;
            if( type.IsArray )
            {
                _subTypes = new ExtNullabilityInfo( type.GetElementType()! );
            }
            else if( type.IsGenericType )
            {
                var args = CreateFromArgs( type.GetGenericArguments() );
                if( type.GetGenericTypeDefinition() == typeof( Dictionary<,> ) )
                {
                    args[0] = args[0].ToNonNullable();
                }
                _subTypes = args;
            }
            else
            {
                _subTypes = Array.Empty<ExtNullabilityInfo>();
            }
        }

        static ExtNullabilityInfo[] CreateFromArgs( Type[] args )
        {
            var s = new ExtNullabilityInfo[args.Length];
            for( int i = 0; i < args.Length; i++ )
            {
                s[i] = new ExtNullabilityInfo( args[i] );
            }
            return s;
        }
    }

    internal ExtNullabilityInfo( Type type, bool isNullable )
    {
        Throw.CheckArgument( !type.IsGenericType && !type.IsArray );
        _type = type;
        _subTypes = Array.Empty<IReadOnlyList<IExtNullabilityInfo>>();
        _isNullable = isNullable;
        _useReadState = true;
        _homogeneous = true;
    }

    ExtNullabilityInfo( Type t, object subTypes, bool isNullable, bool useReadState, bool homogeneous )
    {
        Throw.DebugAssert( t != null );
        Throw.DebugAssert( !t.IsValueType || isNullable == (Nullable.GetUnderlyingType( t ) != null) );
        _type = t;
        _subTypes = subTypes;
        _isNullable = isNullable;
        _useReadState = useReadState;
        _homogeneous = homogeneous;
    }

    /// <summary>
    /// The nullability of a generic argument that nothing describes: the root is nullable for a reference type unless
    /// <paramref name="rootNotNull"/>, every nested reference type is not-null, value types follow the type. These are
    /// the results that the static property of a generic definition used to give.
    /// </summary>
    /// <param name="type">The generic argument.</param>
    /// <param name="rootNotNull">True when the generic parameter has the notnull constraint.</param>
    /// <returns>The nullability.</returns>
    internal static ExtNullabilityInfo ForGenericArgument( Type type, bool rootNotNull )
    {
        int index = 0;
        return Decode( type, default, ref index, rootNotNull ? (byte)1 : (byte)2 );
    }

    /// <summary>
    /// Decodes the compiler's nullable flags of a type (the format of its NullableAttribute, as NullabilityInfoContext
    /// reads it, never compressed), starting at <paramref name="index"/>.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="flags">The flags.</param>
    /// <param name="index">The index of the first flag of the type, then the index of the flag that follows it.</param>
    /// <returns>The nullability.</returns>
    /// <exception cref="ArgumentException">Too few flags, a flag that isn't 0 for a generic value type, or a 0 (oblivious) for a reference type.</exception>
    internal static ExtNullabilityInfo FromFlags( Type type, ReadOnlySpan<byte> flags, ref int index ) => Decode( type, flags, ref index, 0 );

    // When rootFlag is not 0, no flag is read: the root reference type gets rootFlag, the nested ones are not-null.
    static ExtNullabilityInfo Decode( Type type, ReadOnlySpan<byte> flags, ref int index, byte rootFlag )
    {
        bool isNullable;
        Type u = type;
        if( type.IsValueType )
        {
            var underlying = Nullable.GetUnderlyingType( type );
            isNullable = underlying != null;
            if( underlying != null ) u = underlying;
            if( u.IsGenericType && rootFlag == 0 && Read( flags, ref index ) != 0 )
            {
                throw new ArgumentException( $"The flag of the generic value type '{u:C}' must be 0.", nameof( flags ) );
            }
        }
        else
        {
            var f = rootFlag != 0 ? rootFlag : Read( flags, ref index );
            if( f != 1 && f != 2 ) throw new ArgumentException( $"Invalid flag '{f}' for the reference type '{type:C}'.", nameof( flags ) );
            isNullable = f == 2;
        }
        byte nested = rootFlag != 0 ? (byte)1 : (byte)0;
        object subTypes;
        if( u.IsArray )
        {
            subTypes = Decode( u.GetElementType()!, flags, ref index, nested );
        }
        else if( u.IsGenericType )
        {
            var args = u.GetGenericArguments();
            var a = new IExtNullabilityInfo[args.Length];
            for( int i = 0; i < args.Length; ++i ) a[i] = Decode( args[i], flags, ref index, nested );
            subTypes = a;
        }
        else
        {
            subTypes = Array.Empty<ExtNullabilityInfo>();
        }
        return new ExtNullabilityInfo( type, subTypes, isNullable, true, true );

        static byte Read( ReadOnlySpan<byte> flags, ref int index )
        {
            if( index >= flags.Length ) throw new ArgumentException( "Too few flags.", nameof( flags ) );
            return flags[index++];
        }
    }

    internal ExtNullabilityInfo( Type t, IExtNullabilityInfo a, bool isNullable )
    {
        Throw.DebugAssert( !t.IsValueType && ((t.IsGenericType && t.GenericTypeArguments.Length == 1) || t.IsSZArray) );
        _type = t;
        _subTypes = t.IsSZArray ? a : new[] { a };
        _isNullable = isNullable;
        _useReadState = true;
        _homogeneous = true;
    }

    internal ExtNullabilityInfo( Type t, IExtNullabilityInfo a0, IExtNullabilityInfo a1, bool isNullable )
    {
        Throw.DebugAssert( !t.IsValueType && t.IsGenericType && t.GetGenericTypeDefinition().GetGenericArguments().Length == 2 );
        _type = t;
        _subTypes = new[] { a0, a1 };
        _isNullable = isNullable;
        _useReadState = true;
        _homogeneous = true;
    }

    public Type Type => _type;

    public bool IsNullable => _isNullable;

    public bool ReflectsReadState => _useReadState || _homogeneous;

    public bool ReflectsWriteState => !_useReadState || _homogeneous;

    public bool IsHomogeneous => _homogeneous;

    internal ExtNullabilityInfo ToNonNullable()
    {
        if( !_isNullable ) return this;
        var t = _type;
        if( t.IsValueType )
        {
            t = Nullable.GetUnderlyingType( t );
            Throw.DebugAssert( t != null );
        }
        return new ExtNullabilityInfo( t, _subTypes, false, _useReadState, _homogeneous );
    }

    IExtNullabilityInfo IExtNullabilityInfo.ToNonNullable() => ToNonNullable();

    public IExtNullabilityInfo ToNullable()
    {
        if( _isNullable ) return this;
        var t = _type;
        if( t.IsValueType )
        {
            t = typeof( Nullable<> ).MakeGenericType( _type );
        }
        return new ExtNullabilityInfo( t, _subTypes, true, _useReadState, _homogeneous );
    }

    public IExtNullabilityInfo? ElementType => _subTypes as ExtNullabilityInfo;

    public IReadOnlyList<IExtNullabilityInfo> GenericTypeArguments => _subTypes as IReadOnlyList<IExtNullabilityInfo> ?? Array.Empty<ExtNullabilityInfo>();

    public IExtNullabilityInfo SetReferenceTypeDefinition( Type typeDefinition, bool? nullable )
    {
        Throw.CheckState( !Type.IsValueType && ElementType == null );
        Throw.CheckArgument( typeDefinition != null
                             && !typeDefinition.IsValueType
                             && typeDefinition.IsGenericTypeDefinition
                             && typeDefinition.GetGenericArguments().Length == GenericTypeArguments.Count );
        var t = typeDefinition.MakeGenericType( GenericTypeArguments.Select( a => a.Type ).ToArray() );
        return new ExtNullabilityInfo( t, _subTypes, nullable ?? _isNullable, _useReadState, _homogeneous );
    }

    public StringBuilder ToString( StringBuilder b )
    {
        if( _subTypes is ExtNullabilityInfo i )
        {
            i.ToString( b ).Append( "[]" );
        }
        else
        {
            b.Append( _type.Name );
            if( !_type.IsValueType && _subTypes is IExtNullabilityInfo[] a && a.Length > 0 )
            {
                b.Append( '<' );
                bool atLeastOne = false;
                foreach( var s in a )
                {
                    if( atLeastOne ) b.Append( ',' );
                    else atLeastOne = true;
                    ((ExtNullabilityInfo)s).ToString( b );
                }
                b.Append( '>' );
            }
        }
        return _isNullable ? b.Append( '?' ) : b;
    }

    public override string ToString() => ToString( new StringBuilder() ).ToString();

}
