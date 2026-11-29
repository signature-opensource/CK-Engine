using CK.Core;
using System.Collections.Generic;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// A builder: it refuses a registration once it is locked (a call in the wrong order fails the test).
/// </summary>
public sealed class PocoTypeSystemBuilder
{
    readonly List<string> _registered = new();
    bool _locked;

    public void Register( string what )
    {
        Throw.CheckState( "The type system is locked.", !_locked );
        _registered.Add( what );
    }

    public PocoTypeSystem Lock( IActivityMonitor monitor )
    {
        _locked = true;
        monitor.Trace( $"Poco type system locked with: {_registered.Concatenate()}." );
        return new PocoTypeSystem( _registered );
    }
}
