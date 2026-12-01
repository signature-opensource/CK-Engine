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

## The configuration

The engine creates the `GenContext` with the configuration of the AppContext (an `IConfiguration`: the `ckonf.json`
of its Builder as the Builder read it, `AppContextConfiguration.Configuration` of CK.Engine.Configuration), null
without one (a test, a `CKSetup.xml`). `GenContext.Configuration` is its root; `AppGenContext.Configuration` is the
section of an App: `"App"` for the single App of the AppContext, otherwise the item of `"Apps"` whose BinPath is the
App's (`AppContextConfiguration.FindAppSection`); a group that unifies several BinPaths has the one of the first; the
purely unified App has none.

A handler reads the configuration of a configurable type with `TryReadConfiguration<TModel>( monitor, configurable,
out model )`: the **Compile view** of its model (only its `[Compile]` values are read: `ConfigurationModelReader.TryReadCompileView`
of CK.ConfigurationModel; the build burns them too, so that the run's signature sees a change).

| Configurable type | Scope | Its section | Its presence |
|---|---|---|---|
| A singleton, `[ConfigurationSection( "Name" )]` | `AppGenContext` | `"Singletons:Name"` | no activation: enabled when the App contains it (its key can't be `false`) |
| A configurable real object, `[ConfigurableRealObject( "Name" )]` | `GenContext` | `"RealObjects:Name"` at the root | no activation: enabled when an App contains it (its key can't be `false`) |
| An AppContext aspect, `[AppContextAspect( "Name", activation )]` | `GenContext` | `"Aspects:Name"` at the root | the presence rule, when an App contains it |

- **The return contract:** `false` is an error (logged: an invalid value, an unknown key, a `false` key of a Required
  type, a type of another kind, a model that is not the type's); `true` with a null model is a disabled type (not in
  the scope, or its key says so); `true` with a model is an enabled type.
- **The presence rule** is the App builder's (`ConfigurableTypePresence` of CK.Engine.Configuration): an Optional type
  is enabled by its key (`true` or a section), a ByDefault or Required one unless its key is `false` (an error for a
  Required one). Without configuration, it applies to an empty one: the model has its defaults (null for an Optional
  aspect).
- **A configurable real object is its own model:** the model is an instance of its most specialized type in the run
  (the only leaf class of the unified group derived from the decorated one: `GenContext.TryGetRealObjects`, the rules of
  `ConfigurableRealObjects` of CK.Engine.Configuration), that the `TModel` must accept.
- **The model** of the other types is found by `ConfigurationOwner.TryGet`: the type itself when it is a configuration model (an
  `IConfigurationModel`, like the singleton `GlobalizationConfiguration`), otherwise the model parameter of its
  constructor: a type configured by its own decorated properties can't be read here. The options of
  an aspect are reserved keys of its section.
- **The other configurable types** (the features of the parties, their options) have their own place, with their own
  layers (the `"Defaults"` of a party): the engine of their model finds their sections from `AppGenContext.Configuration`
  and reads them with `ConfigurableTypePresence` and `ConfigurationModelReader`.

```csharp
[ReaDI]
public void Apply( IActivityMonitor monitor, AppGenContext app )
{
    // GlobalizationConfiguration is a singleton that is its own model.
    var type = app.Group.TypeCache.Get( typeof( GlobalizationConfiguration ) );
    if( !app.TryReadConfiguration<GlobalizationConfiguration>( monitor, type, out var model ) ) return;
    if( model == null ) return; // Not in this App.
    ...
}
```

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
