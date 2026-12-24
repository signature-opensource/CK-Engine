using CK.Core;
using System.Collections.Generic;

namespace CK.Setup;

/// <summary>
/// What the analyzers of a section find: the meaning of its entries, its problems and its previews. The configurator shows
/// them with the section (a specific editor knows the kinds and the groups, the generic one shows them as they are) and
/// applies the fixes.
/// </summary>
public sealed class CKonfReport
{
    /// <summary>
    /// The fix that adds its <see cref="CKonfProblem.FixArgument"/> to the array of the problem's path: "AddEntry".
    /// </summary>
    public const string AddEntryFix = "AddEntry";

    /// <summary>
    /// The fix that removes the entry of the problem's path (an item of an array, a property of an object): "RemoveEntry".
    /// </summary>
    public const string RemoveEntryFix = "RemoveEntry";

    /// <summary>
    /// The fix that sets its <see cref="CKonfProblem.FixArgument"/> (a JSON value) at the problem's path: "SetValue".
    /// </summary>
    public const string SetValueFix = "SetValue";

    readonly List<CKonfEntry> _entries;
    readonly List<CKonfProblem> _problems;
    readonly List<CKonfPreviewItem> _previews;

    /// <summary>
    /// Initializes a new empty report.
    /// </summary>
    public CKonfReport()
    {
        _entries = new List<CKonfEntry>();
        _problems = new List<CKonfProblem>();
        _previews = new List<CKonfPreviewItem>();
    }

    /// <summary>
    /// Gets the entries, in the order of their addition.
    /// </summary>
    public IReadOnlyList<CKonfEntry> Entries => _entries;

    /// <summary>
    /// Gets the problems, in the order of their addition.
    /// </summary>
    public IReadOnlyList<CKonfProblem> Problems => _problems;

    /// <summary>
    /// Gets the items of the previews, in the order of their addition.
    /// </summary>
    public IReadOnlyList<CKonfPreviewItem> Previews => _previews;

    /// <summary>
    /// Gets how the section is drawn, null when no analyzer draws it (see <see cref="Draw"/>).
    /// </summary>
    public CKonfDrawing? Drawing { get; private set; }

    /// <summary>
    /// Gets whether an error has been added.
    /// </summary>
    public bool HasError => _problems.Exists( p => p.Level == LogLevel.Error );

    /// <summary>
    /// Says what an entry of the section is.
    /// </summary>
    /// <param name="path">The path of the entry ("...:Types:2").</param>
    /// <param name="kind">What it is, for the editor ("Name", "Assembly", "Type").</param>
    /// <param name="detail">An optional text for the user (the command that a type names...).</param>
    /// <param name="state">Whether the entry is known.</param>
    public void AddEntry( string path, string kind, string? detail = null, CKonfEntryState state = CKonfEntryState.Known )
    {
        Throw.CheckNotNullOrWhiteSpaceArgument( path );
        Throw.CheckNotNullOrWhiteSpaceArgument( kind );
        _entries.Add( new CKonfEntry( path, kind, detail, state ) );
    }

    /// <summary>
    /// Refines the state of an entry that an upstream analyzer added (<see cref="AddEntry"/>): its kind and its detail
    /// stay (an <c>[Internal]</c> command is a known type, refused in the frontier of a client).
    /// </summary>
    /// <param name="path">The path of the entry.</param>
    /// <param name="state">Its new state.</param>
    /// <returns>True when the path has an entry, false otherwise.</returns>
    public bool SetEntryState( string path, CKonfEntryState state )
    {
        Throw.CheckNotNullOrWhiteSpaceArgument( path );
        int idx = _entries.FindIndex( e => e.Path == path );
        if( idx < 0 ) return false;
        _entries[idx] = _entries[idx] with { State = state };
        return true;
    }

    /// <summary>
    /// Adds a problem.
    /// </summary>
    /// <param name="path">The path of the problem (the section, an entry, or a value below it).</param>
    /// <param name="level">The level: <see cref="LogLevel.Error"/>, <see cref="LogLevel.Warn"/> or <see cref="LogLevel.Info"/>.</param>
    /// <param name="message">The message.</param>
    /// <param name="fix">The optional fix: <see cref="AddEntryFix"/>, <see cref="RemoveEntryFix"/> or <see cref="SetValueFix"/>.</param>
    /// <param name="fixArgument">The argument of the fix.</param>
    public void AddProblem( string path, LogLevel level, string message, string? fix = null, string? fixArgument = null )
    {
        Throw.CheckNotNullOrWhiteSpaceArgument( path );
        Throw.CheckArgument( level is LogLevel.Error or LogLevel.Warn or LogLevel.Info );
        Throw.CheckNotNullOrWhiteSpaceArgument( message );
        _problems.Add( new CKonfProblem( path, level, message, fix, fixArgument ) );
    }

    /// <summary>
    /// Adds an item to a preview: what the section means once compiled (the commands that a frontier lets its owner send...).
    /// </summary>
    /// <param name="group">The name of the preview ("Commands"), for the editor.</param>
    /// <param name="text">The text of the item.</param>
    /// <param name="detail">An optional detail.</param>
    /// <param name="path">The path that the fix applies to, if the item has a fix.</param>
    /// <param name="fix">The optional fix (see <see cref="AddProblem"/>).</param>
    /// <param name="fixArgument">The argument of the fix.</param>
    public void AddPreview( string group, string text, string? detail = null, string? path = null, string? fix = null, string? fixArgument = null )
    {
        Throw.CheckNotNullOrWhiteSpaceArgument( group );
        Throw.CheckNotNullOrWhiteSpaceArgument( text );
        Throw.CheckArgument( "A fix needs a path.", fix == null || path != null );
        _previews.Add( new CKonfPreviewItem( group, text, detail, path, fix, fixArgument ) );
    }

    /// <summary>
    /// Removes the items of a preview: an analyzer that knows better than an upstream one what the section means once
    /// compiled replaces its preview (the commands of the frontier of a client are its public ones only).
    /// </summary>
    /// <param name="group">The name of the preview.</param>
    /// <returns>The number of removed items.</returns>
    public int RemovePreviews( string group )
    {
        Throw.CheckNotNullOrWhiteSpaceArgument( group );
        return _previews.RemoveAll( p => p.Group == group );
    }

    /// <summary>
    /// Draws the section in the architecture of the System: the placement (a node or a badge) comes from the section, see
    /// <see cref="CKonfDrawing"/>. It replaces the <see cref="Drawing"/> of an upstream analyzer, if any: a downstream one
    /// knows better.
    /// </summary>
    /// <param name="shape">The shape.</param>
    /// <param name="text">The text ("SQL Server").</param>
    /// <param name="size">The size of the shape.</param>
    /// <returns>The drawing, to add its items.</returns>
    public CKonfDrawing Draw( CKonfShape shape, string text, CKonfSize size = CKonfSize.Medium )
    {
        Throw.CheckNotNullOrWhiteSpaceArgument( text );
        return Drawing = new CKonfDrawing( shape, text, size );
    }
}

/// <summary>
/// Whether an entry is known (see <see cref="CKonfReport.AddEntry"/>).
/// </summary>
public enum CKonfEntryState
{
    /// <summary>
    /// The entry is known.
    /// </summary>
    Known,

    /// <summary>
    /// The entry is unknown (an unknown name, a type that is not in the App): a problem says why.
    /// </summary>
    Unknown,

    /// <summary>
    /// The entry is known but refused here (an [Internal] command in the frontier of a client): a problem says why.
    /// </summary>
    Refused
}

/// <summary>
/// What an entry of a section is (see <see cref="CKonfReport.AddEntry"/>).
/// </summary>
/// <param name="Path">The path of the entry.</param>
/// <param name="Kind">What it is, for the editor.</param>
/// <param name="Detail">An optional text for the user.</param>
/// <param name="State">Whether it is known.</param>
public sealed record CKonfEntry( string Path, string Kind, string? Detail, CKonfEntryState State );

/// <summary>
/// A problem of a section (see <see cref="CKonfReport.AddProblem"/>).
/// </summary>
/// <param name="Path">The path of the problem.</param>
/// <param name="Level">Its level.</param>
/// <param name="Message">Its message.</param>
/// <param name="Fix">Its optional fix.</param>
/// <param name="FixArgument">The argument of the fix.</param>
public sealed record CKonfProblem( string Path, LogLevel Level, string Message, string? Fix, string? FixArgument );

/// <summary>
/// An item of a preview (see <see cref="CKonfReport.AddPreview"/>).
/// </summary>
/// <param name="Group">The name of its preview.</param>
/// <param name="Text">Its text.</param>
/// <param name="Detail">An optional detail.</param>
/// <param name="Path">The path of its fix.</param>
/// <param name="Fix">Its optional fix.</param>
/// <param name="FixArgument">The argument of the fix.</param>
public sealed record CKonfPreviewItem( string Group, string Text, string? Detail, string? Path, string? Fix, string? FixArgument );
