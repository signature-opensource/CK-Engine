using CK.Core;
using CK.TypeCache;
using System.Collections.Generic;
using System.Linq;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The engine of TypeScript: it opens its targets and owns the stages of each one. It calls nobody.
/// </summary>
[ReaDI]
public sealed class TypeScriptAttributeImpl : EngineAttributeImpl<ICachedType, TypeScriptAttribute>
{
    /// <summary>
    /// The targets of the configuration of the App: one per client that declares "TypeScript", and the ones
    /// written in the App itself.
    /// </summary>
    [ReaDI]
    public IEnumerable<TypeScriptGenContext> OpenTargets( AppGenContext app )
    {
        return app.Configuration.TypeScriptTargets.Select( t => new TypeScriptGenContext( app, t.Key, t.Value ) ).ToList();
    }

    /// <summary>
    /// The TypeScript code of the target. JSON is optional: null in an App without [PocoJson].
    /// Registers the filter of the target in the serialization layer of its App, when there is one.
    /// </summary>
    [ReaDI]
    public TypeScriptRoot StartCode( TypeScriptGenContext target,
                                     PocoTypeSystem poco,
                                     PocoJsonSerialization? json = null,
                                     PocoSerialization? s = null )
    {
        s?.RegisterFilter( "TypeScript" + target.Name );
        return new TypeScriptRoot();
    }

    /// <summary>
    /// The resource space of the target: it knows the types of the target only.
    /// </summary>
    [ReaDI]
    public ResSpaceConfiguration StartSpace( IActivityMonitor monitor, TypeScriptGenContext target )
    {
        var config = target.ReadConfiguration<TypeScriptClientConfiguration>( monitor, DecoratedItem );
        return new ResSpaceConfiguration( target.TypeCache, target.Contains );
    }

    /// <summary>
    /// Every package is registered: the topological sort.
    /// </summary>
    [ReaDI]
    public ResSpaceData? Sort( IActivityMonitor monitor, TypeScriptGenContext target, Closed<ResSpaceConfiguration> space )
    {
        var collector = space.Value.Build( monitor );
        return collector != null ? new ResSpaceDataBuilder( collector ).Build( monitor ) : null;
    }

    /// <summary>
    /// Everybody has written its code: the files are generated and published.
    /// </summary>
    [ReaDI]
    public TypeScriptCode Publish( TypeScriptGenContext target, Closed<TypeScriptRoot> code ) => code.Value.Publish();

    /// <summary>
    /// The sorted packages and the published code: the resource handlers can be registered.
    /// </summary>
    [ReaDI]
    public ResSpaceBuilder StartInstall( TypeScriptGenContext target, ResSpaceData data, TypeScriptCode code ) => new ResSpaceBuilder( data );

    /// <summary>
    /// Every resource handler is registered: the space is built and installed in the "ck-gen" folder
    /// (the fake stops here).
    /// </summary>
    [ReaDI]
    public TypeScriptResult Install( TypeScriptGenContext target, Closed<ResSpaceBuilder> b ) => new TypeScriptResult();
}
