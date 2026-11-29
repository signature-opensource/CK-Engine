using CK.Core;
using CK.TypeCache;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// A child attribute of a component: a handler of its own on the same type.
/// </summary>
[ReaDI]
public sealed class NgProviderAttributeImpl : ChildEngineAttributeImpl<ICachedType, NgProviderAttribute, NgComponentAttributeImpl>
{
    [ReaDI]
    public void AddProvider( TypeScriptGenContext target, ResSpaceData data, AngularCodeGen angular ) => angular.AddNgProvider( Attribute.ProviderCode );
}
