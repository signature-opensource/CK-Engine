using CK.Core;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// It requires <see cref="CrisAspNetPackage"/>: the resource space of a target sorts them.
/// </summary>
[EmbeddedResourceType]
[TypeScriptPackage]
[Requires<CrisAspNetPackage>]
public sealed class AuthPackage : IResourcePackage
{
}
