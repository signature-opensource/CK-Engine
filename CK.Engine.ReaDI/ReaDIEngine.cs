using CK.Core;
using CK.TypeCache;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace CK.Engine.ReaDI;

/// <summary>
/// Calls the <see cref="ReaDIAttribute"/> methods (the actions) of its handlers when what their parameters require
/// is available: there is no orchestration code, only actions and what they return for the other actions.
/// <para>
/// The handlers are the objects given by the host and the implementations of the engine attributes
/// (<see cref="EngineAttributeImpl"/>) that decorate the types of the run and their public members. Only the classes
/// that carry <see cref="ReaDIAttribute"/> are handlers.
/// </para>
/// </summary>
public sealed class ReaDIEngine
{
    readonly GlobalTypeCache _typeCache;
    readonly object _rootScope;
    readonly List<object> _handlers;
    readonly List<ICachedType> _types;
    readonly List<string> _calls;

    /// <summary>
    /// Initializes a new engine.
    /// </summary>
    /// <param name="typeCache">The type cache.</param>
    /// <param name="rootScope">The instance of the root scope.</param>
    /// <param name="handlers">The handlers of the host, in their order: objects whose class carries <see cref="ReaDIAttribute"/>.</param>
    /// <param name="types">The types of the run: the implementations of their engine attributes are handlers.</param>
    public ReaDIEngine( GlobalTypeCache typeCache, object rootScope, IEnumerable<object> handlers, IEnumerable<ICachedType> types )
    {
        Throw.CheckNotNullArgument( typeCache );
        Throw.CheckNotNullArgument( rootScope );
        Throw.CheckNotNullArgument( handlers );
        Throw.CheckNotNullArgument( types );
        _typeCache = typeCache;
        _rootScope = rootScope;
        _handlers = handlers.ToList();
        _types = types.ToList();
        _calls = new List<string>();
    }

    /// <summary>
    /// Gets or sets whether the checks that cost a scan are done: a non public method that carries
    /// <see cref="ReaDIAttribute"/>, a <see cref="ReaDIAttribute"/> method in a class that doesn't carry it.
    /// Defaults to false.
    /// </summary>
    public bool DebugMode { get; set; }

    /// <summary>
    /// Gets the calls of the last <see cref="RunAsync(IActivityMonitor)"/>, in their order: one line per scope
    /// instance and per call, indented by the depth of its scope.
    /// </summary>
    public IReadOnlyList<string> Calls => _calls;

    /// <summary>
    /// Runs the root scope: its actions, then its child scopes, down to the last one.
    /// </summary>
    /// <param name="monitor">The monitor.</param>
    /// <returns>True on success, false if an error has been logged.</returns>
    public async Task<bool> RunAsync( IActivityMonitor monitor )
    {
        _calls.Clear();
        var plan = Plan.Create( monitor, _typeCache, _rootScope, _handlers, _types, DebugMode );
        if( plan == null ) return false;
        return await new Runner( plan, _calls, DebugMode ).RunAsync( monitor, _rootScope ).ConfigureAwait( false );
    }
}
