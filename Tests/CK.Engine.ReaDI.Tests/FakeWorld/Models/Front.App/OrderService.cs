namespace CK.Engine.ReaDI.Tests;

public sealed class OrderService
{
    [CommandHandler]
    public void Handle( ICreateOrderCommand command ) { }
}
