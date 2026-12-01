# CK.Engine.Core

The scopes of the CKomposable engine run (GenContext, AppGenContext) and its core actions (EngineCoreHandler: the Apps and their burnt values), for the engine handlers of the packages.

The run is a CK.Engine.ReaDI run: an action takes the `AppGenContext` to be called in each App, and the
`CompiledConfigurationBuilder` to add values to the generated code of the App. It reads the configuration of a
configurable real object (`GenContext`) or of a configurable singleton (`AppGenContext`) with
`TryReadConfiguration<T>`: the Compile view of its model.

See the [README](https://github.com/signature-opensource/CK-Engine/blob/stable/CK.Engine.Core/README.md).
