using CK.Core;
using CK.TypeCache;
using CK.Setup;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Security.Cryptography;

namespace CK.TypeSet;

public sealed partial class BinPathTypeGroup
{
    // The named sets of a group (see TypeSetConfiguration), computed parents first:
    // - the packages (the concrete IResourceGroup) are the closure of the roots among the packages of the parent minus
    //   the excluded ones; the roots are the packages of the Types of the set, the packages of its "*, Assembly" that
    //   are in the spaces of its configurable roots, its configurable roots (its declared keys: a client's features and
    //   their enabled options), plus the ones of its descendants (the roots propagate upward); a set without own roots
    //   from its Types (that nothing restricts) has all the packages of its parent, the optional ones too (the
    //   playground): the configurable roots don't restrict it;
    // - its other types are the ones of its parent minus the excluded ones; a set with configurable roots (a client: its
    //   RootSectionKind) has only its written types that are not packages (and the ones of its descendants): the
    //   services and the real objects of its parent are not its own;
    // - the [AlsoRegisterType] closure of the members applies last (an excluded required target is an error).
    // Returns null on error.
    static IReadOnlyDictionary<string, IReadOnlySet<ICachedType>>? ComputeTypeSets( IActivityMonitor monitor,
                                                                                   GlobalTypeCache typeCache,
                                                                                   BinPathConfiguration c,
                                                                                   IReadOnlySet<ICachedType> groupTypes,
                                                                                   IReadOnlyList<ICachedType> configurableTypes,
                                                                                   IncrementalHash hasher )
    {
        if( c.TypeSets.Count == 0 ) return ImmutableDictionary<string, IReadOnlySet<ICachedType>>.Empty;
        // The signature is based on the configuration (the group's types are already in it).
        foreach( var s in c.TypeSets.OrderBy( s => s.Name, StringComparer.OrdinalIgnoreCase ) )
        {
            hasher.Append( "TypeSet:" ).Append( s.Name ).Append( "/" ).Append( s.Parent ?? "" );
            foreach( var t in s.ExcludedTypes.Select( t => t.ToCSharpName() ).Order( StringComparer.Ordinal ) ) hasher.Append( "-" ).Append( t );
            foreach( var t in s.Types.Select( t => t.ToCSharpName() ).Order( StringComparer.Ordinal ) ) hasher.Append( "+" ).Append( t );
            foreach( var a in s.Assemblies.Order( StringComparer.OrdinalIgnoreCase ) ) hasher.Append( "*" ).Append( a );
            if( s.RootSectionKind != null ) hasher.Append( "@" ).Append( s.RootSectionKind );
            foreach( var (k, v) in s.DeclaredKeys.OrderBy( kv => kv.Key, StringComparer.OrdinalIgnoreCase ) ) hasher.Append( v ? "=" : "!" ).Append( k );
        }
        bool success = true;
        // The own roots (the packages of the Types: they restrict the set, an excluded one is an error), the soft roots
        // (the configurable roots and the packages of the "*, Assembly" of the Types, that restrict it too: an excluded one
        // is not a root, the engine of the level reports an excluded declared one), the written types that are not packages
        // and the excluded types of each set (an excluded type excludes everything that is it: see TypeExclusion).
        var ownRoots = new Dictionary<TypeSetConfiguration, HashSet<ICachedType>>();
        var restricted = new HashSet<TypeSetConfiguration>();
        var softRoots = new Dictionary<TypeSetConfiguration, HashSet<ICachedType>>();
        // The owner of each option that is a configurable root: an option is a root only when its owner is a candidate.
        var optionOwners = new Dictionary<ICachedType, ICachedType>();
        var ownWritten = new Dictionary<TypeSetConfiguration, HashSet<ICachedType>>();
        var excluded = new Dictionary<TypeSetConfiguration, List<Type>>();
        foreach( var s in c.TypeSets )
        {
            var written = s.Types.Select( typeCache.Get ).ToList();
            var roots = new HashSet<ICachedType>( written.Where( IsPackage ) );
            var configurables = GetConfigurableRoots( monitor, s, configurableTypes, optionOwners, out var spaces );
            foreach( var a in s.Assemblies.Order( StringComparer.OrdinalIgnoreCase ) )
            {
                // The types of the assembly that are in the spaces of the configurable roots (all their space kinds).
                var inSpaces = groupTypes.Where( t => t.Assembly.Name.Equals( a, StringComparison.OrdinalIgnoreCase )
                                                      && t.GetSpaceKinds() is { Count: > 0 } kinds
                                                      && kinds.All( spaces.Contains ) )
                                         .ToList();
                if( inSpaces.Count == 0 )
                {
                    monitor.Warn( $"\"*, {a}\" of {s} brings no type: the assembly has no type in the spaces of its declared features ({(spaces.Count == 0 ? "none" : spaces.Select( k => k.Name ).Order( StringComparer.Ordinal ).Concatenate())})." );
                }
                configurables.UnionWith( inSpaces.Where( IsPackage ) );
                written.AddRange( inSpaces.Where( t => !IsPackage( t ) ) );
            }
            if( s.Types.Any( t => IsPackage( typeCache.Get( t ) ) ) || s.Assemblies.Count > 0 ) restricted.Add( s );
            ownRoots.Add( s, roots );
            softRoots.Add( s, configurables );
            ownWritten.Add( s, new HashSet<ICachedType>( written.Where( t => !IsPackage( t ) ) ) );
            excluded.Add( s, [.. s.ExcludedTypes] );
        }
        // The roots and the written types propagate upward.
        var allRoots = ownRoots.ToDictionary( kv => kv.Key, kv => new HashSet<ICachedType>( kv.Value ) );
        var allSoftRoots = softRoots.ToDictionary( kv => kv.Key, kv => new HashSet<ICachedType>( kv.Value ) );
        var allWritten = ownWritten.ToDictionary( kv => kv.Key, kv => new HashSet<ICachedType>( kv.Value ) );
        foreach( var s in c.TypeSets )
        {
            for( var p = FindParent( c, s ); p != null; p = FindParent( c, p ) )
            {
                allRoots[p].UnionWith( ownRoots[s] );
                allSoftRoots[p].UnionWith( softRoots[s] );
                allWritten[p].UnionWith( ownWritten[s] );
            }
        }
        var result = new Dictionary<string, IReadOnlySet<ICachedType>>( StringComparer.OrdinalIgnoreCase );
        foreach( var s in c.TypeSets.OrderBy( s => s.Name, StringComparer.OrdinalIgnoreCase ) )
        {
            if( Compute( s ) == null ) success = false;
        }
        return success ? result : null;

        IReadOnlySet<ICachedType>? Compute( TypeSetConfiguration s )
        {
            if( result.TryGetValue( s.Name, out var done ) ) return done;
            var parent = FindParent( c, s );
            IReadOnlySet<ICachedType>? parentMembers = parent == null ? groupTypes : Compute( parent );
            if( parentMembers == null ) return null;
            var ex = excluded[s];
            var candidates = parentMembers.Where( t => IsPackage( t ) && ex.FindExcluder( t.Type ) == null ).ToHashSet();
            var roots = allRoots[s];
            bool rootsOk = true;
            foreach( var r in roots.Where( r => !candidates.Contains( r ) ).OrderBy( r => r.CSharpName ) )
            {
                monitor.Error( $"The package '{r.CSharpName}' is a root of {s} (or of a set below it) but it is excluded from it or it is not in its parent." );
                rootsOk = false;
            }
            if( !rootsOk ) return null;
            roots = new HashSet<ICachedType>( roots.Concat( allSoftRoots[s].Where( r => candidates.Contains( r )
                                                                                      && (!optionOwners.TryGetValue( r, out var owner ) || candidates.Contains( owner )) ) ) );
            // A set that nothing restricts (no own roots from its Types) keeps the whole playground: all its candidates
            // are roots, the optional ones too. The optionality acts in a restricted set only.
            if( !restricted.Contains( s ) )
            {
                roots = candidates;
            }
            HashSet<ICachedType>? closure;
            using( monitor.OpenTrace( $"Computing the packages of {s} from {roots.Count} roots among {candidates.Count} candidates." ) )
            {
                // A set holds membership only: no single abstraction is unique here. The scopes in which an abstraction
                // is unique (a client, a party) are known by the engine of the model, that checks them.
                closure = ResPackageClosure.Compute( monitor,
                                                     typeCache,
                                                     candidates,
                                                     roots.Contains,
                                                     t => typeof( IResourceGroup ).IsAssignableFrom( t.Type ),
                                                     isUnique: _ => false );
            }
            if( closure == null )
            {
                monitor.Error( $"Unable to compute the packages of {s}." );
                return null;
            }
            // Its other types: the ones of its parent; for a set with configurable roots (a client), its written ones (and
            // the ones of its descendants) only.
            var others = s.RootSectionKind != null ? allWritten[s].Where( parentMembers.Contains ) : parentMembers.Where( t => !IsPackage( t ) );
            var members = new HashSet<ICachedType>( others.Where( t => ex.FindExcluder( t.Type ) == null ) );
            members.UnionWith( closure );
            // The [AlsoRegisterType] cannot bring back a type excluded by this set, its ancestors or the BinPath.
            var alsoTypes = members.GetRegisterAlsoTypesClosure();
            if( alsoTypes != null )
            {
                bool alsoOk = true;
                foreach( var (also, source) in alsoTypes )
                {
                    if( members.Contains( also ) ) continue;
                    Type? excluder = null;
                    TypeSetConfiguration? by = null;
                    for( var e = s; e != null && excluder == null; e = FindParent( c, e ) )
                    {
                        excluder = excluded[e].FindExcluder( also.Type );
                        by = e;
                    }
                    if( excluder == null && c.ExcludedTypes.FindExcluder( also.Type ) is Type b )
                    {
                        excluder = b;
                        by = null;
                    }
                    if( excluder != null )
                    {
                        monitor.Error( $"Type '{also}' is excluded from {s} (by '{excluder:N}' of {(object?)by ?? $"BinPath '{c.Name}'"}) but '{source}' requires it (its [AlsoRegisterType<{also.Name}>], or an attribute that brings it on the type or on one of its members)." );
                        alsoOk = false;
                    }
                    else
                    {
                        members.Add( also );
                    }
                }
                if( !alsoOk ) return null;
            }
            // Then the [OptionalAlsoRegisterType]: a type excluded by this set, its ancestors or the BinPath is simply not added.
            AddOptionalAlsoTypes( monitor,
                                  members.ToList(),
                                  members.Contains,
                                  t => members.Add( t ),
                                  t =>
                                  {
                                      for( var e = s; e != null; e = FindParent( c, e ) )
                                      {
                                          if( excluded[e].FindExcluder( t.Type ) is Type x ) return $"excluded from {e} by '{x:N}'";
                                      }
                                      return c.ExcludedTypes.FindExcluder( t.Type ) is Type b ? $"excluded from BinPath '{c.Name}' by '{b:N}'" : null;
                                  },
                                  s.ToString() );
            monitor.Info( $"{s}: {members.Count} of the {parentMembers.Count} types of its parent, {closure.Count} of its {candidates.Count} candidate packages." );
            result.Add( s.Name, members );
            return members;
        }
    }

    static TypeSetConfiguration? FindParent( BinPathConfiguration c, TypeSetConfiguration s ) => s.Parent != null ? c.FindTypeSet( s.Parent ) : null;

    // The configurable roots of a set (its declared keys, see TypeSetConfiguration.DeclaredKeys): the configurable
    // packages of its RootSectionKind declared true (by their section key) and their options declared true, or opt-out and
    // not declared false (as the run time selects them). The spaces are the ones of the declared packages
    // (IConfigurableTypeAttribute.Space) with the space kinds that they extend.
    static HashSet<ICachedType> GetConfigurableRoots( IActivityMonitor monitor,
                                                      TypeSetConfiguration s,
                                                      IReadOnlyList<ICachedType> configurableTypes,
                                                      Dictionary<ICachedType, ICachedType> optionOwners,
                                                      out HashSet<Type> spaces )
    {
        var roots = new HashSet<ICachedType>();
        spaces = new HashSet<Type>();
        if( s.RootSectionKind == null ) return roots;
        var all = configurableTypes.Select( t => (Type: t, Attribute: Configurable( monitor, t )) ).Where( x => x.Attribute is IConfigurablePackageAttribute ).ToList();
        foreach( var (t, a) in all )
        {
            if( a is IConfigurableOptionAttribute
                || a.ParentSectionKind != s.RootSectionKind
                || !s.DeclaredKeys.TryGetValue( a.SectionKey, out var declared )
                || !declared )
            {
                continue;
            }
            roots.Add( t );
            if( a.Space is Type space && CachedTypeExtensions.IsSpaceKind( space ) )
            {
                spaces.Add( space );
                spaces.UnionWith( space.GetInterfaces().Where( CachedTypeExtensions.IsSpaceKind ) );
            }
            foreach( var (o, oa) in all )
            {
                if( oa is not IConfigurableOptionAttribute option || !IsOptionOf( o.Type, t.Type ) ) continue;
                if( s.DeclaredKeys.TryGetValue( $"{a.SectionKey}:{oa.Name}", out var on ) ? on : option.OptOut )
                {
                    roots.Add( o );
                    optionOwners[o] = t;
                }
            }
        }
        return roots;

        // The configurable types of the group are valid (TryGetConfigurableType succeeded for them, it is memorized).
        static IConfigurableTypeAttribute Configurable( IActivityMonitor monitor, ICachedType t )
        {
            t.TryGetConfigurableType( monitor, out var a );
            return a!;
        }

        // An option of an owner: it implements IConfigurableOption<TOwner> for a base of the owner.
        static bool IsOptionOf( Type option, Type owner ) => option.GetInterfaces()
                                                                   .Any( i => i.IsGenericType
                                                                              && i.GetGenericTypeDefinition() == typeof( IConfigurableOption<> )
                                                                              && i.GetGenericArguments()[0].IsAssignableFrom( owner ) );
    }

    /// <summary>
    /// Gets whether a type is a package: a concrete <see cref="IResourceGroup"/> (the members of a set that its
    /// closure selects).
    /// </summary>
    static bool IsPackage( ICachedType t ) => t.Type.IsClass && !t.Type.IsAbstract && typeof( IResourceGroup ).IsAssignableFrom( t.Type );
}
