using CK.Core;
using CK.TypeCache;
using System.Linq;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// One handler object per decorated package.
/// </summary>
[ReaDI]
public sealed class ProtoPackageAttributeImpl : EngineAttributeImpl<ICachedType, ProtoPackageAttribute>
{
    /// <summary>
    /// In a target: registers its package in the space (in any order).
    /// </summary>
    [ReaDI]
    public void RegisterPackage( IActivityMonitor monitor, GrpcGenContext target, ResSpaceConfiguration space )
    {
        space.RegisterPackage( monitor, DecoratedItem );
    }

    /// <summary>
    /// In a target, once sorted: writes its files. Its package is the one of the space of this target: a type
    /// that is also a package of TypeScript has another one in the space of a TypeScript target.
    /// </summary>
    [ReaDI]
    public void GenerateProto( IActivityMonitor monitor, GrpcGenContext target, ResPackage package, ProtoFiles files )
    {
        files.Write( $"{package.FullName}.proto" );
        monitor.Info( $"Proto of {DecoratedItem.Name} in {target}: imports {string.Join( ", ", package.Requires.Select( r => r.FullName ) )}." );
    }
}
