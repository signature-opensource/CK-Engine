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

The tests of this project are a "fake world" that mimics the CKomposable space (an AppContext, its Apps, their parties
and TypeScript targets): [FakeWorld](../Tests/CK.Engine.ReaDI.Tests/FakeWorld) is the best place to see everything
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
  public members: one handler object per decorated type or member. A child implementation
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
instance only when the instance, and its outer instances, contain the type that it decorates (for a member: the type
that declares it). A handler of the host is called everywhere.

## An action

An action is a public method that carries `[ReaDI]`, instance or static. It designates its scope and its step by its
parameters:

- a marker of a scope (`Starting<T>`, `Ending<T>`, `OnError<T>`, `Closed<T>`; at most one);
- otherwise the innermost of its scope parameters: the main step of that scope.

Its other parameters are the `IActivityMonitor`, the outer scopes of its scope, products, and the `Closed<T>` of a
product. A product parameter with a `null` default value is optional.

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
- A product type belongs to one scope type. A product is visible in the following steps of its scope instance and in
  its inner scopes only.
- In one scope instance, a product is returned once.
- A required product that nothing returns in a scope instance is an error of that instance, found before any of its
  calls. An optional product is `null`.
- An action that returns `null` has failed.

## Closed&lt;T&gt; on a product

A product can receive contributions (a builder): every action that takes it is a contributor. The action that takes
its `Closed<T>` is called once every contributor has been called, and what it returns, if anything, is the finished
product. A contributor can be in an inner scope: the closing then waits for the child scopes (step 4).

## The order of the calls

In a step, the next action called is the first one whose needs are satisfied:

1. what it needs: its products are returned, the contributors of the product that it closes have been called;
2. the order of a resource space: an action that takes a `ResSpaceData`
   ([CK.ResourceSpace](https://github.com/signature-opensource/CK-ResourceSpace/blob/stable/CK.ResourceSpace/README.md))
   is called in the order of its packages, among the handler objects whose decorated type is a package of that space.
   A package is called before the packages that it contains (its "head" in the space), like the main actions of a
   scope instance are called before its child scopes;
3. the default order, that only makes the run deterministic: the handlers of the host as given, then the
   implementations by the name of their decorated type, then by their member; then the method name.

The calls are never parallel. The `OnError<T>` actions are called in the reverse order.

## The failures

An action fails when it logs an error, when it throws, or when it returns `null` instead of a product. In the step of
the failure, the actions that depend on the failed one are not called and the others are. Then the next steps don't
run, the child scopes are not opened, and the `OnError<T>` actions are called (they take optional products only). A
failed instance fails its parent: the next instances are not started. A failure in the `Ending<T>` or `Closed<T>` step
is not followed by `OnError<T>`.

## The checks

- Before any call of the run, what depends on the signatures: an invalid action, an invalid scope type, a product
  type returned by actions of different scope types, an action that takes a product of an inner scope.
- When a scope instance opens, before any call in it, what depends on who applies: a product returned twice, a scope
  type opened twice, a required product that is missing, a cycle, an action that takes a product made in a later step.

`ReaDIEngine.DebugMode` adds the checks that cost a scan: a non public method that carries `[ReaDI]`, a `[ReaDI]`
method in a class that doesn't carry it.

## The asynchronous actions

An action can return a `Task`, a `ValueTask`, a `Task<T>` or a `ValueTask<T>`: it is awaited before the next call.
An `async void` method is an error.
