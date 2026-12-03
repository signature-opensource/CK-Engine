using CK.Core;
using Microsoft.Extensions.Hosting;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace CK.Setup;

/// <summary>
/// The calls of the generated <see cref="ICKomposableMap.ConfigureHost"/> of an App and its
/// <see cref="ICKomposableMap.EnvironmentName"/>: a product of the App that the engine handlers complete and that the map
/// generator closes.
/// <para>
/// An action that takes it is a contributor: it adds the static methods that configure the host of the App (the
/// initialization of the identity of the application by CK.AppIdentity, for instance). The generated code calls them in
/// the order they are added, each once. It can also set the .NET environment of the host (the environment of the party
/// of the App, by CK.AppIdentity).
/// </para>
/// </summary>
public sealed class HostConfigurationBuilder
{
    readonly List<MethodInfo> _calls = new();
    string? _environmentName;

    internal HostConfigurationBuilder()
    {
    }

    /// <summary>
    /// Gets the methods to call, in their order.
    /// </summary>
    public IReadOnlyList<MethodInfo> Calls => _calls;

    /// <summary>
    /// Gets the .NET environment of the host (see <see cref="ICKomposableMap.EnvironmentName"/>). Null by default.
    /// </summary>
    public string? EnvironmentName => _environmentName;

    /// <summary>
    /// Sets the .NET environment of the host (see <see cref="ICKomposableMap.EnvironmentName"/>). It can be set once: setting
    /// another environment is an error.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="environmentName">The environment name ("Production", "Staging", etc.).</param>
    /// <returns>True on success, false on error (an error is logged).</returns>
    public bool SetEnvironmentName( IActivityMonitor monitor, string environmentName )
    {
        Throw.CheckNotNullOrWhiteSpaceArgument( environmentName );
        if( _environmentName != null && _environmentName != environmentName )
        {
            monitor.Error( $"The environment of the host is already '{_environmentName}': it can't be '{environmentName}'." );
            return false;
        }
        _environmentName = environmentName;
        return true;
    }

    /// <summary>
    /// Adds a call to a public static method of a public type that takes the builder of the host and returns nothing:
    /// <c>public static void M( IHostApplicationBuilder builder )</c>. Adding the same method again does nothing.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="type">The type that declares the method.</param>
    /// <param name="methodName">The name of the method.</param>
    /// <returns>True on success, false when the method doesn't exist or has another signature (an error is logged).</returns>
    public bool AddCall( IActivityMonitor monitor, Type type, string methodName )
    {
        Throw.CheckNotNullArgument( type );
        Throw.CheckNotNullOrWhiteSpaceArgument( methodName );
        var m = type.GetMethod( methodName, BindingFlags.Public | BindingFlags.Static, [typeof( IHostApplicationBuilder )] );
        if( m == null || m.ReturnType != typeof( void ) || !type.IsVisible || type.IsGenericTypeDefinition )
        {
            monitor.Error( $"The host configuration method '{type.ToCSharpName()}.{methodName}' must be 'public static void {methodName}( IHostApplicationBuilder builder )' of a public type." );
            return false;
        }
        if( !_calls.Contains( m ) ) _calls.Add( m );
        return true;
    }
}
