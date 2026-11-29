using CK.Core;
using System;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// Decorates the directory of the commands.
/// </summary>
[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class CrisAttribute : EngineAttribute
{
    public CrisAttribute()
        : base( "CK.Engine.ReaDI.Tests.CrisAttributeImpl, CK.Engine.ReaDI.Tests" )
    {
    }
}
