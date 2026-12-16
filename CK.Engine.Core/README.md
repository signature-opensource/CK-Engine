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

The engine creates the `GenContext` with the configuration of the AppContext (an `IConfiguration`: the `ckonf.jsonc`
of its Builder as the Builder read it, `AppContextConfiguration.Configuration` of CK.Engine.Configuration), null
without one (a test, a `CKSetup.xml`). `GenContext.Configuration` is its root; `AppGenContext.Configuration` is the
section of an App: `"App"` for the single App of the AppContext, otherwise the App of `"Apps"` whose BinPath is the
App's (`AppContextConfiguration.FindAppSection`); a group that unifies several BinPaths has the one of the first; the
purely unified App has none.

A handler reads the configuration of a configurable real object or of a configurable singleton with
`TryReadConfiguration<T>( monitor, out model )`: the **Compile view** of its model (only its `[Compile]` values are
read: `ConfigurationModelReader.TryReadCompileView` of CK.ConfigurationReader; the build burns them too, so that the
run's signature sees a change). The two kinds are dependency-free configuration objects that are their own model: `T`
is the class that declares the name, or one of its specializations.

| Configurable type | Scope | Its section | Its model |
|---|---|---|---|
| A configurable real object: an `IConfigurableRealObject`, `[ConfigurableRealObject( "Name" )]` | `GenContext` | the root key `"Name"` of the AppContext | its most specialized type in the AppContext |
| A configurable singleton: an `IConfigurableSingletonAutoService`, `[ConfigurableSingleton( "Name" )]` | `AppGenContext` | the root key `"Name"` of the App | its most specialized type in the App |

- **The return contract:** `false` is an error (logged: an invalid value, an unknown key, a `false` key, a type of
  the other kind or that is not a configurable type); `true` with a null model is a type that is not in the scope;
  `true` with a model is a configured type.
- **No activation** (the App builder's rule: `ConfigurableTypePresence.CheckWithoutActivation` of
  CK.Engine.Configuration): a configurable real object or singleton applies when its type is in the scope, its key
  can't be `false`. Without section and without configuration, the model has its defaults.
- **The model is the most specialized type:** an instance of the only leaf class of the scope derived from the class
  that declares the name (the rules of `ConfigurableTypes.TryCollect` of CK.Engine.Configuration, checked once:
  `AppGenContext.TryGetConfigurableTypes` for an App, `GenContext.TryGetRealObjects` for the real objects of the run,
  from the unified group). An App may hold a less specialized real object than the AppContext; a singleton is per App.
- **The other configurable types** (the configurable packages: the features of the parties, their options) have their
  own place, with their own layers (the `"Defaults"` of a party): the engine of their model finds their sections from
  `AppGenContext.Configuration` and reads them with `ConfigurableTypePresence` and `ConfigurationModelReader`.

```csharp
[ReaDI]
public void Apply( IActivityMonitor monitor, AppGenContext app )
{
    // GlobalizationConfiguration is a configurable singleton.
    if( !app.TryReadConfiguration<GlobalizationConfiguration>( monitor, out var model ) ) return;
    if( model == null ) return; // Not in this App.
    ...
}
```

### The build-time reading

An action on the external world at build time (the setup of a database) needs the whole model of a configurable real
object and its secrets: `GenContext.TryReadBuildConfiguration<T>( monitor, out model )` reads it with
the values of the build's environment (never a source of generated code: that is the Compile view). The model is
validated and its secrets (the handles of its section) are resolved by the reading:

- a burnt value (a `[Compile]` secret, or a value locked to Compile by a `"$LOCK"`) is the one that the builder burnt
  (the `CompiledValues` of the Apps, already resolved: in a development build and in the build of a deployment);
- a secret that is not burnt comes from the development secrets (`#Dev/Secrets.json`) in a development build, or from
  the development default of its handle (`"$DEV_DEFAULT"`) when it is missing there, and is an error in the build of a
  deployment (`GenContext.IsDeploymentBuild`): its value belongs to the deployed host. A missing optional secret
  (`"$SECRET?"`) without development default leaves its value absent.

The engine receives the development secrets and whether the build is a deployment build from the App builder
(`CKEngine.RunAsync`); without them (a test), there is no secret and the build is a development one.

## EngineCoreHandler

`EngineCoreHandler` is a handler of the host (the engine gives it to the run):

- `EngineCoreHandler.OpenApps` opens the Apps, the unified one first.
- `EngineCoreHandler.CreateCompiledConfiguration` returns the `CompiledConfigurationBuilder` of an App: the values
  burnt in its generated code, starting with the compiled values and locks of its BinPath configuration. An action
  that takes it adds values (`CompiledConfigurationBuilder.Add`); the engine closes it when it generates the map. An
  engine that compiles a `[Compile]` value replaces the value as the builder burnt it (its leaves) by its compiled form
  (`CompiledConfigurationBuilder.Replace`: a Cris frontier, written as a list, is burnt as the name of its run time
  filter); only a burnt value can be replaced, once.

```csharp
[ReaDI]
public void Burn( IActivityMonitor monitor, AppGenContext app, CompiledConfigurationBuilder compiled )
```

- `EngineCoreHandler.CreateHostConfiguration` returns the `HostConfigurationBuilder` of an App: the calls of its generated
  `ICKomposableMap.ConfigureHost( builder )`, that the host runs once its services are registered. An action that takes
  it adds a call (`HostConfigurationBuilder.AddCall( monitor, type, methodName )`): a `public static void M(
  IHostApplicationBuilder builder )` of a public type, checked when it is added; the generated code calls them in their
  order, each once. CK.AppIdentity initializes the identity of the application this way. The action can also set the
  `ICKomposableMap.EnvironmentName` of the App (`HostConfigurationBuilder.SetEnvironmentName( monitor, name )`, once:
  another environment is an error): CK.AppIdentity sets the environment of the party of a deployment build.

```csharp
[ReaDI]
public void ConfigureHost( IActivityMonitor monitor, AppGenContext app, HostConfigurationBuilder host )
    => host.AddCall( monitor, typeof( AppIdentityHost ), nameof( AppIdentityHost.InitializeCoreIdentity ) );
```

- `EngineCoreHandler.CreateDescription` returns the `AppDescription` of an App: what the engines computed, for the
  tools. An action that takes it adds a named section (`AppDescription.Add( monitor, name, json, title, markdown )`,
  a name once); the sections are ordered by their name, never a secret value, a date or a path of the build machine.
  The engine keeps it (`EngineResult.BinPath.Description`) and the App builder writes it after a successful run: the
  JSON of the sections in the `architecture.json` of the host, their Markdown at the end of its `architecture.md`.
  The Cris engine adds `"Cris"`: the commands and the events of the App, their handlers.

```csharp
[ReaDI]
public void Describe( IActivityMonitor monitor, AppGenContext app, ICrisDirectoryServiceEngine directory, AppDescription description )
```
