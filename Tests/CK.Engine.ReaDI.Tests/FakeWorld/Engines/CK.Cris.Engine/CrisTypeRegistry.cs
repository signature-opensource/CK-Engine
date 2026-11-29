using CK.Core;
using System.Collections.Generic;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// A builder: the handlers register in it until the directory is generated.
/// </summary>
public sealed class CrisTypeRegistry
{
    readonly List<string> _handlers = new();
    bool _closed;

    public IReadOnlyList<string> Handlers => _handlers;

    public void RegisterCommandHandler( string handler )
    {
        Throw.CheckState( "The directory is generated.", !_closed );
        _handlers.Add( handler );
    }

    public void Close() => _closed = true;
}
