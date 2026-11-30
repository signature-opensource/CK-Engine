using CK.Core;
using System;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// Decorates the "Grpc" client feature.
/// </summary>
[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class GrpcAttribute : EngineAttribute
{
    public GrpcAttribute()
        : base( "CK.Engine.ReaDI.Tests.GrpcAttributeImpl, CK.Engine.ReaDI.Tests" )
    {
    }
}
