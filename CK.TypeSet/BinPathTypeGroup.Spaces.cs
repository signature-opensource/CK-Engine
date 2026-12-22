using CK.Core;
using CK.TypeCache;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CK.TypeSet;

public sealed partial class BinPathTypeGroup
{
    /// <summary>
    /// Checks the space rule on the types of a group: a type of a space (its attributes implement a space kind, see
    /// <see cref="ISpaceKindAttribute"/>) that strongly includes a type of another space must be in that space too. The
    /// strong inclusions are the <see cref="ICachedType.AlsoRegisterTypes"/> and the required [Requires], [Children] and
    /// [Package] of the type. A type in no space includes what it wants; a target that is not a type of the group (a name
    /// that no type of the group has) is not checked.
    /// </summary>
    /// <param name="monitor">The monitor that receives the errors.</param>
    /// <param name="types">The types of the group.</param>
    /// <returns>True when the rule holds, false otherwise (errors are logged).</returns>
    internal static bool CheckSpaces( IActivityMonitor monitor, IReadOnlySet<ICachedType> types )
    {
        var kinds = new Dictionary<ICachedType, IReadOnlySet<Type>>();
        Dictionary<string, ICachedType>? byName = null;
        bool success = true;
        foreach( var source in types.OrderBy( t => t.CSharpName, StringComparer.Ordinal ) )
        {
            var sourceKinds = GetKinds( source );
            if( sourceKinds.Count == 0 ) continue;
            foreach( var also in source.AlsoRegisterTypes ) Check( source, sourceKinds, "[AlsoRegisterType]", also );
            var relations = new StrongRelations();
            // A wrong relation is an error of the ResSpace: it is reported there.
            if( !ResPackageRelationReader.Read( monitor, source, ref relations ) || relations.Targets == null ) continue;
            foreach( var (relation, target) in relations.Targets )
            {
                var t = target.AsCachedType;
                if( t == null && target.FullName is string name )
                {
                    byName ??= types.Where( t => t.Type.FullName != null )
                                    .GroupBy( t => t.Type.FullName! )
                                    .ToDictionary( g => g.Key, g => g.First() );
                    byName.TryGetValue( name, out t );
                }
                if( t != null && types.Contains( t ) ) Check( source, sourceKinds, relation, t );
            }
        }
        return success;

        IReadOnlySet<Type> GetKinds( ICachedType t )
        {
            if( !kinds.TryGetValue( t, out var k ) ) kinds.Add( t, k = t.GetSpaceKinds() );
            return k;
        }

        void Check( ICachedType source, IReadOnlySet<Type> sourceKinds, string relation, ICachedType target )
        {
            var missing = GetKinds( target ).Where( k => !sourceKinds.Contains( k ) ).Select( k => k.Name ).Order( StringComparer.Ordinal ).ToList();
            if( missing.Count > 0 )
            {
                monitor.Error( $"'{source.CSharpName}' includes '{target.CSharpName}' (its {relation}) that is in the space of {string.Join( ", ", missing )}: " +
                               $"'{source.CSharpName}' must be in it too (one of its attributes must implement {missing[0]}), or must not include it." );
                success = false;
            }
        }
    }

    // The required [Requires], [Children] and [Package] of a type (its [RequiredBy] and [Groups] are the reverse ones).
    struct StrongRelations : IResPackageRelationVisitor
    {
        public List<(string Relation, ResPackageDescriptor.Ref Target)>? Targets;

        public void OnPackage( IActivityMonitor monitor, ResPackageDescriptor.Ref package )
        {
            if( !package.IsOptional ) (Targets ??= []).Add( ("[Package]", package) );
        }

        public void OnRelation( IActivityMonitor monitor, ResRelationKind kind, ResPackageDescriptor.Ref target )
        {
            if( !target.IsOptional && kind is ResRelationKind.Requires or ResRelationKind.Children )
            {
                (Targets ??= []).Add( (kind == ResRelationKind.Requires ? "[Requires]" : "[Children]", target) );
            }
        }
    }
}
