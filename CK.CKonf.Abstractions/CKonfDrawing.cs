using CK.Core;
using System.Collections.Generic;

namespace CK.Setup;

/// <summary>
/// How a section is drawn in the architecture of the System (see <see cref="CKonfReport.Draw"/>): what it is, its text and
/// its items. The configurator draws it, a plugin knows nothing of the layout nor of the theme:
/// <list type="bullet">
///   <item>the section of a configurable real object is a node in its AppContext: its shape, its text and its items;</item>
///   <item>a section of a party or of a client is a badge on it: the icon of its shape (none when it is
///   <see cref="CKonfShape.Generic"/>) and its text. Its <see cref="Size"/> is ignored and its items are only listed.</item>
/// </list>
/// Never the content of a secret in a text (a connection string, even its development default): the logical names only.
/// </summary>
public sealed class CKonfDrawing
{
    readonly List<CKonfDrawingItem> _items;

    internal CKonfDrawing( CKonfShape shape, string text, CKonfSize size )
    {
        _items = new List<CKonfDrawingItem>();
        Shape = shape;
        Text = text;
        Size = size;
    }

    /// <summary>
    /// Gets the shape.
    /// </summary>
    public CKonfShape Shape { get; }

    /// <summary>
    /// Gets the text.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets the size of the shape: the importance of the thing in the architecture. The text keeps its size.
    /// </summary>
    public CKonfSize Size { get; }

    /// <summary>
    /// Gets the items, in the order of their addition.
    /// </summary>
    public IReadOnlyList<CKonfDrawingItem> Items => _items;

    /// <summary>
    /// Adds an item with the shape of this drawing: a database of a cluster.
    /// </summary>
    /// <param name="text">The text of the item.</param>
    /// <param name="detail">An optional detail.</param>
    /// <param name="path">The path that the item selects, null for the section.</param>
    public void AddItem( string text, string? detail = null, string? path = null ) => AddItem( Shape, text, detail, path );

    /// <summary>
    /// Adds an item with its own shape: this drawing is its container (a queue in a cloud).
    /// </summary>
    /// <param name="shape">The shape of the item.</param>
    /// <param name="text">The text of the item.</param>
    /// <param name="detail">An optional detail.</param>
    /// <param name="path">The path that the item selects, null for the section.</param>
    public void AddItem( CKonfShape shape, string text, string? detail = null, string? path = null )
    {
        Throw.CheckNotNullOrWhiteSpaceArgument( text );
        _items.Add( new CKonfDrawingItem( shape, text, detail, path ) );
    }
}

/// <summary>
/// An item of a <see cref="CKonfDrawing"/>.
/// </summary>
/// <param name="Shape">Its shape.</param>
/// <param name="Text">Its text.</param>
/// <param name="Detail">An optional detail.</param>
/// <param name="Path">The path that it selects, null for the section.</param>
public sealed record CKonfDrawingItem( CKonfShape Shape, string Text, string? Detail, string? Path );

/// <summary>
/// The shapes of a <see cref="CKonfDrawing"/>: generic notions, never a product (its name is the text of the drawing). A
/// configurator that doesn't know a shape draws it as <see cref="Generic"/>.
/// </summary>
public enum CKonfShape
{
    /// <summary>
    /// A simple box: how a real object without a plugin is drawn.
    /// </summary>
    Generic,

    /// <summary>
    /// A database, or a cluster of them when it has several items.
    /// </summary>
    Database,

    /// <summary>
    /// A cloud: the account of a cloud provider, usually with items of other shapes.
    /// </summary>
    Cloud,

    /// <summary>
    /// A process: an executable, a service of the system.
    /// </summary>
    Process,

    /// <summary>
    /// A mail server.
    /// </summary>
    MailServer,

    /// <summary>
    /// Something triggered or very fast: events, a function, a cache.
    /// </summary>
    Lightning,

    /// <summary>
    /// A message queue, a bus.
    /// </summary>
    Queue,

    /// <summary>
    /// Files or blobs: a folder, a share, a container.
    /// </summary>
    Storage,

    /// <summary>
    /// A key: a vault, a certificate, an identity provider.
    /// </summary>
    Key,

    /// <summary>
    /// A clock: a scheduler, recurring jobs.
    /// </summary>
    Clock,

    /// <summary>
    /// The web: a URL, an external HTTP API.
    /// </summary>
    Web
}

/// <summary>
/// The size of the shape of a <see cref="CKonfDrawing"/>.
/// </summary>
public enum CKonfSize
{
    /// <summary>
    /// A discreet shape.
    /// </summary>
    Small,

    /// <summary>
    /// The default size.
    /// </summary>
    Medium,

    /// <summary>
    /// A shape that stands out.
    /// </summary>
    Big
}
