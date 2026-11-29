using CK.Core;
using CK.TypeCache;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// A component of Angular is a package of the space, with its own attribute.
/// </summary>
[ReaDI]
public sealed class NgComponentAttributeImpl : EngineAttributeImpl<ICachedType, NgComponentAttribute>
{
    [ReaDI]
    public void RegisterPackage( IActivityMonitor monitor, TypeScriptGenContext target, ResSpaceConfiguration space )
    {
        space.RegisterPackage( monitor, DecoratedItem );
    }

    [ReaDI]
    public void GenerateCode( TypeScriptGenContext target, ResSpaceData data, TypeScriptRoot code, AngularCodeGen angular )
    {
        var package = data.CoreData.PackageIndex[DecoratedItem];
        code.Write( $"{package.FullName}/component.ts" );
        angular.RegisterComponent( DecoratedItem.Name );
    }
}
