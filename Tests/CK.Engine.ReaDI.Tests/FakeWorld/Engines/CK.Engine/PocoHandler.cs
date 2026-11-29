using CK.Core;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// A handler of the engine itself: the Poco type system of an App.
/// </summary>
[ReaDI]
public sealed class PocoHandler
{
    [ReaDI]
    public PocoTypeSystemBuilder Start( AppGenContext app ) => new PocoTypeSystemBuilder();

    /// <summary>
    /// Called when every action of the App that takes the builder has been called.
    /// </summary>
    [ReaDI]
    public PocoTypeSystem Lock( IActivityMonitor monitor, AppGenContext app, Closed<PocoTypeSystemBuilder> b ) => b.Value.Lock( monitor );
}
