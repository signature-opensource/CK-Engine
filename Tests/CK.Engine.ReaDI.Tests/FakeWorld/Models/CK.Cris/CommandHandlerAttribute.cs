using CK.Core;
using System;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// On a method: the handler of a command.
/// </summary>
[AttributeUsage( AttributeTargets.Method, AllowMultiple = false, Inherited = false )]
public sealed class CommandHandlerAttribute : EngineAttribute
{
    public CommandHandlerAttribute()
        : base( "CK.Engine.ReaDI.Tests.CommandHandlerAttributeImpl, CK.Engine.ReaDI.Tests" )
    {
    }
}
