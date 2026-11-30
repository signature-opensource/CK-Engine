namespace CK.Setup;

/// <summary>
/// Poco extension interface: an IPoco interface of a family that is not the <see cref="IPrimaryPocoType"/>.
/// See <see cref="IPrimaryPocoType.SecondaryTypes"/>.
/// </summary>
public interface ISecondaryPocoType : IPocoType
{
    /// <inheritdoc cref="IPocoType.Nullable" />
    new ISecondaryPocoType Nullable { get; }

    /// <inheritdoc cref="IPocoType.NonNullable" />
    new ISecondaryPocoType NonNullable { get; }

    /// <summary>
    /// Gets the <see cref="IPrimaryPocoType"/> with the same nullability.
    /// </summary>
    IPrimaryPocoType PrimaryPocoType { get; }

    /// <inheritdoc cref="IPocoType.ObliviousType"/>
    /// <remarks>
    /// <see cref="ISecondaryPocoType"/> returns the <see cref="Nullable"/>.
    /// </remarks>
    new ISecondaryPocoType ObliviousType { get; }
}
