using CK.Core;
using Microsoft.Extensions.Hosting;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace CK.Setup;

/// <summary>
/// The calls of the generated <see cref="ICKomposableMap.ConfigureHost"/> of an App: a product of the App that the engine
/// handlers complete and that the map generator closes.
/// <para>
/// An action that takes it is a contributor: it adds the static methods that configure the host of the App (the
/// initialization of the identity of the application by CK.AppIdentity, for instance). The generated code calls them in
/// the order they are added, each once.
/// </para>
/// </summary>
public sealed class HostConfigurationBuilder
{
    readonly List<MethodInfo> _calls = new();

    internal HostConfigurationBuilder()
    {
    }

    /// <summary>
    /// Gets the methods to call, in their order.
    /// </summary>
    public IReadOnlyList<MethodInfo> Calls => _calls;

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
