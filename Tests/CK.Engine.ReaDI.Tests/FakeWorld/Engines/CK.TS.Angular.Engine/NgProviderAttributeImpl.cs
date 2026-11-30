using CK.Core;
using CK.TypeCache;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// A child attribute of a component: a handler of its own on the same type.
/// </summary>
[ReaDI]
public sealed class NgProviderAttributeImpl : ChildEngineAttributeImpl<ICachedType, NgProviderAttribute, NgComponentAttributeImpl>
{
    /// <summary>
    /// Its package is the one of its component: it is called at the place of the component, after it.
    /// </summary>
    [ReaDI]
    public void AddProvider( TypeScriptGenContext target, ResPackage package, AngularCodeGen angular ) => angular.AddNgProvider( Attribute.ProviderCode );
}
