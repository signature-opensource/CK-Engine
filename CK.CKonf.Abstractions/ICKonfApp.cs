using CK.Core;
using CK.TypeCache;
using System;
using System.Collections.Generic;

namespace CK.Setup;

/// <summary>
/// The context of an App for the analyzers of its sections: the types of the App as the build computes them (its packages,
/// minus its exclusions), its configuration in the edited view, its Poco type system. The host computes it once for a set
/// of packages and exclusions: the analyzers share it.
/// </summary>
public interface ICKonfApp
{
    /// <summary>
    /// Gets the name of the App ("$Front").
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets the configuration of the App in the edited view (the central configuration or a deployment, merged).
    /// </summary>
    ImmutableConfigurationSection Configuration { get; }

    /// <summary>
    /// Gets the type cache of the App.
    /// </summary>
    GlobalTypeCache TypeCache { get; }

    /// <summary>
    /// Gets the assemblies of the types of the App (the packages that the App keeps).
    /// </summary>
    IReadOnlyCollection<CachedAssembly> Assemblies { get; }

    /// <summary>
    /// Gets the types of the App: the types of its packages minus its exclusions, with their <c>[AlsoRegisterType]</c>
    /// closure, as the build considers them.
    /// </summary>
    IReadOnlyCollection<ICachedType> Types { get; }

    /// <summary>
    /// Gets the BinPath of the App: its configuration of the types, its named type sets (<see cref="BinPathConfiguration.FindTypeSet(string)"/>:
    /// the type set of a TypeScript client is named after it).
    /// </summary>
    BinPathConfiguration BinPath { get; }

    /// <summary>
    /// Gets the members of the named type sets of the <see cref="BinPath"/>, by name, as the build computes them.
    /// </summary>
    IReadOnlyDictionary<string, IReadOnlySet<ICachedType>> TypeSets { get; }

    /// <summary>
    /// Gets the Poco type system of the App: its IPoco families and the Poco compliant types that its types register
    /// (<c>[AlsoRegisterType]</c>), built on the first call, as the build starts it. The engines of the build may register
    /// other types (the code generators): they are not here.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <returns>The type system, null on error (logged once, on the first call).</returns>
    IPocoTypeSystem? GetPocoTypeSystem( IActivityMonitor monitor );

    /// <summary>
    /// Gets or creates an object that the analyzers share for this App (the named frontiers of the App, the selection of
    /// its clients...): one per type <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The type of the object.</typeparam>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="factory">Creates the object, the first time.</param>
    /// <returns>The object.</returns>
    T GetOrAdd<T>( IActivityMonitor monitor, Func<IActivityMonitor, ICKonfApp, T> factory ) where T : class;
}
