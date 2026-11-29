using CK.Core;
using System;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// Decorates the "TypeScript" client feature.
/// </summary>
[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class TypeScriptAttribute : EngineAttribute
{
    public TypeScriptAttribute()
        : base( "CK.Engine.ReaDI.Tests.TypeScriptAttributeImpl, CK.Engine.ReaDI.Tests" )
    {
    }
}
