using CK.Core;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace CK.Setup;

/// <summary>
/// The core actions of the engine: it opens the Apps and creates their burnt values and their host configuration. This is a handler of the host
/// (the engine gives it to the ReaDI run).
/// </summary>
[ReaDI]
public sealed class EngineCoreHandler
{
    /// <summary>
    /// Opens the Apps, the unified one first.
    /// </summary>
    /// <param name="gen">The root context.</param>
    /// <returns>The Apps.</returns>
    [ReaDI]
    public ImmutableArray<AppGenContext> OpenApps( GenContext gen ) => gen.Apps;

    /// <summary>
    /// The values burnt in the code of an App: the ones of the App builder (the values of a group are the same in its
    /// BinPaths), completed by the handlers that take it, closed by the map generator.
    /// </summary>
    /// <param name="app">The App.</param>
    /// <returns>The burnt values of the App.</returns>
    [ReaDI]
    public CompiledConfigurationBuilder CreateCompiledConfiguration( AppGenContext app )
    {
        // The purely unified group has no BinPath of its own (and no map).
        if( app.IsUnifiedPure ) return new CompiledConfigurationBuilder( new Dictionary<string, string?>(), Array.Empty<string>() );
        var configuration = app.Group.Configurations[0];
        return new CompiledConfigurationBuilder( configuration.CompiledValues, configuration.CompiledLocks );
    }

    /// <summary>
    /// The calls of the generated host configuration of an App (<see cref="ICKomposableMap.ConfigureHost"/>): completed by
    /// the handlers that take it, closed by the map generator.
    /// </summary>
    /// <param name="app">The App.</param>
    /// <returns>The host configuration of the App.</returns>
    [ReaDI]
    public HostConfigurationBuilder CreateHostConfiguration( AppGenContext app ) => new HostConfigurationBuilder();

    /// <summary>
    /// The description of an App (what the engines computed, for the tools): completed by the handlers that take it,
    /// written by the App builder after the run.
    /// </summary>
    /// <param name="app">The App.</param>
    /// <returns>The description of the App.</returns>
    [ReaDI]
    public AppDescription CreateDescription( AppGenContext app ) => new AppDescription();
}
