using CK.Core;
using System;

namespace CK.Setup;

/// <summary>
/// A section of the configuration of an App that a <see cref="ICKonfSectionAnalyzer"/> analyzes: the value of a
/// configuration model, in the view that the configurator edits (the central configuration or a deployment, merged).
/// </summary>
public sealed class CKonfSection
{
    /// <summary>
    /// Initializes a new section.
    /// </summary>
    /// <param name="value">The value of the section (its <see cref="ImmutableConfigurationSection.Path"/> is the path of the section).</param>
    /// <param name="model">The configuration model of the section.</param>
    /// <param name="owner">The enclosing section that has a model, if any.</param>
    /// <param name="app">The App that reads the section.</param>
    public CKonfSection( ImmutableConfigurationSection value, Type model, CKonfSection? owner, ICKonfApp app )
    {
        Throw.CheckNotNullArgument( value );
        Throw.CheckNotNullArgument( model );
        Throw.CheckNotNullArgument( app );
        Value = value;
        Model = model;
        Owner = owner;
        App = app;
    }

    /// <summary>
    /// Gets the path of the section (the path of the <see cref="Value"/>): the problems and the entries of a report are
    /// on this path or below it.
    /// </summary>
    public string Path => Value.Path;

    /// <summary>
    /// Gets the value of the section.
    /// </summary>
    public ImmutableConfigurationSection Value { get; }

    /// <summary>
    /// Gets the configuration model of the section.
    /// </summary>
    public Type Model { get; }

    /// <summary>
    /// Gets the enclosing section that has a model: the frontier of a client (a <c>CK.Cris.CrisFrontierConfiguration</c>)
    /// is in the section of its "Cris" client feature (a <c>CK.Cris.CrisClientConfiguration</c>). Null when no enclosing
    /// section has a model.
    /// </summary>
    public CKonfSection? Owner { get; }

    /// <summary>
    /// Gets the App that reads the section.
    /// </summary>
    public ICKonfApp App { get; }

    /// <summary>
    /// Returns the path and the model.
    /// </summary>
    /// <returns>A readable string.</returns>
    public override string ToString() => $"'{Path}' ({Model.Name})";
}
