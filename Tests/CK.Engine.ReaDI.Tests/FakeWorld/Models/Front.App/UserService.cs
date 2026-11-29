namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// A service with command handlers: the engine attribute is on the methods.
/// </summary>
public sealed class UserService
{
    [CommandHandler]
    public void Handle( ICreateUserCommand command ) { }

    [CommandHandler]
    public void Handle( IDeleteUserCommand command ) { }
}
