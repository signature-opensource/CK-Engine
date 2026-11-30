namespace CK.Engine.ReaDI;

/// <summary>
/// Parameter of an action that is called first in each instance of the scope <typeparamref name="T"/>, before
/// its main actions.
/// </summary>
/// <typeparam name="T">The scope type.</typeparam>
public readonly struct Starting<T> where T : class
{
    readonly T _value;

    internal Starting( T value ) => _value = value;

    /// <summary>
    /// Gets the scope instance.
    /// </summary>
    public T Value => _value;
}

/// <summary>
/// Parameter of an action that is called in each instance of the scope <typeparamref name="T"/> once its main
/// actions and its child scopes are done, when nothing failed.
/// <para>
/// With <c>ResPackage</c>, it is the package of the action (the one of the decorated type of its handler object in
/// the resource space): the action is called after the packages that its package contains. An action that takes
/// its <c>ResPackage</c> directly is called before them.
/// </para>
/// </summary>
/// <typeparam name="T">The scope type, or <c>ResPackage</c>.</typeparam>
public readonly struct Ending<T> where T : class
{
    readonly T _value;

    internal Ending( T value ) => _value = value;

    /// <summary>
    /// Gets the scope instance, or the package of the action.
    /// </summary>
    public T Value => _value;
}

/// <summary>
/// Parameter of an action that is called instead of the <see cref="Ending{T}"/> and <see cref="Closed{T}"/> ones
/// when something failed in an instance of the scope <typeparamref name="T"/>. Such an action takes optional
/// products only.
/// </summary>
/// <typeparam name="T">The scope type.</typeparam>
public readonly struct OnError<T> where T : class
{
    readonly T _value;

    internal OnError( T value ) => _value = value;

    /// <summary>
    /// Gets the scope instance.
    /// </summary>
    public T Value => _value;
}

/// <summary>
/// "Nobody else acts on it anymore": the parameter of the action that concludes a <typeparamref name="T"/>.
/// <list type="bullet">
///   <item>
///   When <typeparamref name="T"/> is a scope type, the action is called last in each instance of the scope, after
///   its <see cref="Ending{T}"/> actions. It returns nothing.
///   </item>
///   <item>
///   When <typeparamref name="T"/> is a product (a builder), the action is called once every action that takes the
///   product has been called. What it returns, if anything, is the finished product. The action names its scope by
///   its scope parameter, as every action does.
///   </item>
/// </list>
/// In one scope instance, a <typeparamref name="T"/> is closed by one action.
/// </summary>
/// <typeparam name="T">The scope type or the product type.</typeparam>
public readonly struct Closed<T> where T : class
{
    readonly T _value;

    internal Closed( T value ) => _value = value;

    /// <summary>
    /// Gets the scope instance or the product.
    /// </summary>
    public T Value => _value;
}
