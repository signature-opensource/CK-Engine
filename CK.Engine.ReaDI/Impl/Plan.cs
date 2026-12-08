using CK.Core;
using CK.TypeCache;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace CK.Engine.ReaDI;

/// <summary>
/// What is known before any call: the handlers in their default order, the scope types, the actions and the
/// product types, with the checks that depend on the signatures only.
/// </summary>
sealed class Plan
{
    readonly GlobalTypeCache _typeCache;
    readonly Type _rootType;
    readonly bool _debugMode;
    readonly Dictionary<Type, ScopeType?> _scopes;
    readonly Dictionary<Type, HandlerClass?> _classes;
    readonly List<Handler> _handlers;
    readonly Dictionary<Type, List<ProductInfo>> _products;
    bool _success;

    Plan( GlobalTypeCache typeCache, Type rootType, bool debugMode )
    {
        _typeCache = typeCache;
        _rootType = rootType;
        _debugMode = debugMode;
        _scopes = new Dictionary<Type, ScopeType?>();
        _classes = new Dictionary<Type, HandlerClass?>();
        _handlers = new List<Handler>();
        _products = new Dictionary<Type, List<ProductInfo>>();
        _success = true;
    }

    public IReadOnlyList<Handler> Handlers => _handlers;

    public ScopeType RootScope => _scopes[_rootType]!;

    /// <summary>
    /// Creates the plan. Errors are logged.
    /// </summary>
    /// <returns>The plan or null on error.</returns>
    public static Plan? Create( IActivityMonitor monitor,
                                GlobalTypeCache typeCache,
                                object root,
                                IEnumerable<object> hostHandlers,
                                IEnumerable<ICachedType> types,
                                bool debugMode )
    {
        // The discovery reads the public members of every type of the run: its duration is logged (it decides
        // whether the IReaDITypeAttribute trigger is needed).
        var start = Stopwatch.GetTimestamp();
        var plan = new Plan( typeCache, root.GetType(), debugMode );
        plan._scopes.Add( plan._rootType, new ScopeType( plan._rootType, null ) );
        plan.DiscoverHandlers( monitor, hostHandlers, types );
        if( plan._success ) plan.CheckProducts( monitor );
        if( !plan._success ) return null;
        monitor.Info( $"ReaDI plan: {plan._handlers.Count} handler(s) of {plan._classes.Values.Count( c => c != null )} class(es), {plan._classes.Values.Sum( c => c?.Actions.Count ?? 0 )} action(s), {plan._scopes.Values.Count( s => s != null )} scope type(s), in {Stopwatch.GetElapsedTime( start ).TotalMilliseconds:0} ms." );
        return plan;
    }

    void Error( IActivityMonitor monitor, string message )
    {
        monitor.Error( message );
        _success = false;
    }

    #region Handlers

    void DiscoverHandlers( IActivityMonitor monitor, IEnumerable<object> hostHandlers, IEnumerable<ICachedType> types )
    {
        // The handlers of the host, as given.
        foreach( var h in hostHandlers )
        {
            var c = GetClass( monitor, h.GetType(), isHostHandler: true );
            if( c != null ) _handlers.Add( new Handler( h, c, null, _handlers.Count, c.DisplayName ) );
        }
        // The implementations of the engine attributes, by the name of their decorated type, then by their member.
        // A member is decorated in the type that declares it: a base class or an interface of a type of the run is read
        // too, its members apply where a type of the run that inherits them applies (see Handler.Inheritors).
        var runTypes = new HashSet<ICachedType>( types );
        var inheritors = new Dictionary<ICachedType, List<ICachedType>>();
        var withMembers = new Dictionary<ICachedType, bool>();
        foreach( var t in runTypes )
        {
            for( var b = t.BaseType; b != null; b = b.BaseType ) AddInheritor( b, t );
            foreach( var i in t.Interfaces ) AddInheritor( i, t );
        }
        foreach( var t in runTypes.Concat( inheritors.Keys.Where( b => !runTypes.Contains( b ) ) )
                                  .OrderBy( t => t.CSharpName, StringComparer.Ordinal )
                                  .ThenBy( t => t.Type.Assembly.FullName, StringComparer.Ordinal ) )
        {
            bool isRunType = runTypes.Contains( t );
            // The attributes of a type apply to the type only.
            if( isRunType ) AddItemHandlers( monitor, t, t, t.Name, ImmutableArray<ICachedType>.Empty );
            var inheritedBy = inheritors.TryGetValue( t, out var l ) ? l.ToImmutableArray() : ImmutableArray<ICachedType>.Empty;
            // First version: the public members of every type are read.
            foreach( var m in t.DeclaredMembers.Where( m => HasEngineAttribute( m ) )
                                               .OrderBy( m => m.Name, StringComparer.Ordinal )
                                               .ThenBy( m => m.ToString(), StringComparer.Ordinal ) )
            {
                AddItemHandlers( monitor, m, t, GetMemberName( t, m ), inheritedBy );
            }
            CheckNonPublicMembers( monitor, t.Type );
        }

        // Only the base classes and the interfaces that have a public member with an engine attribute are read.
        void AddInheritor( ICachedType b, ICachedType t )
        {
            if( !withMembers.TryGetValue( b, out var has ) )
            {
                has = b.DeclaredMembers.Any( HasEngineAttribute );
                withMembers.Add( b, has );
            }
            if( !has ) return;
            if( !inheritors.TryGetValue( b, out var list ) ) inheritors.Add( b, list = new List<ICachedType>() );
            list.Add( t );
        }
    }

    // The type cache reads the public members only: an engine attribute on another member would be silently ignored.
    // Not a debug check (the scan of the non-public members of the types of the run is cheap compared to the run).
    void CheckNonPublicMembers( IActivityMonitor monitor, Type type )
    {
        const BindingFlags nonPublic = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach( var m in type.GetMembers( nonPublic ) )
        {
            // A nested type is a type of the run (or not) on its own.
            if( m is Type ) continue;
            foreach( var a in m.GetCustomAttributesData() )
            {
                if( typeof( EngineAttribute ).IsAssignableFrom( a.AttributeType ) )
                {
                    var name = a.AttributeType.Name;
                    if( name.EndsWith( "Attribute", StringComparison.Ordinal ) ) name = name.Substring( 0, name.Length - 9 );
                    Error( monitor, $"'{type:N}.{m.Name}' carries [{name}] but is not public: an engine attribute decorates a type or a public member." );
                }
            }
        }
    }

    static string GetMemberName( ICachedType declaringType, CachedMember m )
    {
        if( m is not CachedMethodBase method ) return $"{declaringType.Name}.{m.Name}";
        var parameters = method.ParameterInfos;
        return parameters.Length == 0
                ? $"{declaringType.Name}.{m.Name}()"
                : $"{declaringType.Name}.{m.Name}( {string.Join( ", ", parameters.Select( p => p.ParameterInfo.ParameterType.Name ) )} )";
    }

    static bool HasEngineAttribute( ICachedItem item )
    {
        foreach( var a in item.AttributesData )
        {
            if( typeof( EngineAttribute ).IsAssignableFrom( a.AttributeType ) ) return true;
        }
        return false;
    }

    static bool HasReaDI( ICachedItem item )
    {
        foreach( var a in item.AttributesData )
        {
            if( a.AttributeType == typeof( ReaDIAttribute ) ) return true;
        }
        return false;
    }

    void AddItemHandlers( IActivityMonitor monitor, ICachedItem item, ICachedType decoratedType, string itemName, ImmutableArray<ICachedType> inheritors )
    {
        if( !HasEngineAttribute( item ) ) return;
        if( !item.TryGetAllAttributes( monitor, out var attributes ) )
        {
            _success = false;
            return;
        }
        // The attributes are in their declaration order: a parent is before its children.
        foreach( var impl in attributes.OfType<EngineAttributeImpl>() )
        {
            var c = GetClass( monitor, impl.GetType(), isHostHandler: false );
            if( c != null )
            {
                _handlers.Add( new Handler( impl, c, decoratedType, _handlers.Count, $"{impl.AttributeName}[{itemName}]", inheritors ) );
            }
        }
    }

    HandlerClass? GetClass( IActivityMonitor monitor, Type type, bool isHostHandler )
    {
        if( _classes.TryGetValue( type, out var c ) ) return c;
        var cached = _typeCache.Get( type );
        if( HasReaDI( cached ) )
        {
            c = AnalyzeClass( monitor, cached );
        }
        else if( isHostHandler )
        {
            Error( monitor, $"The handler '{type:N}' is not a [ReaDI] class." );
        }
        else if( _debugMode )
        {
            // The class is not a ReaDI actor: a [ReaDI] method in it can only be a forgotten [ReaDI] on the class.
            foreach( var m in type.GetMethods( BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static ) )
            {
                if( m.IsDefined( typeof( ReaDIAttribute ), false ) )
                {
                    Error( monitor, $"Method '{type:N}.{m.Name}' carries [ReaDI] but its class doesn't: it is never called." );
                }
            }
        }
        _classes.Add( type, c );
        return c;
    }

    HandlerClass? AnalyzeClass( IActivityMonitor monitor, ICachedType type )
    {
        var name = type.Name;
        if( name.EndsWith( "AttributeImpl", StringComparison.Ordinal ) && name.Length > 13 ) name = name.Substring( 0, name.Length - 13 );
        var c = new HandlerClass( type.Type, name );
        bool success = true;
        // The public methods, instance or static, the inherited ones too.
        foreach( var m in type.Members.OfType<CachedMethod>() )
        {
            if( HasReaDI( m ) )
            {
                var a = AnalyzeAction( monitor, c, m );
                if( a != null ) c.Actions.Add( a );
                else success = false;
            }
            else
            {
                // Only the library creates a marker with a value: a method that takes one is meant to be an action.
                foreach( var p in m.ParameterInfos )
                {
                    var t = p.ParameterInfo.ParameterType;
                    if( t.IsByRef ) t = t.GetElementType()!;
                    if( TypeKinds.TryGetMarker( t, out _, out _ ) )
                    {
                        monitor.Error( $"Method '{type.Type:N}.{m.Name}' takes a '{t:C}' but doesn't carry [ReaDI]." );
                        success = false;
                        break;
                    }
                }
            }
        }
        if( _debugMode )
        {
            foreach( var m in type.Type.GetMethods( BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static ) )
            {
                if( m.IsDefined( typeof( ReaDIAttribute ), false ) )
                {
                    monitor.Error( $"Method '{type.Type:N}.{m.Name}' carries [ReaDI] but is not public: it is never called." );
                    success = false;
                }
            }
        }
        if( success && c.Actions.Count == 0 )
        {
            monitor.Error( $"The [ReaDI] class '{type.Type:N}' has no [ReaDI] method." );
            success = false;
        }
        if( !success )
        {
            _success = false;
            return null;
        }
        return c;
    }

    #endregion

    #region Scopes

    /// <summary>
    /// Gets the scope type of a type, or null when the type is not a scope type. An invalid declaration is logged once.
    /// </summary>
    public ScopeType? GetScope( IActivityMonitor monitor, Type t )
    {
        if( _scopes.TryGetValue( t, out var s ) ) return s;
        var parents = TypeKinds.GetDeclaredParents( t );
        if( parents.Count == 0 )
        {
            _scopes.Add( t, null );
            return null;
        }
        // Guards against a type under itself.
        _scopes.Add( t, null );
        if( parents.Count > 1 )
        {
            Error( monitor, $"The scope type '{t:N}' declares {parents.Count} parents ('{parents.Select( p => p.Name ).Concatenate( "', '" )}'): a scope type has one parent." );
            return null;
        }
        var parent = GetScope( monitor, parents[0] );
        if( parent == null )
        {
            Error( monitor, $"The parent '{parents[0]:N}' of the scope type '{t:N}' doesn't lead to the root scope '{_rootType:N}' (a scope type has one parent and can't be under itself)." );
            return null;
        }
        s = new ScopeType( t, parent );
        _scopes[t] = s;
        return s;
    }

    #endregion

    #region Actions

    ActionDef? AnalyzeAction( IActivityMonitor monitor, HandlerClass c, CachedMethod m )
    {
        var mi = m.MethodInfo;
        List<string>? errors = null;
        void Fail( string message ) => (errors ??= new List<string>()).Add( message );

        if( mi.IsGenericMethodDefinition ) Fail( "it is generic" );

        var parameters = ImmutableArray.CreateBuilder<ParamDef>();
        bool hasMonitor = false;
        bool hasMarker = false;
        MarkerKind markerKind = default;
        ScopeType? markerScope = null;
        Type? closedProduct = null;
        var bareScopes = new List<ScopeType>();
        foreach( var p in m.ParameterInfos )
        {
            var pi = p.ParameterInfo;
            var t = pi.ParameterType;
            if( t.IsByRef )
            {
                if( !pi.IsIn ) Fail( $"its parameter '{pi.Name}' is 'ref' or 'out'" );
                t = t.GetElementType()!;
            }
            if( t == typeof( IActivityMonitor ) )
            {
                if( hasMonitor ) Fail( "it takes two IActivityMonitor" );
                hasMonitor = true;
                parameters.Add( new ParamDef( ParamKind.Monitor, t, t ) );
                continue;
            }
            if( TypeKinds.TryGetMarker( t, out var kind, out var arg ) )
            {
                if( arg == typeof( ResPackage ) )
                {
                    // The package of the action, after its content.
                    if( kind != MarkerKind.Ending )
                    {
                        Fail( $"its parameter '{pi.Name}': there is no {kind}<ResPackage> (an action that takes its ResPackage is called before the packages that its package contains, one that takes its Ending<ResPackage> is called after them)" );
                    }
                    parameters.Add( new ParamDef( ParamKind.PackageEnding, arg, t ) );
                    continue;
                }
                var argScope = GetScope( monitor, arg );
                if( argScope != null )
                {
                    if( hasMarker ) Fail( "it takes two markers of a scope" );
                    hasMarker = true;
                    markerKind = kind;
                    markerScope = argScope;
                    parameters.Add( new ParamDef( ParamKind.Marker, arg, t ) );
                }
                else if( kind == MarkerKind.Closed )
                {
                    if( closedProduct != null ) Fail( "it takes two Closed<T> of a product" );
                    if( !IsProductType( arg, out var reason ) ) Fail( $"its parameter '{pi.Name}': {reason}" );
                    closedProduct = arg;
                    parameters.Add( new ParamDef( ParamKind.ClosedProduct, arg, t ) );
                }
                else
                {
                    Fail( $"its parameter '{pi.Name}': '{arg.Name}' is not a scope type" );
                }
                continue;
            }
            var scope = GetScope( monitor, t );
            if( scope != null )
            {
                bareScopes.Add( scope );
                parameters.Add( new ParamDef( ParamKind.Scope, t, t ) );
                continue;
            }
            if( t == typeof( ResPackage ) )
            {
                // The package of the action, before its content. It is not a product: no action returns it, it is
                // found in the resource space from the decorated type of the handler object.
                parameters.Add( new ParamDef( ParamKind.Package, t, t, pi.HasDefaultValue ) );
                continue;
            }
            if( !IsProductType( t, out var whyNot ) ) Fail( $"its parameter '{pi.Name}': {whyNot}" );
            bool optional = pi.HasDefaultValue;
            if( optional && pi.DefaultValue != null ) Fail( $"its parameter '{pi.Name}': the default value of an optional product is null" );
            parameters.Add( new ParamDef( ParamKind.Product, t, t, optional ) );
        }
        int packageCount = parameters.Count( p => p.Kind is ParamKind.Package or ParamKind.PackageEnding );
        foreach( var g in parameters.Where( p => p.Kind is not (ParamKind.Package or ParamKind.PackageEnding) )
                                    .GroupBy( p => p.ParameterType )
                                    .Where( g => g.Count() > 1 ) )
        {
            Fail( $"it takes two '{g.Key.Name}'" );
        }
        if( packageCount > 0 )
        {
            if( packageCount > 1 ) Fail( "it takes its package more than once (its ResPackage or its Ending<ResPackage>)" );
            if( mi.IsStatic )
            {
                Fail( "it is static and takes its ResPackage: a static action has no package" );
            }
            else if( !typeof( EngineAttributeImpl ).IsAssignableFrom( c.Type ) )
            {
                Fail( $"it takes its ResPackage but '{c.Type.Name}' is not the implementation of an engine attribute: it decorates no type" );
            }
        }
        if( closedProduct != null && parameters.Any( p => p.Kind == ParamKind.Product && p.Type == closedProduct ) )
        {
            Fail( $"it takes '{closedProduct.Name}' and its Closed<{closedProduct.Name}>" );
        }

        // Its scope and its step.
        ScopeType? actionScope = null;
        Step step = Step.Main;
        if( hasMarker )
        {
            Throw.DebugAssert( markerScope != null );
            actionScope = markerScope;
            step = markerKind switch
            {
                MarkerKind.Starting => Step.Starting,
                MarkerKind.Ending => Step.Ending,
                MarkerKind.OnError => Step.OnError,
                _ => Step.Closed
            };
            foreach( var b in bareScopes )
            {
                if( b == markerScope )
                {
                    Fail( $"it takes '{markerKind}<{b}>' and '{b}': where it is called can't be determined (the marker says one step, the scope another)" );
                }
                else if( !b.IsSelfOrAncestorOf( markerScope ) )
                {
                    Fail( $"'{b}' is not an outer scope of '{markerScope}'" );
                }
            }
        }
        else if( bareScopes.Count == 0 )
        {
            Fail( "it names no scope: it must take a scope or the marker of a scope" );
        }
        else
        {
            actionScope = bareScopes.MaxBy( s => s.Depth )!;
            foreach( var b in bareScopes )
            {
                if( !b.IsSelfOrAncestorOf( actionScope ) ) Fail( $"'{b}' is not an outer scope of '{actionScope}'" );
            }
        }
        if( step == Step.OnError && parameters.Any( p => p.Kind == ParamKind.Product && !p.Optional ) )
        {
            Fail( "an OnError<T> action takes optional products only (a product may not exist when something failed)" );
        }
        if( step == Step.OnError && closedProduct != null )
        {
            Fail( "an OnError<T> action can't close a product" );
        }
        if( step == Step.OnError && packageCount > 0 )
        {
            Fail( "an OnError<T> action can't take its ResPackage" );
        }

        // What it returns.
        var returnType = mi.ReturnType;
        Type? asyncResultType = null;
        if( m.IsAsynchronous )
        {
            asyncResultType = m.GetAsynchronousReturnedType()!.Type;
            returnType = asyncResultType;
        }
        else if( returnType == typeof( void ) && mi.IsDefined( typeof( AsyncStateMachineAttribute ), false ) )
        {
            Fail( "it is 'async void': it can't be awaited (return a Task)" );
        }
        Type? productType = null;
        ScopeType? openedScope = null;
        if( returnType != typeof( void ) )
        {
            var itemType = TypeKinds.GetEnumerableItemType( returnType );
            var itemScope = itemType != null ? GetScope( monitor, itemType ) : null;
            if( itemScope != null )
            {
                if( actionScope != null && itemScope.Parent != actionScope )
                {
                    Fail( $"it opens '{itemScope}' whose parent is '{itemScope.Parent}', not '{actionScope}'" );
                }
                if( step != Step.Main && step != Step.Starting )
                {
                    Fail( $"it opens '{itemScope}': an opener is a main or a Starting<T> action" );
                }
                if( closedProduct != null ) Fail( "an opener can't close a product" );
                if( packageCount > 0 ) Fail( "an opener can't take its ResPackage" );
                openedScope = itemScope;
            }
            else if( returnType == typeof( ResPackage ) )
            {
                Fail( "it returns a 'ResPackage': a package is found in its resource space, it is not a product" );
            }
            else if( GetScope( monitor, returnType ) != null )
            {
                Fail( $"it returns a '{returnType.Name}': an opener returns a collection of scope instances" );
            }
            else
            {
                if( !IsProductType( returnType, out var whyNot ) ) Fail( $"it returns a '{returnType:C}': {whyNot}" );
                if( step == Step.Closed || step == Step.OnError ) Fail( $"a {markerKind}<{actionScope}> action returns nothing" );
                productType = returnType;
            }
        }
        if( errors != null || actionScope == null )
        {
            using( monitor.OpenError( $"Invalid [ReaDI] action '{c.Type:N}.{m.Name}':" ) )
            {
                foreach( var e in errors! ) monitor.Error( $"{e}." );
            }
            return null;
        }
        return new ActionDef( c, m, actionScope, step, parameters.ToImmutable(), productType, openedScope, closedProduct, asyncResultType );
    }

    static bool IsProductType( Type t, out string reason )
    {
        reason = "";
        if( t.IsValueType ) reason = $"'{t.Name}' is a value type";
        else if( t == typeof( object ) ) reason = "'object' can't be a product";
        else if( t.IsGenericParameter ) reason = $"'{t.Name}' is a generic parameter";
        else if( TypeKinds.IsRuntimeType( t ) ) reason = $"'{t.Name}' is a type of the .NET runtime (a product is a type made for it)";
        return reason.Length == 0;
    }

    #endregion

    #region Products

    /// <summary>
    /// The checks across the actions, on their signatures.
    /// </summary>
    void CheckProducts( IActivityMonitor monitor )
    {
        var actions = _classes.Values.Where( c => c != null ).SelectMany( c => c!.Actions ).ToList();
        // A product type can be returned in several scope types when none of them is inside another one: from a
        // scope instance, at most one product of a type is visible.
        foreach( var byType in actions.Where( a => a.ProductType != null ).GroupBy( a => a.ProductType! ) )
        {
            var infos = new List<ProductInfo>();
            foreach( var byScope in byType.GroupBy( a => a.Scope ).OrderBy( g => g.Key.Depth ) )
            {
                var info = new ProductInfo( byType.Key, byScope.Key );
                info.Producers.AddRange( byScope );
                infos.Add( info );
            }
            foreach( var outer in infos )
            {
                foreach( var inner in infos )
                {
                    if( outer != inner && outer.Scope.IsSelfOrAncestorOf( inner.Scope ) )
                    {
                        Error( monitor, $"The product '{byType.Key:N}' is returned in the scope '{outer.Scope}' (by {DescribeActions( outer.Producers )}) and in its inner scope '{inner.Scope}' (by {DescribeActions( inner.Producers )}): two '{byType.Key.Name}' would be visible from a '{inner.Scope}'. A product type can be returned in several scope types only when none of them is inside another one." );
                    }
                }
            }
            _products.Add( byType.Key, infos );
        }
        if( !_success ) return;
        foreach( var a in actions )
        {
            foreach( var p in a.Parameters )
            {
                if( p.Kind != ParamKind.Product && p.Kind != ParamKind.ClosedProduct ) continue;
                // When no action returns it, the scope instance says what is missing.
                if( !_products.TryGetValue( p.Type, out var infos ) ) continue;
                if( p.Kind == ParamKind.ClosedProduct )
                {
                    var info = infos.FirstOrDefault( i => i.Scope == a.Scope );
                    if( info == null )
                    {
                        Error( monitor, $"Action '{a}' closes '{p.Type.Name}' in the scope '{a.Scope}' but '{p.Type.Name}' is a product of {DescribeScopes( infos )}: a product is closed in its scope." );
                    }
                    else
                    {
                        info.Closers.Add( a );
                    }
                }
                else
                {
                    // At most one of them is visible from the scope of the action.
                    var info = infos.FirstOrDefault( i => i.Scope.IsSelfOrAncestorOf( a.Scope ) );
                    if( info == null )
                    {
                        Error( monitor, $"Action '{a}' of the scope '{a.Scope}' takes '{p.Type.Name}' that is a product of {DescribeScopes( infos )}: a product is visible in its scope and in its inner scopes only." );
                    }
                    else if( info.Scope != a.Scope )
                    {
                        info.HasInnerContributor = true;
                    }
                }
            }
        }
        // The closing of a builder that has contributors in the child scopes waits for them.
        foreach( var p in _products.Values.SelectMany( infos => infos ).Where( p => p.HasInnerContributor ) )
        {
            foreach( var closer in p.Closers )
            {
                if( closer.Step == Step.Main )
                {
                    closer.Step = Step.AfterChildren;
                }
                else if( closer.Step == Step.Starting )
                {
                    Error( monitor, $"Action '{closer}' closes '{p.Type.Name}' in a Starting<{closer.Scope}> step while actions of inner scopes take '{p.Type.Name}'." );
                }
            }
        }

        static string DescribeActions( List<ActionDef> actions ) => actions.Select( a => $"'{a}'" ).Concatenate( " and " );

        static string DescribeScopes( List<ProductInfo> infos ) => infos.Select( i => $"'{i.Scope}'" ).Concatenate( " and " );
    }

    #endregion
}
