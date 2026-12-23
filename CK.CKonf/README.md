# CK.CKonf

The host of the configurator's plugins (see [CK.CKonf.Abstractions](../CK.CKonf.Abstractions/README.md)). The
configurator's worker runs it with the packages of the profile of the edited solution: the host's rules, like the
plugins', are the ones of the packages that the solution uses.

## CKonfHost

- `CKonfHost.Create( IActivityMonitor, AssemblyCache.Result )` finds the plugins in the CKonf assemblies of an assembly
  analysis (the worker analyzes its folder): each public class that implements `ICKonfPlugin` and has a public
  parameterless constructor is created and registers its analyzers, the assemblies in their dependency order. A plugin
  that fails (no public parameterless constructor, an exception) is an error and is skipped. `CKonfHost.Plugins`,
  `CKonfHost.Models` and `CKonfHost.GetAnalyzers( Type )` expose what they registered.
- `CKonfHost.CreateApp( monitor, name, configuration, EngineConfiguration, AssemblyCache.Result? )` creates the context
  of an App (`ICKonfApp`): its types are computed by the `BinPathTypeGroup` of
  [CK.TypeSet](../CK.TypeSet/README.md) for an engine configuration that has the single BinPath of the App (its folder,
  its packages, its exclusions), as the build computes them. Its Poco type system is started as the build starts it:
  its IPoco interfaces (`PocoTypeSystemBuilder.Initialize`), then the Poco types that its types register
  (`PocoTypeSystemHandler.RegisterAlsoTypes` of [CK.Poco.Engine](../CK.Poco.Engine/README.md)).
  The types and the Poco type system are kept per engine configuration (its Xml, the last `CKonfHost.TypesCacheSize`
  ones): an App created again for an edit of its configuration reuses them; its cache for the plugins
  (`ICKonfApp.GetOrAdd`) is new, what the plugins compute depends on the configuration.
- `CKonfHost.Analyze( monitor, CKonfSection )` runs the analyzers of the model of the section and returns their
  `CKonfReport`. An analyzer that throws adds an error to the report ("The analyzer '...' failed: ..."), the next ones
  run.
