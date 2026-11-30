using System.Collections.Generic;

namespace CK.Setup;

/// <summary>
/// Field of <see cref="IPrimaryPocoType"/>.
/// When this <see cref="IPocoType.ITypeRef.Type"/> is a <see cref="PocoTypeKind.AnonymousRecord"/>
/// or a <see cref="PocoTypeKind.Record"/> this is a ref property.
/// <para>
/// The generated backing field is named <c>_v{<see cref="IPocoType.ITypeRef.Index"/>}</c> in IPoco implementation generated code.
/// </para>
/// </summary>
public interface IPrimaryPocoField : IPocoField
{
    /// <inheritdoc cref="IPocoField.Owner"/>
    new IPrimaryPocoType Owner { get; }

    /// <summary>
    /// Gets the properties that define this field across the interfaces of the Poco family
    /// (there is at least one). They are all compatible with the field's type.
    /// <para>
    /// This is also the <see cref="IPocoField.Originator"/> of this field.
    /// </para>
    /// </summary>
    IReadOnlyList<IExtPropertyInfo> DeclaredProperties { get; }

    /// <summary>
    /// Gets the <see cref="PocoFieldAccessKind"/> for this field.
    /// </summary>
    PocoFieldAccessKind FieldAccess { get; }

    /// <summary>
    /// Gets the private generated field name: "_v{Index}".
    /// </summary>
    string PrivateFieldName { get; }
}
