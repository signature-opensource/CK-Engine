using CK.Core;
using System.Collections.Generic;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The serialization layer: itself a builder, the TypeScript targets register their filters in it.
/// </summary>
public sealed class PocoSerialization
{
    readonly List<string> _filters = new() { "AllSerializable", "AllExchangeable" };
    bool _closed;

    public IReadOnlyList<string> Filters => _filters;

    public void RegisterFilter( string name )
    {
        Throw.CheckState( "The filters are generated.", !_closed );
        _filters.Add( name );
    }

    public void Close() => _closed = true;
}
