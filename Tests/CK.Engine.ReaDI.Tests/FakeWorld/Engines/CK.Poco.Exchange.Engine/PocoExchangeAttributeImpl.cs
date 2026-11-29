using CK.Core;
using CK.TypeCache;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The engine of the serialization layer.
/// </summary>
[ReaDI]
public sealed class PocoExchangeAttributeImpl : EngineAttributeImpl<ICachedType, PocoExchangeAttribute>
{
    [ReaDI]
    public PocoSerialization Start( AppGenContext app, PocoTypeSystem poco ) => new PocoSerialization();

    /// <summary>
    /// Called after the TypeScript targets of the App: they take the <see cref="PocoSerialization"/> to register
    /// their filter.
    /// </summary>
    [ReaDI]
    public void GenerateFilters( IActivityMonitor monitor, AppGenContext app, Closed<PocoSerialization> s )
    {
        s.Value.Close();
        monitor.Trace( $"Runtime filters of {app}: {s.Value.Filters.Concatenate()}." );
    }
}
