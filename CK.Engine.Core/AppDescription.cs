using CK.Core;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CK.Setup;

/// <summary>
/// What the engines computed for an App, for the tools: a product of the App that the engine handlers complete with
/// their named sections. The App builder writes it after a successful run: the JSON of the sections in the
/// "architecture.json" of the host, their Markdown in its "architecture.md".
/// <para>
/// An action that takes it is a contributor: it adds its section (the Cris engine adds "Cris": the commands and their
/// handlers). An action that takes <c>Closed&lt;AppDescription&gt;</c> reads it once every contributor is done. The
/// sections are ordered by their name (the order of the contributors is not a contract): the files are deterministic.
/// Never a secret value, a date or a path of the build machine.
/// </para>
/// </summary>
public sealed class AppDescription
{
    readonly SortedList<string, Section> _sections = new( StringComparer.Ordinal );
    readonly ReadOnlyCollection<Section> _view;

    internal AppDescription()
    {
        // A live view of the values.
        _view = new ReadOnlyCollection<Section>( _sections.Values );
    }

    /// <summary>
    /// A section of the description.
    /// </summary>
    /// <param name="Name">The name of the section: its key in the "architecture.json".</param>
    /// <param name="Content">Its JSON content.</param>
    /// <param name="Title">The title of its Markdown section (a level 2 heading).</param>
    /// <param name="Markdown">Its Markdown content (its headings at level 3 or below).</param>
    public sealed record Section( string Name, JsonNode Content, string Title, string Markdown );

    /// <summary>
    /// Gets the sections, ordered by their name.
    /// </summary>
    public IReadOnlyList<Section> Sections => _view;

    /// <summary>
    /// Finds a section by its name.
    /// </summary>
    /// <param name="name">The name of the section.</param>
    /// <returns>The section or null.</returns>
    public Section? Find( string name ) => _sections.TryGetValue( name, out var s ) ? s : null;

    /// <summary>
    /// Adds a section. A name is unique: a second section with the same name is an error.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="name">The name of the section: its key in the "architecture.json".</param>
    /// <param name="content">Its JSON content (it must not belong to another node).</param>
    /// <param name="title">The title of its Markdown section (a level 2 heading).</param>
    /// <param name="markdown">Its Markdown content (its headings at level 3 or below).</param>
    /// <returns>True on success, false on error (an error is logged).</returns>
    public bool Add( IActivityMonitor monitor, string name, JsonNode content, string title, string markdown )
    {
        Throw.CheckNotNullArgument( monitor );
        Throw.CheckNotNullOrWhiteSpaceArgument( name );
        Throw.CheckNotNullArgument( content );
        Throw.CheckNotNullOrWhiteSpaceArgument( title );
        Throw.CheckNotNullArgument( markdown );
        if( _sections.ContainsKey( name ) )
        {
            monitor.Error( $"The description of the App already has a section '{name}'." );
            return false;
        }
        _sections.Add( name, new Section( name, content, title, markdown ) );
        return true;
    }

    /// <summary>
    /// Gets the "architecture.json" text: an object with a property per section, in their order, indented, ending
    /// with a new line.
    /// </summary>
    /// <returns>The JSON text.</returns>
    public string ToJsonString()
    {
        var o = new JsonObject( _sections.Values.Select( s => KeyValuePair.Create( s.Name, (JsonNode?)s.Content.DeepClone() ) ) );
        return o.ToJsonString( _writeOptions ) + Environment.NewLine;
    }

    // As the "appsettings.json": readable generic names (List<T>), not escaped.
    static readonly JsonSerializerOptions _writeOptions = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
}
