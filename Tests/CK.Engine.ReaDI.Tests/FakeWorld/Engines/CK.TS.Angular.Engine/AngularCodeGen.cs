using System.Collections.Generic;

namespace CK.Engine.ReaDI.Tests;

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
