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
    // The paths replaced by their compiled form (see Replace).
    Dictionary<string, string?>? _replaced;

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

    /// <summary>
    /// Burns the compiled form of a <c>[Compile]</c> value: the engine that compiles it (a Cris frontier is compiled as a
    /// run time filter, the run time reads the name of the filter) replaces the value as the builder burnt it (its leaves:
    /// the value at the path and the ones below it, <c>"Frontier:0"</c>, <c>"Frontier:1"</c>...) by one value at the path.
    /// <para>
    /// Only a burnt value can be replaced: nothing burnt at or below the path is an error. A path is replaced once:
    /// replacing it again by the same value does nothing, by another value is an error.
    /// </para>
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="path">The path of the <c>[Compile]</c> value in the host's configuration (':' separated).</param>
    /// <param name="value">Its compiled form. Null burns an absent value.</param>
    /// <returns>True on success, false on error (an error is logged).</returns>
    public bool Replace( IActivityMonitor monitor, string path, string? value )
    {
        Throw.CheckNotNullOrWhiteSpaceArgument( path );
        _replaced ??= new Dictionary<string, string?>( StringComparer.OrdinalIgnoreCase );
        if( _replaced.TryGetValue( path, out var already ) )
        {
            if( already == value ) return true;
            monitor.Error( $"The compiled form of '{path}' is already '{already}': it can't be '{value}'." );
            return false;
        }
        var prefix = path + ':';
        var leaves = new List<string>();
        foreach( var k in _values.Keys )
        {
            if( k.Equals( path, StringComparison.OrdinalIgnoreCase ) || k.StartsWith( prefix, StringComparison.OrdinalIgnoreCase ) )
            {
                leaves.Add( k );
            }
        }
        if( leaves.Count == 0 )
        {
            monitor.Error( $"Nothing is burnt at '{path}': only a burnt [Compile] value can be replaced by its compiled form." );
            return false;
        }
        foreach( var k in leaves ) _values.Remove( k );
        _values.Add( path, value );
        _replaced.Add( path, value );
        return true;
    }
}
