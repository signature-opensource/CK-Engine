using CK.TypeCache;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The scope of a local party of an App: a scope of AppIdentity.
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
