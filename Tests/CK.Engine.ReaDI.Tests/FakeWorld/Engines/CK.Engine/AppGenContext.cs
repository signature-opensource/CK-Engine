using CK.TypeCache;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The scope of an App: it holds the types of the App and its configuration.
/// </summary>
public sealed class AppGenContext : IReaDIScope<GenContext>
{
    readonly HashSet<ICachedType> _types;

    public AppGenContext( GlobalTypeCache typeCache, string name, params Type[] types )
    {
        TypeCache = typeCache;
        Name = name;
        _types = types.Select( typeCache.Get ).ToHashSet();
        Configuration = new AppConfiguration();
    }

    public GlobalTypeCache TypeCache { get; }

    public string Name { get; }

    public IReadOnlySet<ICachedType> Types => _types;

    public AppConfiguration Configuration { get; }

    public AppGenContext AddParty( string name )
    {
        Configuration.Parties.Add( name );
        return this;
    }

    public AppGenContext AddTarget( string name, params Type[] types )
    {
        Configuration.TypeScriptTargets.Add( new KeyValuePair<string, Type[]>( name, types ) );
        return this;
    }

    public AppGenContext AddGrpcTarget( string name, params Type[] types )
    {
        Configuration.GrpcTargets.Add( new KeyValuePair<string, Type[]>( name, types ) );
        return this;
    }

    public bool Contains( ICachedType type ) => _types.Contains( type );

    public override string ToString() => $"App {Name}";
}
