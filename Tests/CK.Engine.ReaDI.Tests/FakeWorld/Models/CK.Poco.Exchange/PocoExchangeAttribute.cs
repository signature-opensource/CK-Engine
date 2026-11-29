using CK.Core;
using System;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// Decorates the type that brings the serialization layer.
/// </summary>
[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class PocoExchangeAttribute : EngineAttribute
{
    public PocoExchangeAttribute()
        : base( "CK.Engine.ReaDI.Tests.PocoExchangeAttributeImpl, CK.Engine.ReaDI.Tests" )
    {
    }
}
