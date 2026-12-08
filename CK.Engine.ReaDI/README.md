# CK.Engine.ReaDI

An engine is made of many independent pieces (the engines of the packages), and each one has work to do at the right
time: when the type system is locked, when the packages of a TypeScript target are sorted, when the code of an App is
complete. Dependency injection says how an object is obtained, not when it can act. Without an answer, each engine
ends with one long method that calls everybody in turn, and with polling ("retry until the other one is done").

This library calls the methods instead. A method declares what it needs by its parameters and is called when it is
available: there is no orchestration code, only **actions** and what they return for the other actions.

```csharp
[ReaDI]
public sealed class PocoHandler
{
    [ReaDI]
    public PocoTypeSystemBuilder Start( AppGenContext app ) => new PocoTypeSystemBuilder();

    // Called when every action of the App that takes the builder has been called.
    [ReaDI]
    public PocoTypeSystem Lock( IActivityMonitor monitor, AppGenContext app, Closed<PocoTypeSystemBuilder> b ) => b.Value.Lock( monitor );
}
```

The tests of this project are a "fake world" that mimics the CKomposable space (an AppContext, its Apps, their parties,
their TypeScript and gRPC targets): [FakeWorld](../Tests/CK.Engine.ReaDI.Tests/FakeWorld) is the best place to see everything
below at work, and `FakeWorldTests` asserts the resulting sequence of calls. Each of its folders mimics a package:
`Models` holds what the packages declare (their engine attributes and the types they decorate), `Engines` holds
their engine side (the scopes, the handlers and what they return).

## The four words

| Word | What it is |
|---|---|
| Scope | A level of the run, with one instance per thing of that level (the AppContext, an App, a TypeScript target). |
| Handler | An object whose `[ReaDI]` methods are called. |
| Action | A `[ReaDI]` method of a handler. |
| Product | What an action returns for the other actions. |

## ReaDIEngine

`ReaDIEngine` is created with the `GlobalTypeCache`
([CK.TypeCache](https://github.com/signature-opensource/CK-ResourceSpace/blob/stable/CK.TypeCache/README.md)), the
instance of the root scope, the handlers of the host and the types of the run. `ReaDIEngine.RunAsync` runs the root
scope and returns false when an error has been logged. `ReaDIEngine.Calls` gives the calls of the last run, one line
per scope instance and per call.

## The handlers

`[ReaDI]` is `CK.Core.ReaDIAttribute`
([CK.Abstractions](https://github.com/signature-opensource/CK-Abstractions/blob/stable/CK.Abstractions/README.md)).
A handler is an object whose class carries it:

- the handlers of the host: plain objects given to the `ReaDIEngine`, each one exists once;
- the implementations of the engine attributes (`EngineAttributeImpl`) that decorate the types of the run and their
  public members, and the public members of their base classes and interfaces: one handler object per decorated type
  or member (a member is decorated in the type that declares it). A child implementation
  (`ChildEngineAttributeImpl<TItem, TAttr, TParent>`) is a handler like the others.

A class without `[ReaDI]` is not analyzed.

## The scopes

A scope type implements `IReaDIScope<TParent>`: it declares its parent. A scope type has one parent and can't be under
itself. The host gives the root instance only.

**An opener** gives the instances of a scope type: it is an action of the parent scope whose return type is a
collection of the scope type (an `IEnumerable<T>`, an array, an `ImmutableArray<T>`). It is called when the main step
of its scope is done, and its instances run one after the other.

```csharp
[ReaDI]
public ImmutableArray<AppGenContext> OpenApps( GenContext gen ) => gen.Apps;
```

A scope instance answers `IReaDIScope.Contains`: the implementation of an engine attribute is called in a scope
instance only when the instance, and its outer instances, contain the type that it decorates. For a member, it is the
type that declares it or a type of the run that inherits the member (from a base class or an interface): a handler
method of a base class applies in the Apps of the classes that specialize it, once per App. A handler of the host is
called everywhere.

## An action

An action is a public method that carries `[ReaDI]`, instance or static. It designates its scope and its step by its
parameters:

- a marker of a scope (`Starting<T>`, `Ending<T>`, `OnError<T>`, `Closed<T>`; at most one);
- otherwise the innermost of its scope parameters: the main step of that scope.

Its other parameters are the `IActivityMonitor`, the outer scopes of its scope, products, the `Closed<T>` of a
product, and its package (see "The package of an action"). A product parameter with a `null` default value is
optional.

Every action is called in each instance of its scope where it applies. There, an instance action is called once per
handler object, a static action once.

A method without `[ReaDI]` is never called. A method that takes a marker without `[ReaDI]` is an error.

## The steps of a scope instance

1. its `Starting<T>` actions;
2. its main actions;
3. its child scopes: each opener is called, then its instances run;
4. the closings of the products that have contributors in the child scopes;
5. its `Ending<T>` actions;
6. its `Closed<T>` action (one per scope instance, it returns nothing).

On failure, the `OnError<T>` actions replace 5 and 6.

## The products

- The type of a product is the declared return type of its action (inside its task when it is asynchronous): a class
  or an interface made for it, never a type of the .NET runtime.
- The match is exact, there is no assignability. To offer an abstraction too, an action takes the product and returns
  it as the abstraction.
- A product is visible in the following steps of its scope instance and in its inner scopes only.
- A product type can be returned in several scope types when none of them is inside another one (the TypeScript
  targets and the gRPC targets of the fake world each return their `ResSpaceData`): from a scope instance, at most
  one product of a type is visible.
- In one scope instance, a product is returned once.
- A required product that nothing returns in a scope instance is an error of that instance, found before any of its
  calls. An optional product is `null`.
- An action that returns `null` has failed.

## Closed&lt;T&gt; on a product

A product can receive contributions (a builder): every action that takes it is a contributor. The action that takes
its `Closed<T>` is called once every contributor has been called, and what it returns, if anything, is the finished
product. A contributor can be in an inner scope: the closing then waits for the child scopes (step 4).

## The package of an action

The implementation of an engine attribute can take the package of its decorated type (for a member: of the type that
declares it): its `ResPackage` in the `ResSpaceData`
([CK.ResourceSpace](https://github.com/signature-opensource/CK-ResourceSpace/blob/stable/CK.ResourceSpace/README.md))
that is visible from the scope instance. The action waits for the space like for a product, and the space gives the
order of its calls:

- an action that takes its `ResPackage` is called before the packages that its package contains;
- an action that takes its `Ending<ResPackage>` is called after them.

```csharp
[ReaDI]
public void GenerateCode( IActivityMonitor monitor, TypeScriptGenContext target, ResPackage package, TypeScriptRoot code )

[ReaDI]
public void ExportContent( TypeScriptGenContext target, Ending<ResPackage> package, TypeScriptRoot code )
```

A package is not a product: no action returns it. When the decorated type is not a package of the space, the action
fails (its method is not called). With an optional parameter (`ResPackage? package = null`), the action is called
with `null` instead, outside the order of the space. When the space comes from an outer scope instance, a missing
package is found when the scope instance opens, before any call in it.

An action that only takes the `ResSpaceData` waits for it like for any product: the space doesn't order it.

A static action, a handler of the host, an opener and an `OnError<T>` action can't take a package.

## The order of the calls

In a step, the next action called is the first one whose needs are satisfied:

1. what it needs: its products are returned, the contributors of the product that it closes have been called;
2. the order of a resource space: an action that takes its package is called at the place of its package in the
   space, whatever the class of its handler. A package has two places, with the packages that it contains between
   them: `ResPackage.Resources` for its `ResPackage`, `ResPackage.AfterResources` for its `Ending<ResPackage>`;
3. the default order, that only makes the run deterministic: the handlers of the host as given, then the
   implementations by the name of their decorated type, then by their member; then the method name.

The calls are never parallel. The `OnError<T>` actions are called in the reverse order.

## The failures

An action fails when it logs an error, when it throws, when it returns `null` instead of a product, or when it takes
the package of a type that is not a package of the space. In the step of the failure, the actions that depend on the
failed one are not called and the others are. Then the next steps don't run, the child scopes are not opened, and the
`OnError<T>` actions are called (they take optional products only). A failed instance fails its parent: the next
instances are not started. A failure in the `Ending<T>` or `Closed<T>` step is not followed by `OnError<T>`.

## The checks

- Before any call of the run, what depends on the signatures: an invalid action, an invalid scope type, a product
  type returned in a scope type and in one of its inner scope types, an action that takes a product of an inner
  scope, an engine attribute on a member that is not public (it would never be handled).
- When a scope instance opens, before any call in it, what depends on who applies: a product returned twice, a scope
  type opened twice, a required product that is missing, a cycle, an action that takes a product made in a later step.

`ReaDIEngine.DebugMode` adds the checks that cost a scan: a non public method that carries `[ReaDI]`, a `[ReaDI]`
method in a class that doesn't carry it.

## The asynchronous actions

An action can return a `Task`, a `ValueTask`, a `Task<T>` or a `ValueTask<T>`: it is awaited before the next call.
An `async void` method is an error.
