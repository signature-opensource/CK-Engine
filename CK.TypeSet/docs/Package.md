# CK.TypeSet

The types of the BinPaths for the CK engine: the BinPaths grouped by the types they consider, and their named type sets.

`BinPathTypeGroup.Run` groups the BinPaths of an `EngineConfiguration` by the types they consider (the types of their
packages, `PackageSelection` of CK.TypeCache, their `Types` and `ExcludedTypes`, the `[AlsoRegisterType]` closure) and computes their
named type sets (`BinPathTypeGroup.TypeSets`).

See the [README](https://github.com/signature-opensource/CK-Engine/blob/stable/CK.TypeSet/README.md).
