# CK.Poco.Engine

The Poco type system of the CKomposable engine: the types that the IPoco of an application can carry, discovered from the type cache, with their nullability, their default values and their names.

`PocoTypeSystemBuilder` discovers the Poco families (`Initialize`), registers the other types and locks the
`IPocoTypeSystem`: the `IPocoType` model (primary, secondary and abstract IPoco, records, collections, enums, basic
types) and its type sets (`IPocoTypeSet`).

See the [README](https://github.com/signature-opensource/CK-Engine/blob/stable/CK.Poco.Engine/README.md).
