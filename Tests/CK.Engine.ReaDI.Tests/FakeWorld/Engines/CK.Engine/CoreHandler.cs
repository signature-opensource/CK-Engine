using CK.Core;
using System.Collections.Immutable;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// A handler of the engine itself: a plain object given by the host, it exists once.
/// </summary>
[ReaDI]
public sealed class CoreHandler
{
    [ReaDI]
    public ImmutableArray<AppGenContext> OpenApps( GenContext gen ) => gen.Apps;

    /// <summary>
    /// The emission of an App (its source code signed, saved, compiled): once, after everything of the App.
    /// </summary>
    [ReaDI]
    public void Emit( IActivityMonitor monitor, Closed<AppGenContext> app )
    {
        monitor.Trace( $"Emitting the code of {app.Value}." );
    }
}
