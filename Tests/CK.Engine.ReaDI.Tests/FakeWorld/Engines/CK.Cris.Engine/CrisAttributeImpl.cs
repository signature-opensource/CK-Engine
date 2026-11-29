using CK.Core;
using CK.TypeCache;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The engine of Cris.
/// </summary>
[ReaDI]
public sealed class CrisAttributeImpl : EngineAttributeImpl<ICachedType, CrisAttribute>
{
    [ReaDI]
    public void RegisterTypes( AppGenContext app, PocoTypeSystemBuilder b ) => b.Register( "Cris types" );

    [ReaDI]
    public CrisTypeRegistry CreateRegistry( AppGenContext app, PocoTypeSystem poco ) => new CrisTypeRegistry();

    /// <summary>
    /// Called when every handler has registered: checks the commands without handler, generates the directory.
    /// </summary>
    [ReaDI]
    public void GenerateDirectory( IActivityMonitor monitor, AppGenContext app, Closed<CrisTypeRegistry> registry )
    {
        registry.Value.Close();
        monitor.Trace( $"Cris directory of {app} with {registry.Value.Handlers.Count} handlers." );
    }
}
