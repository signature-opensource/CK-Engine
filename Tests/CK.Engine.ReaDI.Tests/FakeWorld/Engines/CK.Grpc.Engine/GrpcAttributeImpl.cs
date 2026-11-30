using CK.Core;
using CK.TypeCache;
using System.Collections.Generic;
using System.Linq;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The engine of gRPC: it opens its targets and owns the stages of each one, like the engine of TypeScript.
/// Each of its targets has its own resource space: the same types of CK.ResourceSpace are returned in the
/// targets of the two languages, and no scope instance sees two of them.
/// </summary>
[ReaDI]
public sealed class GrpcAttributeImpl : EngineAttributeImpl<ICachedType, GrpcAttribute>
{
    /// <summary>
    /// The targets of the configuration of the App: one per client that declares "Grpc".
    /// </summary>
    [ReaDI]
    public IEnumerable<GrpcGenContext> OpenTargets( AppGenContext app )
    {
        return app.Configuration.GrpcTargets.Select( t => new GrpcGenContext( app, t.Key, t.Value ) ).ToList();
    }

    /// <summary>
    /// The ".proto" files of the target. What the two languages share is in the App: the Poco type system.
    /// </summary>
    [ReaDI]
    public ProtoFiles StartProto( GrpcGenContext target, PocoTypeSystem poco ) => new ProtoFiles();

    /// <summary>
    /// The resource space of the target: it knows the types of the target only.
    /// </summary>
    [ReaDI]
    public ResSpaceConfiguration StartSpace( GrpcGenContext target ) => new ResSpaceConfiguration( target.TypeCache, target.Contains );

    /// <summary>
    /// Every package is registered: the topological sort.
    /// </summary>
    [ReaDI]
    public ResSpaceData? Sort( IActivityMonitor monitor, GrpcGenContext target, Closed<ResSpaceConfiguration> space )
    {
        var collector = space.Value.Build( monitor );
        return collector != null ? new ResSpaceDataBuilder( collector ).Build( monitor ) : null;
    }

    /// <summary>
    /// Everybody has written its files: they are compiled (the fake stops here).
    /// </summary>
    [ReaDI]
    public ProtoDescriptor Compile( GrpcGenContext target, Closed<ProtoFiles> files ) => files.Value.Compile();
}
