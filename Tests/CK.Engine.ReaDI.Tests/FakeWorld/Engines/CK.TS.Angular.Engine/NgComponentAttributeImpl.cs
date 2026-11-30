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

    /// <summary>
    /// It takes its package: it is called in the order of the space, among the packages of TypeScript.
    /// </summary>
    [ReaDI]
    public void GenerateCode( TypeScriptGenContext target, ResPackage package, TypeScriptRoot code, AngularCodeGen angular )
    {
        code.Write( $"{package.FullName}/component.ts" );
        angular.RegisterComponent( DecoratedItem.Name );
    }
}
