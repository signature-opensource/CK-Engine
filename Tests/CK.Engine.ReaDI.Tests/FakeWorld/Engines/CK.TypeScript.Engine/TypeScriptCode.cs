using System.Collections.Generic;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The published code of a target.
/// </summary>
public sealed class TypeScriptCode
{
    public TypeScriptCode( IReadOnlyList<string> files ) => Files = files;

    public IReadOnlyList<string> Files { get; }
}
