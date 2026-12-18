using CK.Core;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace CK.Setup;


/// <summary>
/// Type for the primary interface of a <see cref="PocoTypeKind.PrimaryPoco"/> family.
/// <para>
/// This type is its own <see cref="IPocoType.ObliviousType"/>.
/// </para>
/// </summary>
public interface IPrimaryPocoType : ICompositePocoType
{
    /// <inheritdoc cref="ICompositePocoType.Fields"/>
    new IReadOnlyList<IPrimaryPocoField> Fields { get; }

    /// <summary>
    /// Gets the <see cref="IAbstractPocoType"/> that this Poco supports excluding the <see cref="CK.Core.IPoco"/>
    /// and any <see cref="IPocoType.ImplementationLess"/> abstract poco.
    /// <para>
    /// The returned types are nullable if this one is the <see cref="Nullable"/>.
    /// </para>
    /// </summary>
    IReadOnlyList<IAbstractPocoType> AbstractTypes { get; }

    /// <summary>
    /// Gets the <see cref="IAbstractPocoType"/> that this Poco supports excluding the <see cref="CK.Core.IPoco"/>:
    /// these are all the interfaces implemented by the family that are not <see cref="IPoco"/>, the primary
    /// or a <see cref="SecondaryTypes"/> interface.
    /// <para>
    /// The returned types are nullable if this one is the <see cref="Nullable"/>.
    /// </para>
    /// </summary>
    IReadOnlyList<IAbstractPocoType> AllAbstractTypes { get; }

    /// <summary>
    /// Gets the generic argument of a generic abstract Poco of <see cref="AllAbstractTypes"/> as this family declares
    /// it or, when no interface of the family declares it, its <see cref="IAbstractPocoType.GenericArguments"/> type
    /// (the root of a reference type is nullable and the nested reference types are not-null).
    /// <para>
    /// The declared arguments come from the <see cref="CK.Core.PocoGenericBaseAttribute"/> that the immutable Poco
    /// generator writes on the interfaces: they keep the nullability and the tuple element names written by the developer.
    /// When several interfaces declare the same instance, the most specialized declaration wins (not-null over nullable,
    /// named tuple over unnamed one).
    /// </para>
    /// </summary>
    /// <param name="instance">A generic abstract Poco implemented by this one.</param>
    /// <param name="index">The index of the generic argument.</param>
    /// <returns>The declared generic argument.</returns>
    IPocoType GetDeclaredGenericArgument( IAbstractPocoType instance, int index );

    /// <summary>
    /// Gets the minimal set of <see cref="AbstractTypes"/> (no implementation less abstract poco),
    /// considering inheritance, generic parameter variance based on <see cref="IPocoType.IsSubTypeOf(IPocoType)"/>.
    /// <para>
    /// The returned types are nullable if this one is the <see cref="Nullable"/>.
    /// </para>
    /// </summary>
    IEnumerable<IAbstractPocoType> MinimalAbstractTypes { get; }

    /// <summary>
    /// Gets the secondary interfaces with the same nullability as this one: these are the
    /// other IPoco interfaces of the family (that extend this primary interface).
    /// </summary>
    IEnumerable<ISecondaryPocoType> SecondaryTypes { get; }

    /// <summary>
    /// Gets the IPoco interface of the family that "closes" all the family's interfaces (the primary
    /// and the <see cref="SecondaryTypes"/>): it extends all the other ones.
    /// <para>
    /// If <see cref="IsClosedPoco"/> is true, then this is necessarily not null.
    /// </para>
    /// </summary>
    Type? ClosureInterface { get; }

    /// <summary>
    /// Gets whether the <see cref="IClosedPoco"/> interface marker appears among the family's interfaces.
    /// When this is true, then <see cref="ClosureInterface"/> is necessarily not null.
    /// </summary>
    bool IsClosedPoco { get; }

    /// <summary>
    /// Gets the properties of the family that are implemented by an external code provider and are NOT
    /// <see cref="Fields"/>. These properties are marked with <see cref="AutoImplementationClaimAttribute"/>
    /// (and can be Default Implemented Methods).
    /// </summary>
    IReadOnlyList<PropertyInfo> ExternallyImplementedProperties { get; }

    /// <inheritdoc cref="IPocoType.ObliviousType"/>
    /// <remarks>
    /// <see cref="IPrimaryPocoType"/> returns the <see cref="Nullable"/>.
    /// </remarks>
    new IPrimaryPocoType ObliviousType { get; }

    /// <summary>
    /// Gets the constructor source code.
    /// </summary>
    string CSharpBodyConstructorSourceCode { get; }

    /// <inheritdoc cref="IPocoType.Nullable" />
    new IPrimaryPocoType Nullable { get; }

    /// <inheritdoc cref="IPocoType.NonNullable" />
    new IPrimaryPocoType NonNullable { get; }
}
