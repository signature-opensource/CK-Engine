using CK.Core;
using System;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// Decorates a package of ".proto" files: a package of the resource space of a gRPC target.
/// </summary>
[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class ProtoPackageAttribute : EngineAttribute
{
    public ProtoPackageAttribute()
        : base( "CK.Engine.ReaDI.Tests.ProtoPackageAttributeImpl, CK.Engine.ReaDI.Tests" )
    {
    }
}
