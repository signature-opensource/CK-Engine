using CK.TypeCache;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace CK.Engine.ReaDI;

/// <summary>
/// The steps of a scope instance, in their order. <see cref="OnError"/> replaces <see cref="Ending"/>
/// and <see cref="Closed"/> on failure.
/// </summary>
enum Step
{
    Starting,
    Main,
    /// <summary>
    /// The closing of a builder that has contributors in the child scopes.
    /// </summary>
    AfterChildren,
    Ending,
    Closed,
    OnError
}

enum ParamKind
{
    Monitor,
    /// <summary>A scope instance: the scope of the action or one of its outer scopes.</summary>
    Scope,
    /// <summary>The marker of the scope of the action: Starting, Ending, OnError or Closed.</summary>
    Marker,
    Product,
    /// <summary>The Closed&lt;B&gt; of a builder.</summary>
    ClosedProduct,
    /// <summary>
    /// The ResPackage of the decorated type of the handler object: the action is called in the order of the
    /// resource space, before the packages that its package contains.
    /// </summary>
    Package,
    /// <summary>
    /// The Ending&lt;ResPackage&gt;: the action is called after the packages that its package contains.
    /// </summary>
    PackageEnding
}

readonly struct ParamDef
{
    public ParamDef( ParamKind kind, Type type, Type parameterType, bool optional = false )
    {
        Kind = kind;
        Type = type;
        ParameterType = parameterType;
        Optional = optional;
    }

    public ParamKind Kind { get; }

    /// <summary>
    /// The scope type (Scope, Marker) or the product type (Product, ClosedProduct).
    /// </summary>
    public Type Type { get; }

    /// <summary>
    /// The type of the parameter: the closed marker type for Marker and ClosedProduct.
    /// </summary>
    public Type ParameterType { get; }

    /// <summary>
    /// A product parameter, or the ResPackage, with a null default value.
    /// </summary>
    public bool Optional { get; }
}

sealed class ScopeType
{
    public ScopeType( Type type, ScopeType? parent )
    {
        Type = type;
        Parent = parent;
        Depth = parent == null ? 0 : parent.Depth + 1;
    }

    public Type Type { get; }

    public ScopeType? Parent { get; }

    public int Depth { get; }

    public bool IsSelfOrAncestorOf( ScopeType other )
    {
        for( ScopeType? s = other; s != null; s = s.Parent )
        {
            if( s == this ) return true;
        }
        return false;
    }

    public override string ToString() => Type.Name;
}

/// <summary>
/// The class of a handler: a class that carries [ReaDI], with its actions.
/// </summary>
sealed class HandlerClass
{
    public HandlerClass( Type type, string displayName )
    {
        Type = type;
        DisplayName = displayName;
        Actions = new List<ActionDef>();
    }

    public Type Type { get; }

    public string DisplayName { get; }

    public List<ActionDef> Actions { get; }
}

/// <summary>
/// A [ReaDI] method.
/// </summary>
sealed class ActionDef
{
    public ActionDef( HandlerClass handlerClass,
                      CachedMethod method,
                      ScopeType scope,
                      Step step,
                      ImmutableArray<ParamDef> parameters,
                      Type? productType,
                      ScopeType? openedScope,
                      Type? closedProduct,
                      Type? asyncResultType )
    {
        Class = handlerClass;
        Method = method;
        Scope = scope;
        Step = step;
        Parameters = parameters;
        ProductType = productType;
        OpenedScope = openedScope;
        ClosedProduct = closedProduct;
        IsAsync = method.IsAsynchronous;
        AsyncResultType = asyncResultType;
        foreach( var p in parameters )
        {
            if( p.Kind == ParamKind.Package ) TakesPackage = true;
            else if( p.Kind == ParamKind.PackageEnding ) TakesPackage = AfterPackageContent = true;
        }
        var b = new System.Text.StringBuilder();
        foreach( var p in method.ParameterInfos ) b.Append( p.ParameterInfo.ParameterType.ToString() ).Append( ',' );
        Signature = b.ToString();
    }

    public HandlerClass Class { get; }

    public CachedMethod Method { get; }

    public bool IsStatic => Method.IsStatic;

    public ScopeType Scope { get; }

    /// <summary>
    /// The step of the action. The closing of a builder that has contributors in the child scopes
    /// is moved from <see cref="Step.Main"/> to <see cref="Step.AfterChildren"/> by the plan.
    /// </summary>
    public Step Step { get; set; }

    public ImmutableArray<ParamDef> Parameters { get; }

    /// <summary>
    /// The type of the product that the action returns, if any.
    /// </summary>
    public Type? ProductType { get; }

    /// <summary>
    /// The scope type whose instances the action returns: the action is an opener.
    /// </summary>
    public ScopeType? OpenedScope { get; }

    /// <summary>
    /// The builder type B of the Closed&lt;B&gt; parameter of the action, if any.
    /// </summary>
    public Type? ClosedProduct { get; }

    /// <summary>
    /// The action takes its package (its ResPackage or its Ending&lt;ResPackage&gt;): the resource space gives
    /// the order of its calls.
    /// </summary>
    public bool TakesPackage { get; }

    /// <summary>
    /// The action takes the Ending&lt;ResPackage&gt; of its package: it is called after the packages that its
    /// package contains (otherwise before them).
    /// </summary>
    public bool AfterPackageContent { get; }

    public bool IsAsync { get; }

    /// <summary>
    /// For an asynchronous action, the type inside its task (void for a Task or a ValueTask).
    /// </summary>
    public Type? AsyncResultType { get; }

    /// <summary>
    /// The parameter types, to order the overloads.
    /// </summary>
    public string Signature { get; }

    public bool Takes( Type productType )
    {
        foreach( var p in Parameters )
        {
            if( p.Kind == ParamKind.Product && p.Type == productType ) return true;
        }
        return false;
    }

    public override string ToString() => $"{Class.Type.Name}.{Method.Name}";
}

/// <summary>
/// An object whose [ReaDI] methods are called: a handler of the host, or the implementation of an engine
/// attribute on one decorated item.
/// </summary>
sealed class Handler
{
    public Handler( object instance,
                    HandlerClass handlerClass,
                    ICachedType? decoratedType,
                    int index,
                    string name,
                    ImmutableArray<ICachedType> inheritors = default )
    {
        Instance = instance;
        Class = handlerClass;
        DecoratedType = decoratedType;
        Index = index;
        Name = name;
        Inheritors = inheritors.IsDefault ? ImmutableArray<ICachedType>.Empty : inheritors;
    }

    public object Instance { get; }

    public HandlerClass Class { get; }

    /// <summary>
    /// The decorated type (for a member: the type that declares it). Null for a handler of the host.
    /// </summary>
    public ICachedType? DecoratedType { get; }

    /// <summary>
    /// For a member: the types of the run that inherit it from its <see cref="DecoratedType"/> (a base class or an
    /// interface). The handler applies where its decorated type or one of them applies.
    /// </summary>
    public ImmutableArray<ICachedType> Inheritors { get; }

    /// <summary>
    /// The position of the handler in the default order.
    /// </summary>
    public int Index { get; }

    public string Name { get; }

    public override string ToString() => Name;
}

/// <summary>
/// A product type in one of the scope types where actions return it. A product type can be returned in several
/// scope types when none of them is inside another one.
/// </summary>
sealed class ProductInfo
{
    public ProductInfo( Type type, ScopeType scope )
    {
        Type = type;
        Scope = scope;
        Producers = new List<ActionDef>();
        Closers = new List<ActionDef>();
    }

    public Type Type { get; }

    /// <summary>
    /// The scope type of the actions that return the product.
    /// </summary>
    public ScopeType Scope { get; }

    public List<ActionDef> Producers { get; }

    /// <summary>
    /// The actions of the scope that take the Closed&lt;B&gt; of this product.
    /// </summary>
    public List<ActionDef> Closers { get; }

    /// <summary>
    /// An action of an inner scope type takes this product: its closing waits for the child scopes.
    /// </summary>
    public bool HasInnerContributor { get; set; }
}
