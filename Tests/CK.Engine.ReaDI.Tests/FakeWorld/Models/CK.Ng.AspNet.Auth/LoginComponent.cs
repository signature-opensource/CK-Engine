using CK.Core;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// A component of Angular, contained in <see cref="AuthPackage"/>, with a provider.
/// </summary>
[EmbeddedResourceType]
[NgComponent]
[NgProvider( "provideLogin()" )]
[Package<AuthPackage>]
public sealed class LoginComponent : IResourcePackage
{
}
