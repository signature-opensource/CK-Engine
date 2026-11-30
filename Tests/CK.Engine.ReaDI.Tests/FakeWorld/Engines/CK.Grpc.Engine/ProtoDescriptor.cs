using System.Collections.Generic;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The compiled ".proto" files of a target.
/// </summary>
public sealed class ProtoDescriptor
{
    public ProtoDescriptor( IReadOnlyList<string> files ) => Files = files;

    public IReadOnlyList<string> Files { get; }
}
