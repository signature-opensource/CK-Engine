# CK.Poco.Engine

The Poco type system: the closed world of the types that the `IPoco` of an application can carry (the Poco families,
the records, the collections, the enums and the basic types), with their nullability, their default values and their
names. The engines that generate code for the Poco (their implementation, their copy, their serialization, their
TypeScript) work on this model instead of on the reflected types.

## The builder and the locked system

`PocoTypeSystemBuilder` (it implements `IPocoTypeSystemBuilder`) is created with an `IExtMemberInfoFactory` (the default
one is `ExtMemberInfoFactory`):

```csharp
var builder = new PocoTypeSystemBuilder( new ExtMemberInfoFactory() );
bool success = builder.Initialize( monitor, pocoInterfaces );   // IEnumerable<ICachedType>
builder.RegisterOblivious( monitor, typeof( SomeRecord ) );      // A type that no IPoco reaches.
IPocoTypeSystem typeSystem = builder.Lock( monitor );
```

1. `PocoTypeSystemBuilder.Initialize( IActivityMonitor, IEnumerable<ICachedType> )` is called once, first: it discovers
   the Poco families (see below) and registers them with every type that their fields reach.
2. Until the lock, other types can be registered (`IPocoTypeSystemBuilder.Register`, `RegisterOblivious`) and
   restricted (`IPocoTypeSystemBuilder.SetNotSerializable`, `SetNotExchangeable`).
3. `IPocoTypeSystemBuilder.Lock` returns the `IPocoTypeSystem`: its `AllTypes`, `AllNonNullableTypes`,
   `NonNullableFinalTypes`, `FindByType`, and its `SetManager` (the `IPocoTypeSet` of the types, `AllSerializable`
   and `AllExchangeable` among them). A registration on a locked builder throws.

`PocoTypeSystemBuilder.RegisterPocoClass` is the setup API of the legacy engine (CK.StObj.Engine): it emits the
Reflection.Emit stubs of the Poco classes right after the initialization.

## In the engine run

In a run of the engine ([CK.Engine.Core](../CK.Engine.Core/README.md)), the type system of an App is a product of the
App:

- The engine returns the initialized `PocoTypeSystemBuilder` of each App.
- Every action that takes it registers types before the lock.
- `PocoTypeSystemHandler`, a handler of the host, is one: it registers the `[AlsoRegisterType]` targets of the types of
  the App (CK.Abstractions, and the `[OptionalAlsoRegisterType]` targets that the App contains) that can be Poco types
  (`PocoTypeSystemBuilder.IsPocoCandidate`: an enum, a record, a collection, a basic type, an IPoco). This is how a
  type that no IPoco reaches becomes a Poco type (`[AlsoRegisterType<UserMessageLevel>]`); the services and the real
  objects are not concerned. Its static `PocoTypeSystemHandler.RegisterAlsoTypes( monitor, members, builder )` does
  the same for a set of types, outside a run.
- `PocoTypeSystemHandler` locks it when every action that takes the builder has been called: its `IPocoTypeSystem` is
  the product that the code generators take.

```csharp
[ReaDI]
public void RegisterAlsoTypes( IActivityMonitor monitor, AppGenContext app, PocoTypeSystemBuilder builder )

[ReaDI]
public IPocoTypeSystem Lock( IActivityMonitor monitor, AppGenContext app, Closed<PocoTypeSystemBuilder> builder )
```

## The family discovery

The `pocoInterfaces` of `PocoTypeSystemBuilder.Initialize` are the cached types
([CK.TypeCache](https://github.com/signature-opensource/CK-ResourceSpace/blob/stable/CK.TypeCache/README.md)) of the
IPoco interfaces of the application. Their base interfaces are read from the type cache too:

- An IPoco interface extends `IPoco`. It must not be a generic type definition nor be excluded (an `[ExcludedCKType]`
  or a `[StObjGen]` attribute, matched by name: the exclusion is not inherited).
- A definer (`[CKTypeDefiner]`, `[CKTypeSuperDefiner]` or a direct specialization of a super definer:
  `ICachedType.IsTypeDefiner`) is an abstract IPoco (an `IAbstractPocoType`), registered even if no family implements it.
- The other interfaces form the families: the primary interface (an `IPrimaryPocoType`) is the one that has no IPoco
  base, the others are its secondary interfaces (`ISecondaryPocoType`). An interface can't extend two families.
- The properties of the interfaces of a family are merged by name into the fields of its primary type. A property
  with an `[AutoImplementationClaim]` attribute is implemented elsewhere (`IPrimaryPocoType.ExternallyImplementedProperties`),
  a Default Implemented Method must have one.
- A family whose interfaces extend `IClosedPoco` must have one interface that covers the other ones
  (`IPrimaryPocoType.ClosureInterface`).
- The name of a family is the `[ExternalName]` of its primary interface (its C# name otherwise): only the primary
  interface can carry it.

## The Poco types

`IPocoType.Kind` (`PocoTypeKind`) says what a type is: a basic type, a record (`IRecordPocoType`, anonymous or named),
a primary, secondary or abstract IPoco, an enum (`IEnumPocoType`), an array, a list, a set or a dictionary
(`ICollectionPocoType`). `PocoTypeVisitor<T>` and `PocoTypeIncludeVisitor<T>` walk the types that a type reaches.

### The oblivious types

The oblivious types are a subset of all the types: a code generator can always work with all the types, but there are
less oblivious types and they are often enough. They can be seen as canonical types.

The "Oblivious" name comes from the C# Nullable Reference Type (NRT) world (see
[here](https://learn.microsoft.com/en-us/dotnet/csharp/nullable-references#nullable-contexts)). An oblivious context is
when NRT is disabled: reference types are always nullable, this is how the runtime works, regardless of any `?` or `!`.

For a basic value type, its oblivious type is itself: a nullable value type is a totally different type than its
regular non nullable type because a nullable value type is a `Nullable<T>` with its `T` value and a boolean that states
whether it is null or not.

For a reference type, the oblivious type is its non nullable version. **Caution:** this reverts the "runtime
behavior". This avoids all the `?` in the oblivious type names.

### The declared generic arguments

A generic abstract Poco (`ICommand<string>`) has one `GenericArguments` type per parameter, read from the runtime
type: a reference type is nullable at its root, its nested reference types are not-null and its tuples have no names.
`IPrimaryPocoType.GetDeclaredGenericArgument( instance, index )` (and the same method of `IAbstractPocoType`) gives the
argument as the Poco declares it instead: what its interfaces write in the `[PocoGenericBase]` attributes that the
immutable Poco generator generates (CK.Abstractions), with every `?` and every tuple name. When nothing declares it,
it is the `GenericArguments` type.

When several interfaces of a family (or the generalizations of an abstract Poco) declare the same instance, the most
specialized declaration wins: it is not-null wherever another one is, and keeps the other's tuple names. Two
declarations where neither is more specialized are an error, like two secondary interfaces that declare
`(int A, string B)` and `(int X, string B)`. The declared types are registered in the type system and in the type sets
that contain the Poco, so the code generators can use them (the TypeScript generator does).

## The member information

`IExtMemberInfoFactory` (`ExtMemberInfoFactory`) gives the `IExtMemberInfo` of the types, properties, fields, parameters
and events: their custom attributes and their nullability (`IExtNullabilityInfo`), from which the Poco types are built.
`TypeExtensions` (namespace `CK.Setup`) reads the `[ExternalName]` of a type.

## Requires

- [CK.TypeCache](https://github.com/signature-opensource/CK-ResourceSpace/blob/stable/CK.TypeCache/README.md): the
  cached types of the family discovery (and CK.Abstractions, with `IPoco` and the Poco attributes).
- CK.CodeGen: the default values of the fields are C# source code.
- CK.Globalization: the culture and message types are basic types of the type system.
- [CK.Engine.Core](../CK.Engine.Core/README.md): the handlers take the `AppGenContext` of the run.
