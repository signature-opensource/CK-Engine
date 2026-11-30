using CK.Core;
using CK.TypeCache;

namespace CK.Setup;

/// <summary>
/// The implementation of <see cref="RegisterPocoTypeAttribute"/> (and of its specializations): registers the
/// <see cref="RegisterPocoTypeAttribute.Type"/> in the Poco type system of every App that contains the decorated type.
/// </summary>
[ReaDI]
public sealed class RegisterPocoTypeAttributeImpl : EngineAttributeImpl<ICachedType, RegisterPocoTypeAttribute>
{
    /// <summary>
    /// Registers the type (see <see cref="PocoTypeSystemBuilder.RegisterOblivious(IActivityMonitor, System.Type)"/>):
    /// an error is logged when it can't be registered.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="app">The App.</param>
    /// <param name="builder">The Poco type system builder of the App.</param>
    [ReaDI]
    public void Register( IActivityMonitor monitor, AppGenContext app, PocoTypeSystemBuilder builder )
    {
        bool hasError = false;
        using( monitor.OnError( () => hasError = true ) )
        {
            if( builder.RegisterOblivious( monitor, Attribute.Type ) == null && !hasError )
            {
                monitor.Error( $"[{AttributeName}] on '{DecoratedItem}': unable to register the type '{Attribute.Type:C}' in the Poco type system." );
            }
        }
    }
}
