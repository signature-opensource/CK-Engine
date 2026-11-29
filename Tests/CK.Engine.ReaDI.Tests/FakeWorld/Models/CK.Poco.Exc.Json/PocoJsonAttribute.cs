using CK.Core;
using System;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// Decorates the type that brings the JSON serialization.
/// </summary>
[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class PocoJsonAttribute : EngineAttribute
{
    public PocoJsonAttribute()
        : base( "CK.Engine.ReaDI.Tests.PocoJsonAttributeImpl, CK.Engine.ReaDI.Tests" )
    {
    }
}
