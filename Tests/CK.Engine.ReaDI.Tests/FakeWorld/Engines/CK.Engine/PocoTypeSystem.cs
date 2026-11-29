using System.Collections.Generic;

namespace CK.Engine.ReaDI.Tests;

public sealed class PocoTypeSystem
{
    public PocoTypeSystem( IReadOnlyList<string> types ) => Types = types;

    public IReadOnlyList<string> Types { get; }
}
