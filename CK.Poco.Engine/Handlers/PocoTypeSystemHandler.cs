using CK.Core;
using CK.Engine.ReaDI;
using CK.TypeCache;
using System.Collections.Generic;

namespace CK.Setup;

/// <summary>
/// Registers the Poco compliant types that the types of an App bring (their <see cref="ICachedType.AlsoRegisterTypes"/>
/// and the <see cref="ICachedType.OptionalAlsoRegisterTypes"/> that the App contains) and locks the Poco type system of
/// the App once every action that takes its <see cref="PocoTypeSystemBuilder"/> has been called. This is a handler of the
/// host (the engine gives it to the ReaDI run); the builder itself is a product of the engine.
/// </summary>
[ReaDI]
public sealed class PocoTypeSystemHandler
{
    /// <summary>
    /// Registers the [AlsoRegisterType] targets of the types of the App that are Poco types (an enum, a record, a
    /// collection, a basic type, an IPoco): a type that no <see cref="IPoco"/> reaches becomes a Poco type this way. The
    /// optional targets are registered when the App contains them. The other targets (services, real objects) are not
    /// concerned (see <see cref="PocoTypeSystemBuilder.IsPocoCandidate(System.Type)"/>).
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="app">The App.</param>
    /// <param name="builder">The Poco type system builder of the App.</param>
    [ReaDI]
    public void RegisterAlsoTypes( IActivityMonitor monitor, AppGenContext app, PocoTypeSystemBuilder builder )
    {
        RegisterAlsoTypes( monitor, app.Group.ConfiguredTypes.AllTypes, builder );
    }

    /// <summary>
    /// Registers the [AlsoRegisterType] targets of a set of types that are Poco types, and their optional targets that the
    /// set contains (see <see cref="RegisterAlsoTypes(IActivityMonitor, AppGenContext, PocoTypeSystemBuilder)"/>): the
    /// configurator's host (CK.CKonf) starts the Poco type system of an App as the engine does.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="members">The types of the App.</param>
    /// <param name="builder">The Poco type system builder of the App.</param>
    public static void RegisterAlsoTypes( IActivityMonitor monitor, IReadOnlySet<ICachedType> members, PocoTypeSystemBuilder builder )
    {
        Throw.CheckNotNullArgument( monitor );
        Throw.CheckNotNullArgument( members );
        Throw.CheckNotNullArgument( builder );
        var done = new HashSet<ICachedType>();
        foreach( var t in members )
        {
            foreach( var also in t.AlsoRegisterTypes ) Register( monitor, builder, t, also, "AlsoRegisterType", done );
            foreach( var also in t.OptionalAlsoRegisterTypes )
            {
                if( members.Contains( also ) ) Register( monitor, builder, t, also, "OptionalAlsoRegisterType", done );
            }
        }

        static void Register( IActivityMonitor monitor,
                              PocoTypeSystemBuilder builder,
                              ICachedType source,
                              ICachedType also,
                              string attributeName,
                              HashSet<ICachedType> done )
        {
            if( !done.Add( also ) || !PocoTypeSystemBuilder.IsPocoCandidate( also.Type ) ) return;
            bool hasError = false;
            using( monitor.OnError( () => hasError = true ) )
            {
                if( builder.RegisterOblivious( monitor, also.Type ) == null && !hasError )
                {
                    monitor.Error( $"[{attributeName}<{also.Name}>] on '{source}': unable to register the type '{also}' in the Poco type system." );
                }
            }
        }
    }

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
