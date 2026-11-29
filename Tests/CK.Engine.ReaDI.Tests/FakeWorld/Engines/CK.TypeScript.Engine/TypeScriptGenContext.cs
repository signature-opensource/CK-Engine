using CK.Core;
using CK.TypeCache;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The scope of one "ck-gen" target: a scope of TypeScript, under its App.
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
