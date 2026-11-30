using CK.TypeCache;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The scope of one gRPC target (a folder of ".proto" files): a scope of gRPC, under its App, next to the
/// <see cref="TypeScriptGenContext"/> of TypeScript. The two don't know each other.
/// </summary>
public sealed class GrpcGenContext : IReaDIScope<AppGenContext>
{
    readonly HashSet<ICachedType> _types;

    public GrpcGenContext( AppGenContext app, string name, Type[] types )
    {
        App = app;
        Name = name;
        _types = types.Select( app.TypeCache.Get ).ToHashSet();
    }

    public AppGenContext App { get; }

    public string Name { get; }

    public GlobalTypeCache TypeCache => App.TypeCache;

    public bool Contains( ICachedType type ) => _types.Contains( type );

    public override string ToString() => $"Grpc target {Name}";
}
