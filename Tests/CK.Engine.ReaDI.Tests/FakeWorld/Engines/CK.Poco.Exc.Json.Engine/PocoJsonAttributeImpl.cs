using CK.Core;
using CK.TypeCache;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The engine of the JSON serialization.
/// </summary>
[ReaDI]
public sealed class PocoJsonAttributeImpl : EngineAttributeImpl<ICachedType, PocoJsonAttribute>
{
    [ReaDI]
    public PocoJsonSerialization Generate( AppGenContext app, PocoSerialization s ) => new PocoJsonSerialization();
}
