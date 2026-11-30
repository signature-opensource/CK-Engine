using CK.Core;
using CK.TypeCache;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CK.Setup;

public sealed partial class PocoTypeSystemBuilder
{
    /// <summary>
    /// A Poco property: the merge by name of the properties declared by the interfaces of a family.
    /// <para>
    /// This is defined by at least one <see cref="DeclaredProperties"/>. When more than one exists, they must
    /// be compatible across the different interfaces.
    /// </para>
    /// </summary>
    internal sealed class PocoPropertyInfo
    {
        public PocoPropertyInfo( int initialIndex, string name )
        {
            DeclaredProperties = new List<IExtPropertyInfo>();
            Index = initialIndex;
            Name = name;
        }

        // Setter is used whenever a previous property actually has a AutoImplementationClaimAttribute
        // to offset the remaining indexes.
        public int Index { get; set; }

        public string Name { get; }

        public List<IExtPropertyInfo> DeclaredProperties { get; }

        /// <summary>
        /// Returns "'Name' on Poco interfaces: 'IPocoOne', 'IPocoTwo'"
        /// </summary>
        /// <returns>A readable string.</returns>
        public override string ToString() => $"Property '{Name}' on Poco interfaces: '{DeclaredProperties.Select( p => p.DeclaringType!.GetExternalNameOrCSharpName() ).Concatenate( "', '" )}'";
    }

    /// <summary>
    /// A discovered Poco family.
    /// </summary>
    sealed class PocoFamily
    {
        public PocoFamily( List<Type> interfaces,
                           bool isClosedPoco,
                           Type? closureInterface,
                           HashSet<Type> otherInterfaces,
                           List<PocoPropertyInfo> propertyList,
                           IReadOnlyList<PropertyInfo>? externallyImplementedProperties )
        {
            Interfaces = interfaces;
            IsClosedPoco = isClosedPoco;
            ClosureInterface = closureInterface;
            OtherInterfaces = otherInterfaces;
            PropertyList = propertyList;
            ExternallyImplementedProperties = externallyImplementedProperties ?? Array.Empty<PropertyInfo>();
        }

        // The first one is the primary interface.
        public List<Type> Interfaces { get; }

        public bool IsClosedPoco { get; }

        public Type? ClosureInterface { get; }

        // Initially the expanded set of all the interfaces: once the family is
        // created, the IPoco and the Interfaces are removed.
        public HashSet<Type> OtherInterfaces { get; }

        public List<PocoPropertyInfo> PropertyList { get; }

        public IReadOnlyList<PropertyInfo> ExternallyImplementedProperties { get; }

        public ExternalNameAttribute? ExternalName { get; private set; }

        public string? Name { get; private set; }

        public override string ToString() => $"Poco: {Interfaces[0].ToCSharpName()} ({Interfaces.Count} interfaces)";

        public bool InitializeNames( IActivityMonitor monitor )
        {
            Type primary = Interfaces[0];
            if( !TypeExtensions.TryGetExternalNames( monitor, primary, primary.GetCustomAttributesData(), out var externalName, warnOnCSharName: true ) )
            {
                return false;
            }
            ExternalName = externalName;
            var others = Interfaces.Skip( 1 ).Where( i => i.GetCustomAttributesData().Any( x => typeof( ExternalNameAttribute ).IsAssignableFrom( x.AttributeType ) ) );
            if( others.Any() )
            {
                monitor.Error( $"ExternalName attribute appear on '{others.Select( i => i.ToCSharpName( false ) ).Concatenate( "', '" )}'. Only the primary IPoco interface (i.e. '{primary:N}') should define the Poco names." );
                return false;
            }
            Name = ExternalName?.Name ?? primary.ToCSharpName();
            return true;
        }
    }

    /// <summary>
    /// Discovers the Poco families from the IPoco interfaces: groups the interfaces into families
    /// (the primary interface is the one that has no IPoco base interface), computes the closure
    /// interface, the abstract interfaces (definers) and merges the properties by name.
    /// <para>
    /// The interfaces are read from the type cache: an IPoco interface extends <see cref="IPoco"/>, a definer (an
    /// abstract IPoco) is a <see cref="ICachedType.IsTypeDefiner"/> and an excluded one is decorated by a
    /// <c>[ExcludedCKType]</c> or a <c>[StObjGen]</c> attribute (matched by name; the exclusion is not inherited).
    /// </para>
    /// </summary>
    sealed class FamilyDiscovery
    {
        sealed class InterfaceEntry
        {
            public readonly Type Type;
            public readonly InterfaceEntry Primary;
            public readonly List<Type>? RootCollector;

            public InterfaceEntry( Type type, InterfaceEntry? primary )
            {
                Type = type;
                if( primary != null )
                {
                    Throw.DebugAssert( "The root centralizes the collector.", primary.RootCollector != null );
                    Primary = primary;
                    primary.RootCollector.Add( type );
                }
                else
                {
                    Primary = this;
                    RootCollector = new List<Type>() { type };
                }
            }
        }

        readonly Dictionary<Type, InterfaceEntry?> _all;
        readonly List<List<Type>> _result;
        readonly IExtMemberInfoFactory _memberInfoFactory;
        // The definers are the abstract interfaces: they are registered even if no family implements them.
        readonly HashSet<Type> _definers;

        public FamilyDiscovery( IExtMemberInfoFactory memberInfoFactory )
        {
            _memberInfoFactory = memberInfoFactory;
            _all = new Dictionary<Type, InterfaceEntry?>();
            _result = new List<List<Type>>();
            _definers = new HashSet<Type>();
        }

        public void RegisterInterface( IActivityMonitor monitor, ICachedType t )
        {
            Throw.CheckArgument( "Only non excluded IPoco interfaces must be provided.",
                                 t.Type.IsInterface && !t.IsTypeDefinition && IsPocoInterface( t ) && !IsExcluded( t ) );
            DoRegisterInterface( monitor, t );
        }

        // IPoco itself or a (public) interface that extends it.
        static bool IsPocoInterface( ICachedType t ) => t.Type == typeof( IPoco ) || t.Interfaces.Any( i => i.Type == typeof( IPoco ) );

        // An [ExcludedCKType] or a [StObjGen] type (matched by name): the exclusion is not inherited.
        static bool IsExcluded( ICachedType t ) => t.AttributesData.Any( a => a.AttributeType.Name is "ExcludedCKTypeAttribute" or "StObjGenAttribute" );

        InterfaceEntry? DoRegisterInterface( IActivityMonitor monitor, ICachedType cachedType )
        {
            var t = cachedType.Type;
            Throw.DebugAssert( t.IsInterface && t.IsVisible && !t.IsGenericTypeDefinition && IsPocoInterface( cachedType ) && !IsExcluded( cachedType ) );
            if( t == typeof( IPoco ) || cachedType.IsTypeDefiner )
            {
                // Keep IPoco itself exclusion exception here.
                if( t != typeof( IPoco ) ) _definers.Add( t );
                return null;
            }
            if( !_all.TryGetValue( t, out var p ) )
            {
                p = TryCreateInterfaceEntry( monitor, cachedType );
                _all.Add( t, p );
                if( p != null && p.Primary == p ) _result.Add( p.RootCollector! );
            }
            return p;
        }

        InterfaceEntry? TryCreateInterfaceEntry( IActivityMonitor monitor, ICachedType cachedType )
        {
            var t = cachedType.Type;
            InterfaceEntry? singlePrimary = null;
            // The public interfaces, in the order of Type.GetInterfaces().
            var bs = cachedType.Interfaces;
            if( bs.Length == 0 ) return null;
            foreach( var b in bs )
            {
                if( b.Type == typeof( IPoco ) || b.IsTypeDefinition ) continue;
                // Attempts to register the base if and only if it is not a definer and it is a public interface.
                if( !b.Type.IsVisible ) continue;
                if( IsPocoInterface( b ) && !IsExcluded( b ) )
                {
                    var baseType = DoRegisterInterface( monitor, b );
                    // Excluded Poco interfaces are null here. Let's continue.
                    // Errors are detected by a collector on the monitor anyway.
                    if( baseType == null ) continue;
                    // Detect multiple root Poco.
                    if( singlePrimary != null )
                    {
                        if( singlePrimary != baseType.Primary )
                        {
                            monitor.Fatal( $"Poco interface '{t:N}' extends both '{singlePrimary.Type.Name}' and '{baseType.Primary.Type.Name}' (via '{baseType.Type.Name}')." );
                            return null;
                        }
                    }
                    else singlePrimary = baseType.Primary;
                }
            }
            return new InterfaceEntry( t, singlePrimary );
        }

        /// <summary>
        /// Creates the families and the abstract interfaces mapped to the families that implement them.
        /// </summary>
        /// <param name="monitor">The monitor to use.</param>
        /// <param name="families">The discovered families.</param>
        /// <param name="abstractInterfaces">The abstract interfaces mapped to the families that implement them.</param>
        /// <returns>True on success, false on error.</returns>
        public bool Build( IActivityMonitor monitor,
                           out List<PocoFamily> families,
                           out Dictionary<Type, List<PocoFamily>> abstractInterfaces )
        {
            families = new List<PocoFamily>();
            abstractInterfaces = new Dictionary<Type, List<PocoFamily>>();
            bool hasNameError = false;
            foreach( var signature in _result )
            {
                var family = CreateFamily( monitor, _memberInfoFactory, signature );
                if( family == null ) return false;
                families.Add( family );

                family.OtherInterfaces.Remove( typeof( IPoco ) );
                foreach( var t in signature ) family.OtherInterfaces.Remove( t );
                foreach( var e in family.OtherInterfaces )
                {
                    if( abstractInterfaces.TryGetValue( e, out var value ) )
                    {
                        value.Add( family );
                    }
                    else
                    {
                        abstractInterfaces.Add( e, new List<PocoFamily>() { family } );
                    }
                }
                hasNameError |= !family.InitializeNames( monitor );
            }
            // The registered abstracts without implementations appear
            // in the abstract interfaces with no implementation.
            foreach( var def in _definers )
            {
                if( !abstractInterfaces.ContainsKey( def ) )
                {
                    abstractInterfaces.Add( def, new List<PocoFamily>() );
                }
            }
            return !hasNameError && CheckNames( monitor, families );
        }

        static bool CheckNames( IActivityMonitor monitor, List<PocoFamily> families )
        {
            bool success = true;
            var names = new Dictionary<string, PocoFamily>();
            foreach( var r in families )
            {
                var extNames = r.ExternalName;
                if( extNames == null ) continue;
                Throw.DebugAssert( r.Name != null );
                foreach( var name in extNames.PreviousNames.Append( r.Name ) )
                {
                    if( names.TryGetValue( name, out var exists ) )
                    {
                        monitor.Error( $"The Poco name '{name}' clashes: both '{r.Interfaces[0]:N}' and '{exists.Interfaces[0]:N}' share it." );
                        success = false;
                    }
                    else names.Add( name, r );
                }
            }
            return success;
        }

        static PocoFamily? CreateFamily( IActivityMonitor monitor,
                                         IExtMemberInfoFactory memberInfoFactory,
                                         List<Type> interfaces )
        {
            // The first interface is the PrimaryInterface: we use its name to drive the implementation name.
            var primary = interfaces[0];
            if( primary.IsGenericType )
            {
                monitor.Error( $"The IPoco interface '{primary:N}' cannot be a generic type (different extensions could use different types for the same type parameter). Use the [CKTypeDefiner] attribute to define a generic IPoco." );
                return null;
            }
            var properties = new Dictionary<string, PocoPropertyInfo>();
            var propertyList = new List<PocoPropertyInfo>();
            List<PropertyInfo>? externallyImplementedPropertyList = null;
            List<string>? dimPropertyNames = null;

            // This is required to handle "abstract" IPoco (CKTypeDefiner "base type"): interfaces list
            // contains only actual IPoco, the expanded set contains the closure of all the interfaces.
            //
            // This work is the perfect opportunity to handle the "closed poco" feature without overhead:
            // by identifying the "biggest" interface in terms of base interfaces, we can check that it
            // actually closes the whole IPoco.
            //
            var expanded = new HashSet<Type>( interfaces );
            Type? closure = null;
            int maxICount = 0;
            bool mustBeClosed = false;
            foreach( var i in interfaces )
            {
                mustBeClosed |= typeof( IClosedPoco ).IsAssignableFrom( i );
                var bases = i.GetInterfaces();
                if( closure == null || maxICount < bases.Length )
                {
                    maxICount = bases.Length;
                    closure = i;
                }
                expanded.AddRange( bases );
            }
            Throw.DebugAssert( "Since there is at least one interface.", closure != null );

            // Is the biggest interface the closure?
            if( maxICount < expanded.Count - 1 )
            {
                closure = null;
            }
            // If the IClosedPoco has been found, we ensure that a closure interface has been found.
            if( mustBeClosed )
            {
                Throw.DebugAssert( maxICount < expanded.Count );
                if( closure == null )
                {
                    monitor.Error( $"Poco family '{interfaces.Select( b => b.ToCSharpName() ).Concatenate( "', '" )}' must be closed but none of these interfaces covers the other ones." );
                    return null;
                }
                monitor.Trace( $"{closure.FullName}: IClosedPoco for {interfaces.Select( b => b.ToCSharpName() ).Concatenate()}." );
            }

            // For each expanded interfaces (all of them: the Interfaces and the OtherInterfaces),
            // registers the properties and creates the PocoPropertyInfo.
            bool success = true;
            foreach( var i in expanded )
            {
                foreach( var p in i.GetProperties() )
                {
                    // Handle stupidity early.
                    if( !p.CanRead )
                    {
                        monitor.Error( $"Poco property '{i}.{p.Name}' cannot be read. This is forbidden." );
                        success = false;
                    }
                    else
                    {
                        Throw.DebugAssert( p.GetMethod != null );
                        // As soon as a property claims to be implemented, we remove it from the PocoProperties.
                        //
                        // C#8 introduced Default Implementation Methods (DIM). It MUST be an "AutoImplementationClaim":
                        // they don't appear as Poco properties. This perfectly fits the DIM design: they can be called only
                        // through the interface, not from the implementing class nor from other interfaces.
                        //
                        // One could be tempted here to support some automatic (intelligent?) support for this like for
                        // instance a [SharedImplementation] attributes that will make the DIM visible (and relayed to the DIM
                        // implementation) from the other Poco interfaces. This is not really difficult and de facto implement
                        // a multiple inheritance capability... However, I'm a bit reluctant to do this since this would transform
                        // IPoco from a DTO structure to an Object beast. Such IPoco become far less "exchangeable" with the external
                        // world since they would lost their behavior. The funny Paradox here is that this would not be a real issue
                        // with "real" Methods that do things: nobody will be surprised to have "lost" these methods in Type Script
                        // for instance, but for DIM properties (typically computed values) this will definitely be surprising.
                        // In practice, the code would often has to be transfered "on the other side", with the data...
                        //
                        // Choosing here to NOT play the multiple inheritance game is clearly the best choice (at least for me :)).
                        //
                        IExtPropertyInfo extP = memberInfoFactory.Create( p );
                        // The [AutoImplementationClaim] of CK.StObj.Model, matched by name.
                        if( extP.CustomAttributesData.Any( d => d.AttributeType.Name == "AutoImplementationClaimAttribute" ) )
                        {
                            bool isDIM = (p.GetMethod.Attributes & MethodAttributes.Abstract) == 0;
                            if( isDIM )
                            {
                                monitor.Info( $"Property '{i}.{p.Name}' is a valid Default Implemented Method (DIM) with a [AutoImplementationClaim] attribute." );
                                dimPropertyNames ??= new List<string>();
                                dimPropertyNames.Add( p.Name );

                            }
                            else
                            {
                                monitor.Info( $"Property '{i}.{p.Name}' has a [AutoImplementationClaim] attribute. The property implementation won't be automatically generated." );
                            }
                            externallyImplementedPropertyList ??= new List<PropertyInfo>();
                            externallyImplementedPropertyList.Add( p );
                            if( properties.TryGetValue( p.Name, out var implP ) )
                            {
                                propertyList.RemoveAt( implP.Index );
                                for( int idx = implP.Index; idx < propertyList.Count; ++idx )
                                {
                                    --propertyList[idx].Index;
                                }
                            }
                        }
                        else
                        {
                            success &= HandlePocoProperty( monitor,
                                                           properties,
                                                           propertyList,
                                                           ref dimPropertyNames,
                                                           i,
                                                           extP );
                        }
                    }
                }
            }
            if( !success ) return null;
            return new PocoFamily( interfaces,
                                   mustBeClosed,
                                   closure,
                                   expanded,
                                   propertyList,
                                   externallyImplementedPropertyList );
        }

        static bool HandlePocoProperty( IActivityMonitor monitor,
                                        Dictionary<string, PocoPropertyInfo> properties,
                                        List<PocoPropertyInfo> propertyList,
                                        ref List<string>? dimPropertyNames,
                                        Type tInterface,
                                        IExtPropertyInfo p )
        {
            Throw.DebugAssert( p.DeclaringType == tInterface && p.PropertyInfo.GetMethod != null );

            if( (p.PropertyInfo.GetMethod.Attributes & MethodAttributes.Abstract) == 0 )
            {
                monitor.Error( $"Property '{tInterface}.{p.Name}' is a Default Implemented Method (DIM), it must use the [AutoImplementationClaim] attribute." );
                dimPropertyNames ??= new List<string>();
                dimPropertyNames.Add( p.Name );
                if( properties.TryGetValue( p.Name, out var implP ) )
                {
                    monitor.Error( $"{implP}: all '{implP.Name}' properties must all be DIM and use the [AutoImplementationClaim] attribute." );
                    return false;
                }
            }

            if( dimPropertyNames != null && dimPropertyNames.Any( dim => dim == p.Name ) )
            {
                monitor.Error( $"Property {tInterface}.{p.Name} has a Default Implementation Method (DIM). To be supported, all '{p.Name}' properties must be DIM and use the [AutoImplementationClaim] attribute." );
                return false;
            }

            // Creates the PocoPropertyInfo if this is the first PocoPropertyImpl
            if( !properties.TryGetValue( p.Name, out var pocoProperty ) )
            {
                // New property.
                pocoProperty = new PocoPropertyInfo( propertyList.Count, p.Name );
                properties.Add( p.Name, pocoProperty );
                propertyList.Add( pocoProperty );
            }
            // We'll need all nullability info and don't allow heterogeneous ones for poco
            // properties. Checks it once for all.
            if( p.GetHomogeneousNullabilityInfo( monitor ) == null )
            {
                return false;
            }
            pocoProperty.DeclaredProperties.Add( p );
            return true;
        }
    }
}
