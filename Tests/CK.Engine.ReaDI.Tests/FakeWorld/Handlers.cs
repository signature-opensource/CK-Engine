using CK.Core;
using CK.TypeCache;
using System.Collections.Generic;
using System.Collections.Immutable;

// The engine side of the fake world: the handlers. Nobody calls anybody: a [ReaDI] method is called
// because of what its parameters take.
namespace CK.Engine.ReaDI.Tests;

#region The engine itself: plain objects given by the host, each one exists once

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

#endregion

#region AppIdentity

/// <summary>
/// [AppIdentity] decorates one type: one handler object.
/// </summary>
[ReaDI]
public sealed class AppIdentityAttributeImpl : EngineAttributeImpl<ICachedType, AppIdentityAttribute>
{
    [ReaDI]
    public IEnumerable<PartyGenContext> OpenParties( AppGenContext app ) => app.Parties;

    [ReaDI]
    public void GenerateComponents( IActivityMonitor monitor, PartyGenContext party )
    {
        monitor.Trace( $"Generating the features and the options of {party}." );
    }
}

#endregion

#region Cris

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

/// <summary>
/// [CommandHandler] decorates a method: one handler object per decorated method.
/// </summary>
[ReaDI]
public sealed class CommandHandlerAttributeImpl : EngineAttributeImpl<CachedMethod, CommandHandlerAttribute>
{
    [ReaDI]
    public void Register( AppGenContext app, CrisTypeRegistry registry ) => registry.RegisterCommandHandler( DecoratedItem.ToStringWithDeclaringType() );
}

#endregion

#region The serialization layer and JSON

/// <summary>
/// The serialization layer is itself a builder: the TypeScript targets register their filters in it.
/// </summary>
[ReaDI]
public sealed class PocoExchangeAttributeImpl : EngineAttributeImpl<ICachedType, PocoExchangeAttribute>
{
    [ReaDI]
    public PocoSerialization Start( AppGenContext app, PocoTypeSystem poco ) => new PocoSerialization();

    [ReaDI]
    public void GenerateFilters( IActivityMonitor monitor, AppGenContext app, Closed<PocoSerialization> s )
    {
        s.Value.Close();
        monitor.Trace( $"Runtime filters of {app}: {s.Value.Filters.Concatenate()}." );
    }
}

[ReaDI]
public sealed class PocoJsonAttributeImpl : EngineAttributeImpl<ICachedType, PocoJsonAttribute>
{
    [ReaDI]
    public PocoJsonSerialization Generate( AppGenContext app, PocoSerialization s ) => new PocoJsonSerialization();
}

#endregion

#region TypeScript

/// <summary>
/// The engine of TypeScript: it opens its targets and owns the stages of each one. It calls nobody.
/// </summary>
[ReaDI]
public sealed class TypeScriptAttributeImpl : EngineAttributeImpl<ICachedType, TypeScriptAttribute>
{
    /// <summary>
    /// The targets of the App: one per client that declares "TypeScript", and the ones written in the App itself.
    /// </summary>
    [ReaDI]
    public IEnumerable<TypeScriptGenContext> OpenTargets( AppGenContext app ) => app.Targets;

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

/// <summary>
/// One handler object per decorated package.
/// </summary>
[ReaDI]
public sealed class TypeScriptPackageAttributeImpl : EngineAttributeImpl<ICachedType, TypeScriptPackageAttribute>
{
    /// <summary>
    /// In an App: its Poco types.
    /// </summary>
    [ReaDI]
    public void RegisterPocoTypes( AppGenContext app, PocoTypeSystemBuilder b ) => b.Register( $"Types of {DecoratedItem.Name}" );

    /// <summary>
    /// In a target: registers its package in the space (in any order).
    /// </summary>
    [ReaDI]
    public void RegisterPackage( IActivityMonitor monitor, TypeScriptGenContext target, ResSpaceConfiguration space )
    {
        space.RegisterPackage( monitor, DecoratedItem );
    }

    /// <summary>
    /// In a target, once sorted: writes its code. Called in the order of the space.
    /// </summary>
    [ReaDI]
    public void GenerateCode( TypeScriptGenContext target, ResSpaceData data, TypeScriptRoot code )
    {
        var package = data.CoreData.PackageIndex[DecoratedItem];
        code.Write( $"{package.FullName}/index.ts" );
    }
}

#endregion

#region Angular

[ReaDI]
public sealed class NgAppAttributeImpl : EngineAttributeImpl<ICachedType, NgAppAttribute>
{
    /// <summary>
    /// The Angular generator of the target is a product.
    /// </summary>
    [ReaDI]
    public AngularCodeGen StartAngular( IActivityMonitor monitor, TypeScriptGenContext target, TypeScriptRoot code )
    {
        var config = target.ReadConfiguration<NgAppConfiguration>( monitor, DecoratedItem );
        return new AngularCodeGen();
    }

    /// <summary>
    /// The "ck-gen" is installed: the Angular build.
    /// </summary>
    [ReaDI]
    public void Build( IActivityMonitor monitor, TypeScriptGenContext target, TypeScriptResult ts, AngularCodeGen angular )
    {
        monitor.Trace( $"Building {target} with the components {angular.Components.Concatenate()} and the providers {angular.Providers.Concatenate()}." );
    }
}

/// <summary>
/// A component of Angular is a package of the space, with its own attribute.
/// </summary>
[ReaDI]
public sealed class NgComponentAttributeImpl : EngineAttributeImpl<ICachedType, NgComponentAttribute>
{
    [ReaDI]
    public void RegisterPackage( IActivityMonitor monitor, TypeScriptGenContext target, ResSpaceConfiguration space )
    {
        space.RegisterPackage( monitor, DecoratedItem );
    }

    [ReaDI]
    public void GenerateCode( TypeScriptGenContext target, ResSpaceData data, TypeScriptRoot code, AngularCodeGen angular )
    {
        var package = data.CoreData.PackageIndex[DecoratedItem];
        code.Write( $"{package.FullName}/component.ts" );
        angular.RegisterComponent( DecoratedItem.Name );
    }
}

/// <summary>
/// A child attribute of a component: a handler of its own on the same type.
/// </summary>
[ReaDI]
public sealed class NgProviderAttributeImpl : ChildEngineAttributeImpl<ICachedType, NgProviderAttribute, NgComponentAttributeImpl>
{
    [ReaDI]
    public void AddProvider( TypeScriptGenContext target, ResSpaceData data, AngularCodeGen angular ) => angular.AddNgProvider( Attribute.ProviderCode );
}

#endregion
