using CK.Core;
using CK.TypeCache;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// [CommandHandler] decorates a method: one handler object per decorated method.
/// </summary>
[ReaDI]
public sealed class CommandHandlerAttributeImpl : EngineAttributeImpl<CachedMethod, CommandHandlerAttribute>
{
    [ReaDI]
    public void Register( AppGenContext app, CrisTypeRegistry registry ) => registry.RegisterCommandHandler( DecoratedItem.ToStringWithDeclaringType() );
}
