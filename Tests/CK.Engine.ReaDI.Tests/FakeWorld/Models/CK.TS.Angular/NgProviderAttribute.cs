using CK.Core;
using System;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// A child attribute: it extends the <see cref="NgComponentAttribute"/> of the same type.
/// </summary>
[AttributeUsage( AttributeTargets.Class, AllowMultiple = true, Inherited = false )]
public sealed class NgProviderAttribute : ChildEngineAttribute<NgComponentAttribute>
{
    public NgProviderAttribute( string providerCode )
        : base( "CK.Engine.ReaDI.Tests.NgProviderAttributeImpl, CK.Engine.ReaDI.Tests" )
    {
        ProviderCode = providerCode;
    }

    public string ProviderCode { get; }
}
