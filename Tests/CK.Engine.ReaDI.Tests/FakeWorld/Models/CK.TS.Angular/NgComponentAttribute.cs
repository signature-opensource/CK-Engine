using CK.Core;
using System;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// Decorates a component of Angular: it is a package of the resource space of its target.
/// </summary>
[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class NgComponentAttribute : EngineAttribute
{
    public NgComponentAttribute()
        : base( "CK.Engine.ReaDI.Tests.NgComponentAttributeImpl, CK.Engine.ReaDI.Tests" )
    {
    }
}
