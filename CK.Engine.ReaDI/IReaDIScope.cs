using CK.TypeCache;

namespace CK.Engine.ReaDI;

/// <summary>
/// A scope instance answers one question: is this type one of mine?
/// <para>
/// The implementation of an engine attribute is called in a scope instance only when the instance, and its outer
/// instances, contain the type that it decorates (for a member: the type that declares it).
/// </para>
/// <para>
/// The root scope instance (the one given to the <see cref="ReaDIEngine"/>) may implement this interface: when it
/// doesn't, it contains every type.
/// </para>
/// </summary>
public interface IReaDIScope
{
    /// <summary>
    /// Gets whether a type belongs to this scope instance.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>True if this scope instance contains the type.</returns>
    bool Contains( ICachedType type );
}

/// <summary>
/// Declares a scope type and its parent: a level of the run, with one instance per thing of that level.
/// A scope type has one parent and can't be under itself.
/// <para>
/// The instances of a scope type are given by an opener: an action of the parent scope whose return type is a
/// collection of this scope type.
/// </para>
/// </summary>
/// <typeparam name="TParent">The parent scope type.</typeparam>
public interface IReaDIScope<TParent> : IReaDIScope where TParent : class
{
}
