using CK.Core;
using System;
using System.Collections.Generic;

namespace CK.Setup;

/// <summary>
/// The values burnt in the generated code of an App (its <see cref="ICKomposableMap.CompiledConfiguration"/>): a product of
/// the App that the engine handlers complete and that the map generator closes. It starts with the values and the locks of
/// the App builder (<see cref="BinPathConfiguration.CompiledValues"/> and <see cref="BinPathConfiguration.CompiledLocks"/>).
/// <para>
/// An action that takes it is a contributor: it adds the values that the run time of a package reads from the generated
/// code (the facts of a TypeScript client, for instance), by their path in the host's configuration.
/// </para>
/// </summary>
public sealed class CompiledConfigurationBuilder
{
    readonly Dictionary<string, string?> _values;
    readonly HashSet<string> _locks;

    internal CompiledConfigurationBuilder( IReadOnlyDictionary<string, string?> values, IEnumerable<string> locks )
    {
        _values = new Dictionary<string, string?>( values, StringComparer.OrdinalIgnoreCase );
        _locks = new HashSet<string>( locks, StringComparer.OrdinalIgnoreCase );
    }

    /// <summary>
    /// Gets the burnt values, by their path in the host's configuration (case insensitive). A null value burns an absent value.
    /// </summary>
    public IReadOnlyDictionary<string, string?> Values => _values;

    /// <summary>
    /// Gets the patterns of the paths that the build locks (see <see cref="ConfigurationPathPattern"/>).
    /// </summary>
    public IReadOnlySet<string> Locks => _locks;

    /// <summary>
    /// Burns a value. A value can be burnt once: burning another value at the same path is an error.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="path">The path of the value in the host's configuration (':' separated).</param>
    /// <param name="value">The value. Null burns an absent value.</param>
    /// <returns>True on success, false on error (an error is logged).</returns>
    public bool Add( IActivityMonitor monitor, string path, string? value )
    {
        Throw.CheckNotNullOrWhiteSpaceArgument( path );
        if( _values.TryGetValue( path, out var already ) )
        {
            if( already == value ) return true;
            monitor.Error( $"The burnt value '{path}' is already '{already}': it can't be '{value}'." );
            return false;
        }
        _values.Add( path, value );
        return true;
    }
}
