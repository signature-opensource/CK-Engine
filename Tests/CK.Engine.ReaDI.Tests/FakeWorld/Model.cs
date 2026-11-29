using CK.Core;
using System;

// The model side of the fake world: what the packages declare. Nothing here knows the engine side but the
// assembly qualified name of the implementation of each attribute.
namespace CK.Engine.ReaDI.Tests;

#region The engine attributes

[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class AppIdentityAttribute : EngineAttribute
{
    public AppIdentityAttribute() : base( "CK.Engine.ReaDI.Tests.AppIdentityAttributeImpl, CK.Engine.ReaDI.Tests" ) { }
}

[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class CrisAttribute : EngineAttribute
{
    public CrisAttribute() : base( "CK.Engine.ReaDI.Tests.CrisAttributeImpl, CK.Engine.ReaDI.Tests" ) { }
}

/// <summary>
/// On a method: the handler of a command.
/// </summary>
[AttributeUsage( AttributeTargets.Method, AllowMultiple = false, Inherited = false )]
public sealed class CommandHandlerAttribute : EngineAttribute
{
    public CommandHandlerAttribute() : base( "CK.Engine.ReaDI.Tests.CommandHandlerAttributeImpl, CK.Engine.ReaDI.Tests" ) { }
}

[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class PocoExchangeAttribute : EngineAttribute
{
    public PocoExchangeAttribute() : base( "CK.Engine.ReaDI.Tests.PocoExchangeAttributeImpl, CK.Engine.ReaDI.Tests" ) { }
}

[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class PocoJsonAttribute : EngineAttribute
{
    public PocoJsonAttribute() : base( "CK.Engine.ReaDI.Tests.PocoJsonAttributeImpl, CK.Engine.ReaDI.Tests" ) { }
}

[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class TypeScriptAttribute : EngineAttribute
{
    public TypeScriptAttribute() : base( "CK.Engine.ReaDI.Tests.TypeScriptAttributeImpl, CK.Engine.ReaDI.Tests" ) { }
}

[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class TypeScriptPackageAttribute : EngineAttribute
{
    public TypeScriptPackageAttribute() : base( "CK.Engine.ReaDI.Tests.TypeScriptPackageAttributeImpl, CK.Engine.ReaDI.Tests" ) { }
}

[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class NgAppAttribute : EngineAttribute
{
    public NgAppAttribute() : base( "CK.Engine.ReaDI.Tests.NgAppAttributeImpl, CK.Engine.ReaDI.Tests" ) { }
}

/// <summary>
/// A component of Angular is a package of the resource space of its target.
/// </summary>
[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class NgComponentAttribute : EngineAttribute
{
    public NgComponentAttribute() : base( "CK.Engine.ReaDI.Tests.NgComponentAttributeImpl, CK.Engine.ReaDI.Tests" ) { }
}

/// <summary>
/// A child attribute: it extends the <see cref="NgComponentAttribute"/> of the same type.
/// </summary>
[AttributeUsage( AttributeTargets.Class, AllowMultiple = true, Inherited = false )]
public sealed class NgProviderAttribute : ChildEngineAttribute<NgComponentAttribute>
{
    public NgProviderAttribute( string providerCode )
        : base( "CK.Engine.ReaDI.Tests.NgProviderAttributeImpl, CK.Engine.ReaDI.Tests" )
    {
        ProviderCode = providerCode;
    }

    public string ProviderCode { get; }
}

#endregion

#region The types of the packages

/// <summary>
/// Brings the parties.
/// </summary>
[AppIdentity]
public sealed class AppIdentityPackage { }

[Cris]
public sealed class CrisDirectory { }

/// <summary>
/// The serialization layer.
/// </summary>
[PocoExchange]
public sealed class PocoExchangeSupport { }

[PocoJson]
public sealed class PocoJsonSupport { }

/// <summary>
/// The "TypeScript" client feature.
/// </summary>
[TypeScript]
public sealed class TypeScriptClientFeature { }

/// <summary>
/// The "NgApp" client feature.
/// </summary>
[NgApp]
public sealed class NgAppClientFeature { }

// The TypeScript packages and their relations: the resource space of a target sorts them.

[EmbeddedResourceType]
[TypeScriptPackage]
public sealed class CrisAspNetPackage : IResourcePackage { }

[EmbeddedResourceType]
[TypeScriptPackage]
[Requires<CrisAspNetPackage>]
public sealed class AuthPackage : IResourcePackage { }

[EmbeddedResourceType]
[NgComponent]
[NgProvider( "provideLogin()" )]
[Package<AuthPackage>]
public sealed class LoginComponent : IResourcePackage { }

// Services with command handlers: the engine attribute is on the methods.

public interface ICreateUserCommand { }

public interface IDeleteUserCommand { }

public interface ICreateOrderCommand { }

public sealed class UserService
{
    [CommandHandler]
    public void Handle( ICreateUserCommand command ) { }

    [CommandHandler]
    public void Handle( IDeleteUserCommand command ) { }
}

public sealed class OrderService
{
    [CommandHandler]
    public void Handle( ICreateOrderCommand command ) { }
}

#endregion

#region The configuration models

/// <summary>
/// The configuration model of the "TypeScript" feature.
/// </summary>
public sealed class TypeScriptClientConfiguration
{
    public string? TargetProjectPath { get; init; }

    public bool InstallYarn { get; init; }
}

/// <summary>
/// The configuration model of the "NgApp" feature.
/// </summary>
public sealed class NgAppConfiguration
{
    public int DevServerPort { get; init; }
}

#endregion
