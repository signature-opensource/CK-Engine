using CK.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace CK.Setup;

/// <summary>
/// A generic argument seen as a member, so that the type system registers it like a property: with its nullability,
/// its tuple element names (a <see cref="TupleElementNamesAttribute"/>) and a description for the error messages.
/// </summary>
sealed class ExtGenericArgumentInfo : IExtMemberInfo
{
    readonly Type _type;
    readonly IExtNullabilityInfo _nullability;
    readonly object[] _attributes;
    readonly string _description;

    public ExtGenericArgumentInfo( Type argument, IExtNullabilityInfo nullability, IReadOnlyList<string?> tupleNames, string description )
    {
        Throw.DebugAssert( nullability.Type == argument && nullability.IsHomogeneous );
        _type = argument;
        _nullability = nullability;
        _attributes = tupleNames.Count > 0 ? [new TupleElementNamesAttribute( tupleNames.ToArray() )] : [];
        _description = description;
    }

    public object UnderlyingObject => _type;

    public Type DeclaringType => _type;

    public Type Type => _type;

    public string Name => _description;

    public string TypeCSharpName => _type.ToCSharpName();

    public IReadOnlyList<CustomAttributeData> CustomAttributesData => Array.Empty<CustomAttributeData>();

    public IReadOnlyList<object> CustomAttributes => _attributes;

    public IExtNullabilityInfo? HomogeneousNullabilityInfo => _nullability;

    public IExtNullabilityInfo ReadNullabilityInfo => _nullability;

    public IExtNullabilityInfo WriteNullabilityInfo => _nullability;

    public override string ToString() => _description;
}
