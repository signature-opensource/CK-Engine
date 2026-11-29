using CK.Core;
using System.Collections.Generic;

// The products of the fake world: what the actions return for the other actions.
// A builder refuses a contribution once it is closed: a call in the wrong order fails the test.
namespace CK.Engine.ReaDI.Tests;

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

public sealed class PocoTypeSystem
{
    public PocoTypeSystem( IReadOnlyList<string> types ) => Types = types;

    public IReadOnlyList<string> Types { get; }
}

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

public sealed class PocoJsonSerialization
{
}

/// <summary>
/// The TypeScript code of a target: everybody writes in it until it is published.
/// </summary>
public sealed class TypeScriptRoot
{
    readonly List<string> _files = new();
    bool _published;

    public IReadOnlyList<string> Files => _files;

    public void Write( string file )
    {
        Throw.CheckState( "The code is published.", !_published );
        _files.Add( file );
    }

    public TypeScriptCode Publish()
    {
        _published = true;
        return new TypeScriptCode( _files );
    }
}

public sealed class TypeScriptCode
{
    public TypeScriptCode( IReadOnlyList<string> files ) => Files = files;

    public IReadOnlyList<string> Files { get; }
}

public sealed class TypeScriptResult
{
}

/// <summary>
/// The Angular generator of a target.
/// </summary>
public sealed class AngularCodeGen
{
    readonly List<string> _components = new();
    readonly List<string> _providers = new();

    public IReadOnlyList<string> Components => _components;

    public IReadOnlyList<string> Providers => _providers;

    public void RegisterComponent( string name ) => _components.Add( name );

    public void AddNgProvider( string providerCode ) => _providers.Add( providerCode );
}
