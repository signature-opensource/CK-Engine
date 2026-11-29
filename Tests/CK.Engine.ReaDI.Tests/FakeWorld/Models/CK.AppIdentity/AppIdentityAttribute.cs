using CK.Core;
using System;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// Decorates the type that brings the parties.
/// </summary>
[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class AppIdentityAttribute : EngineAttribute
{
    public AppIdentityAttribute()
        : base( "CK.Engine.ReaDI.Tests.AppIdentityAttributeImpl, CK.Engine.ReaDI.Tests" )
    {
    }
}
