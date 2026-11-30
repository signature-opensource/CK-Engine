using CK.Core;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// A package of the App for its clients, in the two languages: it is a package of the space of a TypeScript
/// target and of the space of a gRPC target. In each one it comes after the Cris package of the language: a
/// reference to a type that a space doesn't know is ignored when it is optional.
/// </summary>
[EmbeddedResourceType]
[TypeScriptPackage]
[ProtoPackage]
[OptionalRequires<CrisAspNetPackage, CrisGrpcPackage>]
public sealed class OrdersPackage : IResourcePackage
{
}
