using CK.Core;
using CK.Engine.ReaDI;

namespace CK.Setup;

/// <summary>
/// Locks the Poco type system of an App once every action that takes its <see cref="PocoTypeSystemBuilder"/> (the
/// registrations, like the <see cref="RegisterPocoTypeAttributeImpl"/>) has been called. This is a handler of the host
/// (the engine gives it to the ReaDI run); the builder itself is a product of the engine.
/// </summary>
[ReaDI]
public sealed class PocoTypeSystemHandler
{
    /// <summary>
    /// Locks the builder: the <see cref="IPocoTypeSystem"/> is the finished product.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="app">The App.</param>
    /// <param name="builder">The closed builder of the App.</param>
    /// <returns>The locked type system.</returns>
    [ReaDI]
    public IPocoTypeSystem Lock( IActivityMonitor monitor, AppGenContext app, Closed<PocoTypeSystemBuilder> builder ) => builder.Value.Lock( monitor );
}
