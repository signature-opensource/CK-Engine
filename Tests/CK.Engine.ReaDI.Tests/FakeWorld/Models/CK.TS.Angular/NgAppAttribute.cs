using CK.Core;
using System;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// Decorates the "NgApp" client feature.
/// </summary>
[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class NgAppAttribute : EngineAttribute
{
    public NgAppAttribute()
        : base( "CK.Engine.ReaDI.Tests.NgAppAttributeImpl, CK.Engine.ReaDI.Tests" )
    {
    }
}
