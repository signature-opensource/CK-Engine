using CK.Core;
using CK.TypeCache;
using System.Collections.Generic;
using System.Linq;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The engine of AppIdentity. [AppIdentity] decorates one type: one handler object.
/// </summary>
[ReaDI]
public sealed class AppIdentityAttributeImpl : EngineAttributeImpl<ICachedType, AppIdentityAttribute>
{
    /// <summary>
    /// The local parties of the configuration of the App.
    /// </summary>
    [ReaDI]
    public IEnumerable<PartyGenContext> OpenParties( AppGenContext app )
    {
        return app.Configuration.Parties.Select( name => new PartyGenContext( app, name ) ).ToList();
    }

    [ReaDI]
    public void GenerateComponents( IActivityMonitor monitor, PartyGenContext party )
    {
        monitor.Trace( $"Generating the features and the options of {party}." );
    }
}
