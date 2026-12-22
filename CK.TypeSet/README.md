# CK.TypeSet

The types that the engine considers for each BinPath: the BinPaths are grouped by the types they end up with, and
each group computes its named type sets.

[CK.TypeCache](https://github.com/signature-opensource/CK-ResourceSpace/blob/stable/CK.TypeCache/README.md) gives the assemblies and the types they provide (the
`AssemblyCache` and the `GlobalTypeCache`). This project applies the type configuration of the BinPaths on top of it.

## BinPathTypeGroup

`BinPathTypeGroup.Run( IActivityMonitor, EngineConfiguration )` normalizes the configuration (null on a configuration
error), runs the `AssemblyCache`, then builds the groups. Its `BinPathTypeGroup.Result` exposes `Success`, the
`AssemblyCache`, the `TypeCache`, the `Groups` and a `Signature` of the whole result.

For each BinPath, the types of its assemblies are completed by its configuration, in this order:

1. its packages select the assemblies whose types are in (see [Packages](#packages));
2. its `BinPathConfiguration.ExcludedTypes` are removed, with everything that is one of them (see [Exclusion](#exclusion));
   an excluded type that excludes nothing is a warning;
3. its `BinPathConfiguration.Types` are added (with their configured kind);
4. the `Types` of its named type sets are added: the inclusion in a set is an inclusion in the BinPath;
5. the `[AlsoRegisterType]` closure of the selection is added (with the types that an attribute class brings where it
   is used: on a type or on one of its members, `ICachedType.AlsoRegisterTypes`): it cannot bring back an excluded
   type, nor a type of a cut package (an error);
6. then the `[OptionalAlsoRegisterType]` of the selection, each one with its own closure: an excluded one (or one whose
   `[AlsoRegisterType]` are excluded) is simply not added (logged).

The BinPaths that share the same assemblies and the same type configuration form one group: `BinPathTypeGroup.Configurations`
lists them, `BinPathTypeGroup.ConfiguredTypes` holds their types and `BinPathTypeGroup.Signature` identifies them.

When there are several groups, the IRealObject and the IPoco of all of them must be handled by one group: the group that
covers them all comes first, or a "(Unified)" group (`BinPathTypeGroup.IsUnifiedPure`) is created for them.

## Packages

A package is the set of the types of a Model assembly; a BinPath writes packages as `"*, Assembly"` in its types (the
roots) and in its excluded types (a cut of the closure). `BinPathTypeGroup.Run` computes them with `PackageSelection` of
[CK.TypeCache](https://github.com/signature-opensource/CK-ResourceSpace/blob/stable/CK.TypeCache/README.md) (see "The
packages of a BinPath" there), logs its problems and removes the types of the packages that it doesn't keep: a type whose
assembly is not a Model of the BinPath (added by an `[AddType]` of a package) is kept.

## Named type sets

`BinPathTypeGroup.TypeSets` are the sets declared by `BinPathConfiguration.TypeSets` (a `TypeSetConfiguration`: a client of
a party), by their name (case insensitive). A set is computed inside its parent (its `Parent` set,
or the group), parents first:

- **Its packages** (the concrete `IResourceGroup`) are the closure of its roots among the packages of its parent minus
  its `ExcludedTypes` (`ResPackageClosure` of
  [CK.ResourceSpace](https://github.com/signature-opensource/CK-ResourceSpace/blob/stable/CK.ResourceSpace/README.md):
  the required relations, forward only; a reference to a type that is not an `IResourceGroup` is ignored).
- **Its roots** are the packages of its `Types`, plus the roots of the sets below it (they propagate upward: a package
  that a set roots is in its parent). Its **soft roots** are its configurable roots (its `DeclaredKeys`, of its
  `RootSectionKind`: the declared features of a client and the options that they enable, resolved among the
  configurable types of the group) and the packages of its `Assemblies` (the `"*, Assembly"` of its `Types`: the types
  of the assembly in the spaces of its configurable roots, `IConfigurableTypeAttribute.Space` and the space kinds that it
  extends). An excluded soft root is not a root (the engine of the level reports an excluded declared one); an option is
  a root only with its owner.
- **A set that nothing restricts** (no packages nor `"*, Assembly"` in its `Types`: its configurable roots don't
  restrict it) keeps the whole playground: all the packages of its parent, the
  optional ones too. The App's set (the group) is the types of its packages (see [Packages](#packages): every Model
  reached from the heads when it writes none); the sets restrict it, the engines run on it. The optionality of a package (`ICachedType.IsOptional`, the
  `IOptionalResourceGroupAttribute`) doesn't select the members of a set: the engines that process a set apply it (the
  ResourceSpace keeps an optional package only when something requires it), so that an assembly can offer more than what
  an application eventually uses while keeping the unused code out.
- **Its other types** are the ones of its parent minus its `ExcludedTypes`. A set with configurable roots (a client) has
  only its written types that are not packages (and the ones of the sets below it): the services and the real objects of
  its parent are not its own.
- The `[AlsoRegisterType]` closure of its members applies last: it cannot bring back a type excluded by the set, one
  of its ancestors or the BinPath (an error). Then their `[OptionalAlsoRegisterType]`, as for the BinPath: an excluded
  target is not added.

A root that is excluded from the set (or not in its parent), a required package that is not a candidate are errors.

**A set holds membership only.** A required single abstraction (`[IsSingle]`) keeps its root implementations, or its
only candidate (more than one candidate and no root is an ambiguity: an error). Its uniqueness is not checked here:
the scopes in which an abstraction is unique (a client, a party) are known by the engine of the model that defines
them, which checks them (`ResPackageClosure` receives this decision as a predicate). The sets are part of the group's signature.

### Configurable types

The types drive: a set is given by types. `BinPathTypeGroup.ConfigurableTypes` are the configurable types of the group
(`ICachedType.TryGetConfigurableType`, see the `IConfigurableTypeAttribute` of CK.Abstractions: a configurable
package, a configurable real object or a configurable singleton): their configuration name is the key of their section,
an alias of the type in the configuration only, that never brings the type in the group. Below the App, a set may make a
declared configurable package a root (its `DeclaredKeys`: the features of a client). An invalid declaration is an error
of the group (logged once by the type cache). The uniqueness of the name of a configurable package is checked in its
scope (a party, a client, the section of an owner...) by the engine of the model that defines the scopes; the names of
the configurable real objects and singletons are unique in the set (`ConfigurableTypes.TryCollect` of
CK.Engine.Configuration). This list is what a configuration tool can offer to choose from.

## Spaces

A space groups the types that a feature is about: a type is in a space when one of its own attributes implements a
space kind (an interface that extends `ISpaceKindAttribute` of CK.Abstractions, given by `GetSpaceKinds()` of
CK.TypeCache). A space kind that extends another one is in it (the Angular space is in the TypeScript one).

The group checks the space rule (`CheckSpaces`): a type of a space that strongly includes a type of another space must
be in that space too. The strong inclusions are its `AlsoRegisterTypes` and its required `[Requires]`, `[Children]`
and `[Package]` (read by `ResPackageRelationReader`). A type in no space includes what it wants. A TypeScript package
that requires an Angular package is an error that names the missing space kind: it must be an Angular package.

## Exclusion

An exclusion follows the **Liskov substitution principle**: an instance of a specialization is an instance of its base,
so excluding a type excludes everything that **is** this type: the type itself, its specializations, the
implementations and the extensions of an interface. A generic type definition excludes all its constructed types and
what is one of them (`IRepository<>` excludes `IRepository<User>` and its implementations). `TypeExclusion`
(CK.Engine.Configuration) implements it, for the BinPath (`ExcludedTypes`, `GlobalExcludedTypes`) and the named sets.

So no member is assignable to an excluded type, and the base types of a member need no rule of their own: an
exclusion never "hides" a base from the types that specialize it. Some consequences:

| Excluded | Result |
|----------|--------|
| a base class | every class that derives from it |
| a specialization of a concrete class | the specialization only (its base becomes the final one again) |
| a service interface | all its implementations |
| a primary `IPoco` | the whole family (the secondary interfaces extend it) |
| a secondary `IPoco` | this facet and its extensions, not the primary one |

A requirement on an excluded type is an error, never a silent re-inclusion: an `[AlsoRegisterType]` of a member, a
required package of the closure, a type that a set adds while an ancestor excludes it.
