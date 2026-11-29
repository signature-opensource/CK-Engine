using CK.Core;
using CK.TypeCache;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

// The scopes of the fake world: the levels of the run. Each instance holds its types and says what it contains.
namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The root: the AppContext. It is given to the engine.
/// </summary>
public sealed class GenContext
{
    public GenContext( GlobalTypeCache typeCache, params AppGenContext[] apps )
    {
        TypeCache = typeCache;
        Apps = apps.ToImmutableArray();
    }

    public GlobalTypeCache TypeCache { get; }

    public ImmutableArray<AppGenContext> Apps { get; }

    /// <summary>
    /// The types of the run: the union of the types of the Apps.
    /// </summary>
    public IEnumerable<ICachedType> AllTypes => Apps.SelectMany( a => a.Types ).Distinct();
}

/// <summary>
/// An App.
/// </summary>
public sealed class AppGenContext : IReaDIScope<GenContext>
{
    readonly HashSet<ICachedType> _types;

    public AppGenContext( GlobalTypeCache typeCache, string name, params Type[] types )
    {
        TypeCache = typeCache;
        Name = name;
        _types = types.Select( typeCache.Get ).ToHashSet();
        Parties = new List<PartyGenContext>();
        Targets = new List<TypeScriptGenContext>();
    }

    public GlobalTypeCache TypeCache { get; }

    public string Name { get; }

    public IReadOnlySet<ICachedType> Types => _types;

    /// <summary>
    /// The local parties of the configuration of the App.
    /// </summary>
    public List<PartyGenContext> Parties { get; }

    /// <summary>
    /// The TypeScript targets of the configuration of the App: one per client that declares "TypeScript", and the
    /// ones written in the App itself.
    /// </summary>
    public List<TypeScriptGenContext> Targets { get; }

    public AppGenContext AddParty( string name )
    {
        Parties.Add( new PartyGenContext( this, name ) );
        return this;
    }

    public AppGenContext AddTarget( string name, params Type[] types )
    {
        Targets.Add( new TypeScriptGenContext( this, name, types ) );
        return this;
    }

    public bool Contains( ICachedType type ) => _types.Contains( type );

    public override string ToString() => $"App {Name}";
}

/// <summary>
/// A local party of an App: a scope of AppIdentity.
/// </summary>
public sealed class PartyGenContext : IReaDIScope<AppGenContext>
{
    public PartyGenContext( AppGenContext app, string name )
    {
        App = app;
        Name = name;
    }

    public AppGenContext App { get; }

    public string Name { get; }

    public bool Contains( ICachedType type ) => App.Contains( type );

    public override string ToString() => $"Party {Name}";
}

/// <summary>
/// One "ck-gen" target: a scope of TypeScript, under its App.
/// </summary>
public sealed class TypeScriptGenContext : IReaDIScope<AppGenContext>
{
    readonly HashSet<ICachedType> _types;

    public TypeScriptGenContext( AppGenContext app, string name, Type[] types )
    {
        App = app;
        Name = name;
        _types = types.Select( app.TypeCache.Get ).ToHashSet();
    }

    public AppGenContext App { get; }

    public string Name { get; }

    public GlobalTypeCache TypeCache => App.TypeCache;

    public bool Contains( ICachedType type ) => _types.Contains( type );

    /// <summary>
    /// Gives the section of a configurable type at this level, read through its model. The configuration is not a
    /// product: it is there from the start, and the library knows nothing of it.
    /// </summary>
    public TModel ReadConfiguration<TModel>( IActivityMonitor monitor, ICachedType configurable ) where TModel : class, new()
    {
        monitor.Trace( $"Reading the '{typeof( TModel ).Name}' of '{configurable.Name}' for {this}." );
        return new TModel();
    }

    public override string ToString() => $"Target {Name}";
}
