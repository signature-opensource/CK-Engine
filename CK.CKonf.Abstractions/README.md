# CK.CKonf.Abstractions

The contract of the configurator's plugins. The configurator edits the configuration of a solution (its `ckonf.jsonc`):
what a section of a configuration model means (the commands that a Cris frontier lets a client send, an entry that names
nothing) is known by the package that owns the model, at the version that the solution uses. A package says it in a
plugin: an `XXX.CKonf` assembly that references this contract. The configurator runs the plugins of the packages of the
edited solution (see [CK.CKonf](../CK.CKonf/README.md), their host): its own code never knows the models.

## A CKonf assembly

This assembly is marked `[assembly: IsCKonf]` (`IsCKonfAttribute`, namespace `CK.Setup`). Being a CKonf is transitive: an
assembly that references a CKonf one is a CKonf, and a CKonf assembly is an engine (`AssemblyKind.CKonf` of
[CK.TypeCache](https://github.com/signature-opensource/CK-ResourceSpace/blob/stable/CK.TypeCache/README.md), that reads
the attribute by its name). A plugin is never referenced by an App and never loaded by a build.

## A plugin and its analyzers

A plugin is a public class of a CKonf assembly that implements `ICKonfPlugin` and has a public parameterless constructor:

```csharp
public sealed class CrisPlugin : ICKonfPlugin
{
    public void Register( ICKonfRegistry registry ) => registry.AddAnalyzer<CrisFrontierConfiguration>( new FrontierAnalyzer() );
}
```

`ICKonfRegistry.AddAnalyzer<TModel>` registers an `ICKonfSectionAnalyzer` for the sections of a configuration model.
Several analyzers can analyze the same model: they run in the dependency order of their assemblies, each one adding to
the same report (the frontier of a client is analyzed as a frontier, then as the frontier of a client).

`ICKonfSectionAnalyzer.Analyze( IActivityMonitor, CKonfSection, CKonfReport )` analyzes one section. An analyzer never
edits the configuration: its fixes are data that the configurator applies.

## The section and its App

`CKonfSection` is the value of a model in the edited view (the central configuration or a deployment, merged):

| Member | |
|--------|---|
| `Path`, `Value` | The path of the section and its value (an `ImmutableConfigurationSection`). |
| `Model` | The configuration model of the section. |
| `Owner` | The enclosing section that has a model (the "Cris" feature of a client for its frontier), or null. |
| `App` | The `ICKonfApp` that reads the section. |

`ICKonfApp` is the context of the App, computed by the host as the build computes it:

| Member | |
|--------|---|
| `Name`, `Configuration` | The name of the App ("$Front") and its configuration in the edited view. |
| `TypeCache`, `Assemblies`, `Types` | The types of the App: the types of its packages minus its exclusions, with their `[AlsoRegisterType]` closure. |
| `BinPath`, `TypeSets` | Its BinPath (the configuration of its types and of its named type sets: the one of a TypeScript client is named after it) and the members of its named type sets. |
| `GetPocoTypeSystem( monitor )` | Its Poco type system, built on the first call as the build starts it (the code generators of the build may register other types). |
| `GetOrAdd<T>( monitor, factory )` | An object that the analyzers of the App share, one per type. |

## The report

`CKonfReport` collects what the analyzers find:

- `CKonfReport.AddEntry( path, kind, detail, state )`: what an entry is (`CKonfEntry`), for the editor, and whether it is
  `CKonfEntryState.Known`, `Unknown` or `Refused`;
- `CKonfReport.SetEntryState( path, state )`: a downstream analyzer refines the state of an entry that an upstream one
  added (its kind and its detail stay: an `[Internal]` command is a known type, refused in the frontier of a client);
- `CKonfReport.AddProblem( path, level, message, fix, fixArgument )`: a problem (`CKonfProblem`), an error, a warning or
  an information, with an optional fix: `CKonfReport.AddEntryFix` ("AddEntry": adds the argument to the array of the
  path), `CKonfReport.RemoveEntryFix` ("RemoveEntry") or `CKonfReport.SetValueFix` ("SetValue": the argument is a JSON
  value);
- `CKonfReport.AddPreview( group, text, detail, path, fix, fixArgument )`: an item of a named preview
  (`CKonfPreviewItem`), what the section means once compiled, optionally with a fix;
- `CKonfReport.RemovePreviews( group )`: removes the items of a preview, for an analyzer that replaces the preview of an
  upstream one (the analyzers run in the dependency order of their assemblies: a downstream one knows better);
- `CKonfReport.Draw( shape, text, size )`: how the section is drawn in the architecture of the System (`CKonfDrawing`).

## The drawing

A plugin says what its section is, the configurator draws it:

```csharp
var d = report.Draw( CKonfShape.Cloud, "Azure", CKonfSize.Big );
d.AddItem( CKonfShape.Database, "orders" );
d.AddItem( CKonfShape.Queue, "invoices", "Dead letters after 5 attempts", section.Path + ":Queues:invoices" );
```

- **The placement comes from the section:** a configurable real object is a node in its AppContext, a section of a party
  or of a client is a badge on it (the icon of the shape and the text; the size is ignored, the items are only listed).
- **`CKonfShape`** has generic notions only (`Database`, `Cloud`, `Queue`...): the name of the product is the text. An
  item has the shape of its drawing or its own one, and has no items.
- **`CKonfSize`** (`Small`, `Medium`, `Big`) scales the shape: the importance of the thing in the architecture.
- **Never the content of a secret** in a text: the logical names only.
