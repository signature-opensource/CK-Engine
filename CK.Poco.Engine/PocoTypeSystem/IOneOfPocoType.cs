using System.Collections.Generic;

namespace CK.Setup;

/// <summary>
/// A type that is one of a set of Poco types: this applies to <see cref="IAbstractPocoType"/>.
/// </summary>
public interface IOneOfPocoType : IPocoType
{
    /// <summary>
    /// Gets the set of allowed types.
    /// <para>
    /// For <see cref="IAbstractPocoType"/> this set contains the <see cref="IAbstractPocoType.PrimaryPocoTypes"/>
    /// and <see cref="IAbstractPocoType.AllSpecializations"/>.
    /// </para>
    /// </summary>
    IEnumerable<IPocoType> AllowedTypes { get; }

    /// <inheritdoc cref="IPocoType.Nullable" />
    new IOneOfPocoType Nullable { get; }

    /// <inheritdoc cref="IPocoType.NonNullable" />
    new IOneOfPocoType NonNullable { get; }
}
