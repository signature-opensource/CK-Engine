using CK.Core;
using CK.TypeCache;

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
    /// In a target, once sorted: writes its code. Called in the order of the space.
    /// </summary>
    [ReaDI]
    public void GenerateCode( TypeScriptGenContext target, ResSpaceData data, TypeScriptRoot code )
    {
        var package = data.CoreData.PackageIndex[DecoratedItem];
        code.Write( $"{package.FullName}/index.ts" );
    }
}
