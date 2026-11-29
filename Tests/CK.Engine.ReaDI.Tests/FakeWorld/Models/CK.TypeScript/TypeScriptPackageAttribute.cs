using CK.Core;
using System;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// Decorates a TypeScript package: a package of the resource space of a target.
/// </summary>
[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class TypeScriptPackageAttribute : EngineAttribute
{
    public TypeScriptPackageAttribute()
        : base( "CK.Engine.ReaDI.Tests.TypeScriptPackageAttributeImpl, CK.Engine.ReaDI.Tests" )
    {
    }
}
