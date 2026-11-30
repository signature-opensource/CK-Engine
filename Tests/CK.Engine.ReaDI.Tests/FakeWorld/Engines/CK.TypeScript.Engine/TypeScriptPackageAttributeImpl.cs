using CK.Core;
using CK.TypeCache;
using System.Linq;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// One handler object per decorated package.
/// </summary>
[ReaDI]
public sealed class TypeScriptPackageAttributeImpl : EngineAttributeImpl<ICachedType, TypeScriptPackageAttribute>
{
    /// <summary>
    /// In an App: its Poco types.
    /// </summary>
    [ReaDI]
    public void RegisterPocoTypes( AppGenContext app, PocoTypeSystemBuilder b ) => b.Register( $"Types of {DecoratedItem.Name}" );

    /// <summary>
    /// In a target: registers its package in the space (in any order).
    /// </summary>
    [ReaDI]
    public void RegisterPackage( IActivityMonitor monitor, TypeScriptGenContext target, ResSpaceConfiguration space )
    {
        space.RegisterPackage( monitor, DecoratedItem );
    }

    /// <summary>
    /// In a target, once sorted: writes its code. It takes its package: it is called in the order of the space,
    /// before the packages that its package contains.
    /// </summary>
    [ReaDI]
    public void GenerateCode( IActivityMonitor monitor, TypeScriptGenContext target, ResPackage package, TypeScriptRoot code )
    {
        code.Write( $"{package.FullName}/index.ts" );
        monitor.Info( $"TypeScript of {DecoratedItem.Name} in {target}: imports {string.Join( ", ", package.Requires.Select( r => r.FullName ) )}." );
    }

    /// <summary>
    /// Called after the packages that its package contains: it exports what they wrote.
    /// </summary>
    [ReaDI]
    public void ExportContent( TypeScriptGenContext target, Ending<ResPackage> package, TypeScriptRoot code )
    {
        var content = package.Value.Children.Select( c => c.FullName );
        code.Write( $"{package.Value.FullName}/public-api.ts (exports: {string.Join( ", ", content )})" );
    }
}
