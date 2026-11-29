using CK.TypeCache;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The root scope: the AppContext. It is given to the engine.
/// </summary>
public sealed class GenContext
{
    public GenContext( GlobalTypeCache typeCache, params AppGenContext[] apps )
    {
        TypeCache = typeCache;
        Apps = apps.ToImmutableArray();
    }

    public GlobalTypeCache TypeCache { get; }

    public ImmutableArray<AppGenContext> Apps { get; }

    /// <summary>
    /// The types of the run: the union of the types of the Apps.
    /// </summary>
    public IEnumerable<ICachedType> AllTypes => Apps.SelectMany( a => a.Types ).Distinct();
}
