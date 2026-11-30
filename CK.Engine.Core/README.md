# CK.Engine.Core

The scopes and the core actions of the CKomposable engine run. The run is a
[CK.Engine.ReaDI](../CK.Engine.ReaDI/README.md) run: the engines of the packages are handlers whose actions take the
scopes defined here. This package lets them name these scopes without depending on the engine that runs them.

## The scopes

| Scope | What it is |
|---|---|
| `GenContext` | The root scope: the whole run. Its `GenContext.Apps` are its child scope instances. |
| `AppGenContext` | An App: a group of BinPaths that share the same types (`AppGenContext.Group`, a `BinPathTypeGroup` of [CK.TypeSet](../CK.TypeSet/README.md)), with its code workspace (`AppGenContext.Code`). It is an `IReaDIScope<GenContext>`: the implementation of an engine attribute is called in an App only when the App contains the type that it decorates. |

The first App is the unified one (`AppGenContext.IsUnified`); it is purely unified (`AppGenContext.IsUnifiedPure`)
when it is not a real application but only the group that covers the IPoco and the IRealObject of all the others.

## EngineCoreHandler

`EngineCoreHandler` is a handler of the host (the engine gives it to the run):

- `EngineCoreHandler.OpenApps` opens the Apps, the unified one first.
- `EngineCoreHandler.CreateCompiledConfiguration` returns the `CompiledConfigurationBuilder` of an App: the values
  burnt in its generated code, starting with the compiled values and locks of its BinPath configuration. An action
  that takes it adds values (`CompiledConfigurationBuilder.Add`); the engine closes it when it generates the map.

```csharp
[ReaDI]
public void Burn( IActivityMonitor monitor, AppGenContext app, CompiledConfigurationBuilder compiled )
```
