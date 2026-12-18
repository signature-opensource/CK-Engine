using CK.Core;
using CK.TypeCache;
using System.Collections.Generic;
using System.Linq;
using System;

namespace CK.Setup;


public sealed partial class PocoTypeSystemBuilder
{
    /// <summary>
    /// Initializes this type system: discovers the Poco families from the IPoco interfaces and
    /// registers all of them (the primary, secondary and abstract IPoco).
    /// <para>
    /// This must be called once, before any other registration.
    /// </para>
    /// </summary>
    /// <param name="monitor">Required monitor.</param>
    /// <param name="pocoInterfaces">
    /// The IPoco interfaces of the application, from the type cache: interfaces that extend <see cref="IPoco"/> (or
    /// <see cref="IPoco"/> itself), that are not generic type definitions and that are not excluded (decorated by a
    /// <c>[ExcludedCKType]</c> or a <c>[StObjGen]</c> attribute). Their base interfaces are classified the same way:
    /// the <see cref="ICachedType.IsTypeDefiner"/> ones are the definers (abstract IPoco), registered even if no Poco
    /// family implements them.
    /// </param>
    /// <returns>True on success, false otherwise.</returns>
    public bool Initialize( IActivityMonitor monitor, IEnumerable<ICachedType> pocoInterfaces )
    {
        Throw.CheckNotNullArgument( monitor );
        Throw.CheckNotNullArgument( pocoInterfaces );
        Throw.CheckState( "Initialize must be called once.", !_typeCache.ContainsKey( typeof( IPoco ) ) );
        bool success = true;
        List<PocoFamily> families;
        Dictionary<Type, List<PocoFamily>> abstractInterfaces;
        using( monitor.OpenInfo( "Discovering the Poco families." ) )
        {
            var discovery = new FamilyDiscovery( _memberInfoFactory );
            foreach( var t in pocoInterfaces )
            {
                discovery.RegisterInterface( monitor, t );
            }
            if( !discovery.Build( monitor, out families, out abstractInterfaces ) )
            {
                // On error, the type system is initialized without any IPoco.
                families.Clear();
                abstractInterfaces.Clear();
                success = false;
                monitor.CloseGroup( "Failed" );
            }
            else
            {
                monitor.CloseGroup( $"{families.Count} families." );
            }
        }
        var allPrimaries = new PocoType.PrimaryPocoType[families.Count];
        // First, registers the primary and all concrete interfaces for a family.
        int iPrimary = 0;
        foreach( var family in families )
        {
            // PrimaryPoco hold the fields and are the only registered type
            // for a Poco family.
            // We use the cache to handle once for all the mapping from the family
            // interface types to the PrimaryPoco.
            //
            // Note: before 2022-11-06, a IConcretePoco was modeling these secondary
            //       interfaces. Removing them is because we should consider the interfaces
            //       that define a Poco family as an "implementation details": the final IPoco
            //       is what matters. If, for any reason, these interfaces are needed, they are
            //       captured at the PocoDirectory level and may be used to restore a detailed
            //       "IPoco definition" knowledge.
            //
            // Note: The 2023-12-13, the "IConcretePoco" is back and named ISecondaryPocoType...
            //       Because we want ISuperUserInfo (that is a IUserInfo) to appear in the system type.
            //       Eradicating secondary interfaces worked fine, except that such "specialization" cannot
            //       appear in the exposed types. We eventually considered that this was not a good idea and
            //       had to handle this. The ISecondaryPocoType has its primary as its oblivious type, and
            //       relay IsSameType/IsReadableType/IsWritableType and DefaultValueInfo to its primary.
            //
            // Note: The 2024-03-15, the ISecondaryPocoType.ObliviousType is no more the Primary :'(.
            //       The ISecondaryPocoType.ObliviousType is itself... The ultimate reason for this breacking change
            //       is the non covariance of the IReadOnlyDictionary on its value. More generally this enables
            //       collection of ISecondaryPocoType to also exist as oblivious dictionaries.
            //       The ISecondaryPocoType was erased and is now a first class citizen... 
            // 
            var primary = PocoType.CreatePrimaryPoco( this,
                                                      family.Interfaces[0],
                                                      family.ExternalName,
                                                      family.ClosureInterface,
                                                      family.IsClosedPoco,
                                                      family.ExternallyImplementedProperties );
            HandleNotSerializableAndNotExchangeableAttributes( monitor, primary );
            Throw.DebugAssert( family.Interfaces[0] == primary.Type );
            _typeCache.Add( primary.Type, primary.ObliviousType );
            _typeCache.Add( primary.CSharpName, primary );
            if( family.Interfaces.Count > 1 )
            {
                var secondaries = new ISecondaryPocoType[family.Interfaces.Count - 1];
                int iSecondary = 0;
                foreach( var i in family.Interfaces.Skip( 1 ) )
                {
                    var sec = PocoType.CreateSecondaryPocoType( this, i, primary );
                    HandleNotSerializableAndNotExchangeableAttributes( monitor, sec );
                    _typeCache.Add( i, sec.ObliviousType );
                    _typeCache.Add( sec.CSharpName, sec );
                    secondaries[iSecondary++] = sec;
                }
                primary.SetSecondaryTypes( secondaries );
            }
            allPrimaries[iPrimary++] = primary;
        }
        // Second, registers the "abstract" interfaces.
        // An abstract interface can extend other extract interfaces, we
        // must track this.
        // This is a DAG, we don't need a 2 step process and can use directly
        // the cache a simple recusive EnsureAbstract does the job.
        var allAbstracts = new List<IAbstractPocoType>();
        foreach( var tInterface in abstractInterfaces.Keys )
        {
            EnsureAbstract( monitor, abstractInterfaces, tInterface, allAbstracts );
        }
        Throw.DebugAssert( allAbstracts.All( a => !a.IsNullable ) );
        Throw.DebugAssert( allPrimaries.All( p => !p.IsNullable ) );
        // Third, registers the IPoco full sets.
        // Note that the IPoco is ImplementationLess if there is no registered PrimaryPoco.
        var all = PocoType.CreateAbstractPocoBase( monitor, this, allAbstracts, allPrimaries );
        _typeCache.Add( typeof( IPoco ), all.ObliviousType );
        // Fourth, initializes the PrimaryPocoType.AbstractTypes.
        for( int i = 0; i < allPrimaries.Length; ++i )
        {
            var p = allPrimaries[i];
            var otherInterfaces = families[i].OtherInterfaces;
            int nbAbstracts = otherInterfaces.Count;
            if( nbAbstracts > 0 )
            {
                var abstracts = new IAbstractPocoType[nbAbstracts];
                int idx = 0;
                foreach( var a in otherInterfaces )
                {
                    abstracts[idx++] = (IAbstractPocoType)_typeCache[a].NonNullable;
                }
                p.SetAllAbstractTypes( abstracts );
            }
            else
            {
                p.SetAllAbstractTypes( Array.Empty<IAbstractPocoType>() );
            }
        }
        // Now that all IPoco are known, we can resolve the generic type definition parameters:
        // these parameters are used for covariance detection, they must be resolved
        // before analyzing fields.
        foreach( var (t, d) in _typeDefinitions )
        {
            success &= d.InitializeGenericInstanceArguments( this, monitor );
        }
        // The generic arguments that the families and the abstract Pocos declare ([PocoGenericBase] of their interfaces).
        if( success ) success = InitializeDeclaredGenericArguments( monitor, allPrimaries, allAbstracts );
        // Now that all IPoco are known, we can initialize the Primary Poco fields.
        var builder = new PocoPropertyBuilder( this );
        for( int i = 0; i < allPrimaries.Length; ++i )
        {
            var p = allPrimaries[i];
            var propertyList = families[i].PropertyList;
            PrimaryPocoField[] fields = new PrimaryPocoField[propertyList.Count];
            foreach( var prop in propertyList )
            {
                Throw.DebugAssert( "Indexes are compact.", propertyList[prop.Index] == prop );
                var f = builder.Build( monitor, p, prop );
                // Continue to analyze the fields.
                success &= f != null;
                fields[prop.Index] = f!;
            }
            if( success )
            {
                p.SetFields( fields );
            }
            else
            {
                // We are on an error path. This Poco is invalid, the whole type system will also be invalid.
                // We can be inefficient here!
                fields = fields.Where( f => f != null ).ToArray();
                p.SetFields( fields );
            }
        }
        // We are almost done. Now that the Primary Poco fields are resolved, we can resolve the
        // Abstract Poco fields: they are bound to their "main" type (resolved now as a PocoType)
        // and can obtain the set of implementation fields from the IPrimaryPoco.
        // Note: on error, we skip this step.
        if( success )
        {
            foreach( var any in allAbstracts )
            {
                if( any is not PocoType.AbstractPocoType a ) continue;
                success &= a.CreateFields( monitor, this );
            }
        }
        // Oblivious check: all reference type registered by types are nullable.
        // Only Value Types are oblivious and registered for nullable and non nullable.

        //foreach( var kv in _typeCache.Where( kv => kv.Key is Type ) )
        //{
        //    monitor.Info( kv.Value.ToString() );
        //    var x = kv.Value;
        //    monitor.Info( $"IsOblivious: {x.IsOblivious}, " +
        //        $"V={x.Type.IsValueType && (x.IsNullable == (Nullable.GetUnderlyingType( x.Type ) != null))} " +
        //        $"R={(!x.Type.IsValueType && x.IsNullable)}" );
        //}

        Throw.DebugAssert( _typeCache.Where( kv => kv.Key is Type )
                                     .Select( kv => (Type: (Type)kv.Key, PocoType: kv.Value) )
                                     .All( x => x.PocoType.IsOblivious
                                                &&
                                                (
                                                    (x.Type.IsValueType && (x.PocoType.IsNullable == (Nullable.GetUnderlyingType( x.Type ) != null)))
                                                    ||
                                                    (!x.Type.IsValueType && x.PocoType.IsNullable)
                                                )
                                         ) );
        // Even if an error occurred, we can detect any instantiation cycle error and missing defaults
        // (fields on error have been filtered out).
        // We handle only cycle of IPoco since collection items are not instantiated
        // and records are struct: a cycle in struct is not possible.
        // If we support mutable classes as "class records", then this will have
        // to be revisited.
        // Since we visit the IPoco fields and its record types, we also handle missing default values
        // (any field that has a true DefaultValueInfo.IsDisallowed).
        bool cycleError = false;
        var detector = new PocoCycleAndDefaultVisitor( _nonNullableTypes.Count );
        foreach( var p in allPrimaries )
        {
            detector.VisitRoot( p );
            // As soon as one cycle is detected, we stop reporting it:
            // this avoids any dependency on the cycle to be (redundantly) detected
            // but we continue the process to detect any missing default value.
            success &= detector.CheckValid( monitor, ref cycleError );
            // If any error is detected, it is useless to compute any
            // constructor code.
            if( success ) p.ComputeCtorCode( StringBuilderPool );
        }
        return success;
    }

    IPocoType EnsureAbstract( IActivityMonitor monitor,
                              Dictionary<Type, List<PocoFamily>> abstractInterfaces,
                              Type tAbstract,
                              List<IAbstractPocoType> allAbstracts )
    {
        if( !_typeCache.TryGetValue( tAbstract, out var result ) )
        {
            var families = abstractInterfaces[tAbstract];
            var abstractSubTypes = abstractInterfaces.Keys.Where( a => a != tAbstract && tAbstract.IsAssignableFrom( a ) ).ToList();
            var subTypes = new IPocoType[abstractSubTypes.Count + families.Count];
            int i = 0;
            foreach( var other in abstractSubTypes )
            {
                subTypes[i++] = EnsureAbstract( monitor, abstractInterfaces, other, allAbstracts ).NonNullable;
            }
            foreach( var f in families )
            {
                subTypes[i++] = _typeCache[f.Interfaces[0]].NonNullable;
            }
            PocoType.PocoGenericTypeDefinition? typeDefinition = tAbstract.IsGenericType
                                                                    ? EnsureTypeDefinition( tAbstract.GetGenericTypeDefinition() )
                                                                    : null;
            var a = PocoType.CreateAbstractPoco( monitor, this, tAbstract, abstractSubTypes.Count, subTypes, typeDefinition );
            Throw.DebugAssert( !a.IsNullable );
            result = a;
            _typeCache.Add( tAbstract, a.ObliviousType );
            allAbstracts.Add( a );
            HandleNotSerializableAndNotExchangeableAttributes( monitor, a );
        }
        return result;
    }

    PocoType.PocoGenericTypeDefinition EnsureTypeDefinition( Type tGen )
    {
        Throw.DebugAssert( tGen.IsInterface && tGen.IsGenericTypeDefinition );
        if( !_typeDefinitions.TryGetValue( (Type)tGen, out var typeDefinition ) )
        {
            Throw.DebugAssert( (bool)(tGen.ContainsGenericParameters && tGen.GetGenericArguments().Length > 0) );
            typeDefinition = PocoType.CreateGenericTypeDefinition( (Type)tGen );
            _typeDefinitions.Add( (Type)tGen, typeDefinition );
        }
        return typeDefinition;
    }
}
