using CK.CodeGen;
using CK.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;

namespace CK.Setup;

public sealed partial class PocoTypeSystemBuilder
{
    sealed class PocoPropertyBuilder
    {
        readonly PocoTypeSystemBuilder _system;
        PocoPropertyInfo? _props;
        IExtPropertyInfo? _bestProperty;
        PocoFieldAccessKind _fieldAccessKind;
        IPocoType? _bestReg;
        IExtMemberInfo? _defaultValueSource;
        FieldDefaultValue? _defaultValue;

        public PocoPropertyBuilder( PocoTypeSystemBuilder system )
        {
            _system = system;
        }

        public PrimaryPocoField? Build( IActivityMonitor monitor, PocoType.PrimaryPocoType p, PocoPropertyInfo props )
        {
            Throw.DebugAssert( props.DeclaredProperties.All( p => p.HomogeneousNullabilityInfo != null ) );
            _props = props;
            _bestProperty = null;
            _bestReg = null;
            _defaultValueSource = null;
            _defaultValue = null;
            _fieldAccessKind = PocoFieldAccessKind.AbstractReadOnly;
            if( !TryFindWritableAndCheckReadOnlys( monitor ) )
            {
                return null;
            }
            Throw.DebugAssert( _bestReg != null && _bestProperty != null );
            // Now that we know that there are no issues on the unified type across the property implementations,
            // checks the default value instance if there's one that will apply to the field.
            //
            // First, check the pathological case of an existing null default on a non null property.
            if( _defaultValue != null
                && _defaultValue.SimpleValue == null
                && !_bestReg.IsNullable )
            {
                monitor.Error( $"Invalid null DefaultValue attribute on non nullable property {props}: '{_bestReg.CSharpName}'." );
                return null;
            }

            if( _defaultValue != null
                && _defaultValue.SimpleValue != null
                && !_bestReg.Type.IsAssignableFrom( _defaultValue.SimpleValue.GetType() ) )
            {
                monitor.Error( $"Invalid DefaultValue attribute on {props}: default value {_defaultValue} is not compatible with type '{_bestReg.CSharpName}'." );
                return null;
            }
            return new PrimaryPocoField( props,
                                         _bestReg,
                                         _fieldAccessKind,
                                         p,
                                         _defaultValue );
        }

        /// <summary>
        /// One pass on the declared properties, computing the default values and
        /// trying to find a writable property: if it exists, it fixes the type and
        /// the read only properties are challenged against the writable one.
        /// </summary>
        bool TryFindWritableAndCheckReadOnlys( IActivityMonitor monitor )
        {
            Throw.DebugAssert( _props != null );
            List<(IExtPropertyInfo P, IPocoType T)>? abstractReadOnlyToCheck = null;
            foreach( var p in _props.DeclaredProperties )
            {
                if( !Add( monitor, p, ref abstractReadOnlyToCheck ) )
                {
                    return false;
                }
                if( _defaultValue == null )
                {
                    _defaultValue = FieldDefaultValue.CreateFromAttribute( monitor, _system.StringBuilderPool, p );
                    if( _defaultValue != null ) _defaultValueSource = p;
                }
                else
                {
                    Throw.DebugAssert( _defaultValueSource != null );
                    if( !_defaultValue.CheckSameOrNone( monitor, _defaultValueSource, _system.StringBuilderPool, p ) )
                    {
                        return false;
                    }
                }
            }
            if( abstractReadOnlyToCheck != null )
            {
                if( _bestReg == null )
                {
                    // Gets the first type that satisfies all the declared type.
                    (_bestProperty, _bestReg) = abstractReadOnlyToCheck.FirstOrDefault( c => abstractReadOnlyToCheck.All( a => c.T.IsSubTypeOf( a.T ) ) );
                    if( _bestReg == null )
                    {
                        var allProps = abstractReadOnlyToCheck.Select( p => $"Type {p.T.ToString()} of {p.P}" ).Concatenate( Environment.NewLine );
                        monitor.Error( $"Failed to infer a writable property type for read only {_props} types:{Environment.NewLine}{allProps}{Environment.NewLine}" +
                                       $"None of these types can unify all of them." );
                        return false;
                    }
                }
                else
                {
                    foreach( var (prop, type) in abstractReadOnlyToCheck )
                    {
                        if( !CheckAbstractReadOnlyTypeAgainstWritableOne( monitor, prop, type ) )
                        {
                            return false;
                        }
                    }
                }
            }
            return true;
        }

        bool Add( IActivityMonitor monitor, IExtPropertyInfo p, ref List<(IExtPropertyInfo, IPocoType)>? abstractReadOnlyToCheck )
        {
            Throw.DebugAssert( _props != null );
            var reg = _system.RegisterPocoField( monitor, p );
            if( reg == null ) return false;

            // Check record constraints:
            // - In a Poco field, records must be "Read Only Compliant".
            // - The only way to expose a record is through a ref property get:
            //   - No ref and { get; }: There is no point to allow records to be Abstract Read Only properties for 2 reasons:
            //      - the type is completely defined, there is no possible "specialization".
            //      - the "ref" can easily be forgotten by the developper, preventing the easy update of the value.
            //   - A { get; set; }: This could be allowed but this would be error prone since some record will be by ref and
            //     other by value. There is no point to allow this.
            if( reg is IRecordPocoType record )
            {
                // This is enough to test for "ref { get; }". ("ref { get; set; }" is invalid and { get; } has a !IsByRef type.
                if( !p.Type.IsByRef )
                {
                    monitor.Error( $"Property '{p.DeclaringType:N}.{p.Name}' must be a ref property: 'ref {reg.CSharpName} {p.Name} {{ get; }}'." );
                    return false;
                }
                if( !record.IsReadOnlyCompliant )
                {
                    var b = new StringBuilder();
                    DumpNonReadOnlyCompliantFields( b, record, 1 );
                    monitor.Error( $"Non read-only compliant types in '{p.DeclaringType:N}.{p.Name}':{b}" );
                    return false;
                }
            }

            if( p.PropertyInfo.CanWrite || p.Type.IsByRef )
            {
                _fieldAccessKind = p.Type.IsByRef ? PocoFieldAccessKind.IsByRef : PocoFieldAccessKind.HasSetter;

                if( !AddWritable( monitor, p, reg ) )
                {
                    return false;
                }
                // On success, always check that an abstract collection must not
                // have a setter and that any other type must be a regular property.
                Throw.DebugAssert( _bestReg != null );
                Throw.DebugAssert( "IRecordPocoType => ValueType.", _bestReg is not IRecordPocoType || _bestReg.Type.IsValueType );
                if( _bestReg is IRecordPocoType )
                {
                    Throw.DebugAssert( "Already checked.", p.Type.IsByRef );
                }
                else
                {
                    if( _bestReg is ICollectionPocoType c && c.IsAbstractCollection )
                    {
                        monitor.Error( $"Property '{p.DeclaringType:N}.{p.Name}' is an abstract {_bestReg.Kind}, it must be a read only property: " +
                                        $"'{_bestReg.CSharpName} {p.Name} {{ get; }}'." );
                        return false;
                    }
                    if( p.Type.IsByRef )
                    {
                        monitor.Error( $"Property '{p.DeclaringType:N}.{p.Name}' is not a record, it must not be a 'ref' property, only a regular property with a setter: '{_bestReg.CSharpName} {p.Name} {{ get; set; }}'." );
                        return false;
                    }
                }
                return true;
            }
            // The property is a simple { get; } and not a record. It may be
            //  - A non nullable "Abstract read only Property" that must be mapped to a writable property.
            //  - Or a real property that must be allocated.
            //  - Or a nullable property that is optional.

            Throw.DebugAssert( reg.Kind is not (PocoTypeKind.AnonymousRecord or PocoTypeKind.Record) );

            // Secondary and PrimaryPoco, IList, ISet and IDictionary:
            // real property if it is a non nullable and if it's not a IReadOnlyList/Set/Dictionary.
            // Error if concrete List, HashSet or Dictionary.
            if( !reg.IsNullable )
            {
                var isSecondaryPoco = reg.Kind is PocoTypeKind.SecondaryPoco;
                if( isSecondaryPoco )
                {
                    // "Type erasure" from Secondary to its Primary (same nullability).
                    reg = Unsafe.As<ISecondaryPocoType>( reg ).PrimaryPocoType;
                }
                if( isSecondaryPoco || reg.Kind == PocoTypeKind.PrimaryPoco )
                {
                    _fieldAccessKind = PocoFieldAccessKind.MutableReference;
                    return AddWritable( monitor, p, reg );
                }
                if( reg.Kind is PocoTypeKind.List or PocoTypeKind.HashSet or PocoTypeKind.Dictionary )
                {
                    var c = Unsafe.As<ICollectionPocoType>( reg );
                    if( !c.IsAbstractCollection )
                    {
                        monitor.Error( $"Property '{p.DeclaringType:N}.{p.Name}' is a concrete {reg.Kind} read only property. It must either " +
                                        $"have a setter {{ get; set; }} or be abstract: 'I{reg.CSharpName} {p.Name} {{ get; }}'." );
                        return false;
                    }
                    if( !c.IsAbstractReadOnly )
                    {
                        _fieldAccessKind = PocoFieldAccessKind.MutableReference;
                        return AddWritable( monitor, p, reg );
                    }
                }
            }

            // An "Abstract Read Only property" or a nullable optional property.
            if( _bestReg != null )
            {
                if( !CheckAbstractReadOnlyTypeAgainstWritableOne( monitor, p, reg ) )
                {
                    return false;
                }
            }
            else
            {
                abstractReadOnlyToCheck ??= new List<(IExtPropertyInfo, IPocoType)>();
                abstractReadOnlyToCheck.Add( (p, reg) );
            }
            return true;
        }

        static void DumpNonReadOnlyCompliantFields( StringBuilder b, IRecordPocoType record, int depth )
        {
            Throw.DebugAssert( !record.IsReadOnlyCompliant );
            foreach( var f in record.Fields )
            {
                if( f.Type.IsReadOnlyCompliant ) continue;
                if( f.Type is IRecordPocoType r )
                {
                    b.AppendLine().Append( ' ', depth * 2 ).Append( "in '" ).Append( f.Type.CSharpName ).Append( ' ' ).Append( f.Name ).Append( "':" );
                    DumpNonReadOnlyCompliantFields( b, r, depth + 1 );
                }
                else
                {
                    b.AppendLine().Append( ' ', depth * 2 ).Append( f.Type.CSharpName ).Append( ' ' ).Append( f.Name );
                }
            }
        }

        bool AddWritable( IActivityMonitor monitor, IExtPropertyInfo p, IPocoType reg )
        {
            if( _bestReg != null )
            {
                Throw.DebugAssert( _bestProperty != null );
                if( _bestReg.IsSamePocoType( reg ) )
                {
                    return true;
                }
                monitor.Error( $"Property type conflict between:{Environment.NewLine}{p.Type:C} {p.DeclaringType!:N}.{p.Name}{Environment.NewLine}And:{Environment.NewLine}{_bestProperty.Type:C} {_bestProperty.DeclaringType!:N}.{_bestProperty.Name}" );
                return false;
            }
            _bestProperty = p;
            _bestReg = reg;
            return true;
        }

        bool CheckAbstractReadOnlyTypeAgainstWritableOne( IActivityMonitor monitor, IExtPropertyInfo p, IPocoType type )
        {
            Throw.DebugAssert( _bestReg != null && _bestProperty != null );
            Throw.DebugAssert( !p.PropertyInfo.PropertyType.IsByRef && !p.PropertyInfo.CanWrite );
            if( !_bestReg.IsSubTypeOf( type ) )
            {
                monitor.OpenError( $"Read only {p} of type '{type}' is not compatible with {_bestReg}." );
                return false;
            }
            return true;
        }
    }
}
