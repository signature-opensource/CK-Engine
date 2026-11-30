using CK.Core;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace CK.Engine.ReaDI;

/// <summary>
/// One instance of a scope type during the run: the handlers that apply to it and the products returned in it.
/// </summary>
sealed class ScopeInstance
{
    public ScopeInstance( ScopeType type, object instance, ScopeInstance? parent, List<Handler> handlers )
    {
        Type = type;
        Instance = instance;
        Parent = parent;
        Handlers = handlers;
        Products = new Dictionary<Type, object>();
        Name = parent == null ? "the root scope" : $"'{instance}'";
    }

    public ScopeType Type { get; }

    public object Instance { get; }

    public ScopeInstance? Parent { get; }

    /// <summary>
    /// The handlers that apply to this instance, in the default order.
    /// </summary>
    public List<Handler> Handlers { get; }

    public Dictionary<Type, object> Products { get; }

    public string Name { get; }

    public object FindScope( Type scopeType )
    {
        for( ScopeInstance? s = this; s != null; s = s.Parent )
        {
            if( s.Type.Type == scopeType ) return s.Instance;
        }
        throw new InvalidOperationException( $"Scope '{scopeType.Name}' is not an outer scope of {Name}." );
    }

    public bool TryFindProduct( Type productType, out object? product )
    {
        for( ScopeInstance? s = this; s != null; s = s.Parent )
        {
            if( s.Products.TryGetValue( productType, out product ) ) return true;
        }
        product = null;
        return false;
    }
}

enum NodeState
{
    Pending,
    Done,
    Failed,
    Skipped
}

/// <summary>
/// One call to make in a scope instance: an action on a handler object (or a static action).
/// </summary>
sealed class Node
{
    public Node( ActionDef action, Handler handler )
    {
        Action = action;
        Handler = handler;
        Deps = new HashSet<Node>();
        Name = action.IsStatic
                ? $"{action.Class.DisplayName}.{action.Method.Name}"
                : $"{handler.Name}.{action.Method.Name}";
    }

    public ActionDef Action { get; }

    /// <summary>
    /// The handler object. For a static action, the first handler object of its class that applies (its place
    /// in the default order).
    /// </summary>
    public Handler Handler { get; }

    /// <summary>
    /// The calls that must be done before this one.
    /// </summary>
    public HashSet<Node> Deps { get; }

    public NodeState State { get; set; }

    /// <summary>
    /// The scope instances that an opener returned.
    /// </summary>
    public List<object>? Opened { get; set; }

    public string Name { get; }

    /// <summary>
    /// The default order: it only makes the run deterministic.
    /// </summary>
    public static int DefaultOrder( Node x, Node y )
    {
        int cmp = x.Handler.Index.CompareTo( y.Handler.Index );
        if( cmp == 0 ) cmp = StringComparer.Ordinal.Compare( x.Action.Method.Name, y.Action.Method.Name );
        if( cmp == 0 ) cmp = StringComparer.Ordinal.Compare( x.Action.Signature, y.Action.Signature );
        return cmp;
    }

    public override string ToString() => Name;
}

sealed class Runner
{
    readonly Plan _plan;
    readonly List<string> _calls;
    readonly bool _debugMode;
    readonly Dictionary<Type, ConstructorInfo> _markerConstructors;

    static readonly Step[] _stepsBeforeChildren = [Step.Starting, Step.Main];

    public Runner( Plan plan, List<string> calls, bool debugMode )
    {
        _plan = plan;
        _calls = calls;
        _debugMode = debugMode;
        _markerConstructors = new Dictionary<Type, ConstructorInfo>();
    }

    public Task<bool> RunAsync( IActivityMonitor monitor, object root )
    {
        var handlers = _plan.Handlers.Where( h => Applies( root, h ) ).ToList();
        return RunInstanceAsync( monitor, new ScopeInstance( _plan.RootScope, root, null, handlers ) );
    }

    static bool Applies( object scopeInstance, Handler h )
    {
        return h.DecoratedType == null
               || scopeInstance is not IReaDIScope scope
               || scope.Contains( h.DecoratedType );
    }

    async Task<bool> RunInstanceAsync( IActivityMonitor monitor, ScopeInstance s )
    {
        if( s.Parent != null ) _calls.Add( new string( ' ', 2 * (s.Type.Depth - 1) ) + s.Instance.ToString() );
        using var _ = monitor.OpenInfo( s.Parent == null ? "Running the root scope." : $"Running {s.Name}." );
        var nodes = BuildNodes( s );
        // What depends on who applies is checked before any call in the instance.
        if( !CheckInstance( monitor, s, nodes ) ) return false;

        bool success = await RunStepAsync( monitor, s, nodes, Step.Starting ).ConfigureAwait( false )
                       && await RunStepAsync( monitor, s, nodes, Step.Main ).ConfigureAwait( false )
                       && await RunChildrenAsync( monitor, s, nodes ).ConfigureAwait( false )
                       && await RunStepAsync( monitor, s, nodes, Step.AfterChildren ).ConfigureAwait( false );
        if( !success )
        {
            await RunOnErrorAsync( monitor, s, nodes ).ConfigureAwait( false );
            return false;
        }
        // A failure in the Ending<S> or the Closed<S> step is not followed by OnError<S>.
        return await RunStepAsync( monitor, s, nodes, Step.Ending ).ConfigureAwait( false )
               && await RunStepAsync( monitor, s, nodes, Step.Closed ).ConfigureAwait( false );
    }

    static List<Node> BuildNodes( ScopeInstance s )
    {
        var nodes = new List<Node>();
        foreach( var byClass in s.Handlers.GroupBy( h => h.Class ) )
        {
            foreach( var a in byClass.Key.Actions )
            {
                if( a.Scope != s.Type ) continue;
                if( a.IsStatic )
                {
                    // A static action is called once: there is no "this" to tell the calls apart.
                    nodes.Add( new Node( a, byClass.First() ) );
                }
                else
                {
                    foreach( var h in byClass ) nodes.Add( new Node( a, h ) );
                }
            }
        }
        nodes.Sort( Node.DefaultOrder );
        return nodes;
    }

    static int Rank( Step step ) => step switch
    {
        Step.Starting => 0,
        Step.Main => 1,
        Step.AfterChildren => 2,
        Step.Ending => 3,
        _ => 4
    };

    bool CheckInstance( IActivityMonitor monitor, ScopeInstance s, List<Node> nodes )
    {
        bool success = true;
        void Error( string message )
        {
            monitor.Error( message );
            success = false;
        }

        // In one scope instance, a product is returned once, a scope type is opened once, a product is closed once.
        foreach( var g in nodes.Where( n => n.Action.ProductType != null ).GroupBy( n => n.Action.ProductType! ).Where( g => g.Count() > 1 ) )
        {
            Error( $"A '{g.Key.Name}' is returned {g.Count()} times in {s.Name}: by {g.Select( n => $"'{n.Name}'" ).Concatenate( " and " )}. In one scope instance, a product is returned once." );
        }
        foreach( var g in nodes.Where( n => n.Action.OpenedScope != null ).GroupBy( n => n.Action.OpenedScope! ).Where( g => g.Count() > 1 ) )
        {
            Error( $"The scope '{g.Key}' is opened {g.Count()} times in {s.Name}: by {g.Select( n => $"'{n.Name}'" ).Concatenate( " and " )}. In one scope instance, a scope type is opened once." );
        }
        foreach( var g in nodes.Where( n => n.Action.ClosedProduct != null ).GroupBy( n => n.Action.ClosedProduct! ).Where( g => g.Count() > 1 ) )
        {
            Error( $"A '{g.Key.Name}' is closed {g.Count()} times in {s.Name}: by {g.Select( n => $"'{n.Name}'" ).Concatenate( " and " )}. In one scope instance, a product is closed once." );
        }
        var closers = nodes.Where( n => n.Action.Step == Step.Closed ).ToList();
        if( closers.Count > 1 )
        {
            Error( $"{s.Name} is closed {closers.Count} times: by {closers.Select( n => $"'{n.Name}'" ).Concatenate( " and " )}. A scope instance is closed by one action." );
        }
        if( !success ) return false;

        var producers = nodes.Where( n => n.Action.ProductType != null ).ToDictionary( n => n.Action.ProductType! );
        foreach( var n in nodes )
        {
            bool isOnError = n.Action.Step == Step.OnError;
            foreach( var p in n.Action.Parameters )
            {
                if( p.Kind == ParamKind.Product )
                {
                    if( producers.TryGetValue( p.Type, out var producer ) )
                    {
                        // An OnError<S> action takes what exists.
                        if( isOnError ) continue;
                        if( producer == n )
                        {
                            Error( $"'{n.Name}' takes the '{p.Type.Name}' that it returns." );
                        }
                        else if( Rank( producer.Action.Step ) > Rank( n.Action.Step ) )
                        {
                            Error( $"'{n.Name}' takes a '{p.Type.Name}' that '{producer.Name}' returns in a later step of {s.Name}." );
                        }
                        else
                        {
                            n.Deps.Add( producer );
                        }
                    }
                    else if( s.Parent != null && s.Parent.TryFindProduct( p.Type, out _ ) )
                    {
                        // A product of an outer scope.
                    }
                    else if( !p.Optional )
                    {
                        Error( $"'{n.Name}' needs a '{p.Type.Name}': nothing returns it in {s.Name}." );
                    }
                }
                else if( p.Kind == ParamKind.ClosedProduct )
                {
                    if( !producers.TryGetValue( p.Type, out var producer ) )
                    {
                        Error( $"'{n.Name}' closes a '{p.Type.Name}': nothing returns it in {s.Name}." );
                        continue;
                    }
                    // Taking a builder is contributing: the closing waits for everyone that takes it.
                    foreach( var c in nodes )
                    {
                        if( c == n || c.Action.Step == Step.OnError ) continue;
                        if( c == producer || c.Action.Takes( p.Type ) )
                        {
                            if( Rank( c.Action.Step ) > Rank( n.Action.Step ) )
                            {
                                Error( $"'{n.Name}' closes the '{p.Type.Name}' of {s.Name} before '{c.Name}', that is called in a later step." );
                            }
                            else
                            {
                                n.Deps.Add( c );
                            }
                        }
                    }
                }
            }
        }
        if( !success ) return false;

        // The order of a resource space that comes from an outer scope.
        if( s.Parent != null && s.Parent.TryFindProduct( typeof( ResSpaceData ), out var data ) )
        {
            AddSpaceOrder( nodes, (ResSpaceData)data! );
        }

        // Cycles.
        foreach( var step in new[] { Step.Starting, Step.Main, Step.AfterChildren, Step.Ending, Step.Closed } )
        {
            var remaining = nodes.Where( n => n.Action.Step == step && n.Action.OpenedScope == null ).ToHashSet();
            bool progress = true;
            while( remaining.Count > 0 && progress )
            {
                progress = false;
                foreach( var n in remaining.ToList() )
                {
                    if( !n.Deps.Any( remaining.Contains ) )
                    {
                        remaining.Remove( n );
                        progress = true;
                    }
                }
            }
            if( remaining.Count > 0 )
            {
                Error( $"Cycle in {s.Name}: {DescribeWaiting( remaining )}." );
            }
        }
        return success;
    }

    static string DescribeWaiting( IEnumerable<Node> waiting )
    {
        var set = waiting as HashSet<Node> ?? waiting.ToHashSet();
        return set.OrderBy( n => n.Handler.Index )
                  .Select( n => $"'{n.Name}' waits for {n.Deps.Where( d => set.Contains( d ) || d.State != NodeState.Done ).Select( d => $"'{d.Name}'" ).Concatenate( " and " )}" )
                  .Concatenate( "; " );
    }

    /// <summary>
    /// An action that takes a ResSpaceData is called in the order of its packages: among the handler objects whose
    /// decorated type is a package of that space, whatever their class. The calls on a package wait for the calls
    /// on the previous one.
    /// <para>
    /// The position of a package is its head (<see cref="ResPackage.Resources"/>): a package is called before the
    /// packages that it contains, like the main actions of a scope instance are called before its child scopes.
    /// </para>
    /// </summary>
    static void AddSpaceOrder( IEnumerable<Node> nodes, ResSpaceData data )
    {
        var index = data.CoreData.PackageIndex;
        var concerned = nodes.Where( n => n.State == NodeState.Pending
                                          && !n.Action.IsStatic
                                          && n.Action.Step != Step.OnError
                                          && n.Handler.DecoratedType != null
                                          && n.Action.Takes( typeof( ResSpaceData ) ) )
                             .Select( n => (Node: n, Package: index.GetValueOrDefault( n.Handler.DecoratedType! )) )
                             .Where( x => x.Package != null );
        foreach( var byStep in concerned.GroupBy( x => x.Node.Action.Step ) )
        {
            List<Node>? previous = null;
            foreach( var byPackage in byStep.GroupBy( x => x.Package!.Resources.Index ).OrderBy( g => g.Key ) )
            {
                var current = byPackage.Select( x => x.Node ).ToList();
                if( previous != null )
                {
                    foreach( var n in current ) n.Deps.UnionWith( previous );
                }
                previous = current;
            }
        }
    }

    async Task<bool> RunStepAsync( IActivityMonitor monitor, ScopeInstance s, List<Node> nodes, Step step )
    {
        // The nodes are in the default order: the next call is the first one whose needs are satisfied.
        var pending = nodes.Where( n => n.Action.Step == step && n.Action.OpenedScope == null ).ToList();
        bool failed = false;
        while( pending.Count > 0 )
        {
            // The calls that depend on a failed one are not made.
            bool skipped;
            do
            {
                skipped = false;
                for( int i = 0; i < pending.Count; i++ )
                {
                    var n = pending[i];
                    var cause = n.Deps.FirstOrDefault( d => d.State is NodeState.Failed or NodeState.Skipped );
                    if( cause != null )
                    {
                        n.State = NodeState.Skipped;
                        pending.RemoveAt( i-- );
                        skipped = true;
                        monitor.Warn( cause.State == NodeState.Failed
                                        ? $"'{n.Name}' is not called in {s.Name}: '{cause.Name}' failed."
                                        : $"'{n.Name}' is not called in {s.Name}: '{cause.Name}' has not been called." );
                    }
                }
            }
            while( skipped );
            if( pending.Count == 0 ) break;

            var next = pending.FirstOrDefault( n => n.Deps.All( d => d.State == NodeState.Done ) );
            if( next == null )
            {
                // The order of a resource space, known when it is returned, can close a cycle.
                monitor.Error( $"Cycle in {s.Name}: {DescribeWaiting( pending )}." );
                foreach( var n in pending ) n.State = NodeState.Skipped;
                return false;
            }
            pending.Remove( next );
            if( await CallAsync( monitor, s, nodes, next ).ConfigureAwait( false ) )
            {
                next.State = NodeState.Done;
            }
            else
            {
                next.State = NodeState.Failed;
                failed = true;
            }
        }
        return !failed;
    }

    async Task<bool> RunChildrenAsync( IActivityMonitor monitor, ScopeInstance s, List<Node> nodes )
    {
        // An opener is called when the main step of its scope is done, right before its instances run.
        foreach( var opener in nodes.Where( n => n.Action.OpenedScope != null ) )
        {
            if( !await CallAsync( monitor, s, nodes, opener ).ConfigureAwait( false ) )
            {
                opener.State = NodeState.Failed;
                return false;
            }
            opener.State = NodeState.Done;
            Throw.DebugAssert( opener.Opened != null && opener.Action.OpenedScope != null );
            foreach( var instance in opener.Opened )
            {
                var handlers = s.Handlers.Where( h => Applies( instance, h ) ).ToList();
                var child = new ScopeInstance( opener.Action.OpenedScope, instance, s, handlers );
                // A failed instance fails its parent: the next ones are not started.
                if( !await RunInstanceAsync( monitor, child ).ConfigureAwait( false ) ) return false;
            }
        }
        return true;
    }

    async Task RunOnErrorAsync( IActivityMonitor monitor, ScopeInstance s, List<Node> nodes )
    {
        // An unwinding: the reverse order. A failure here is only logged.
        var onErrors = nodes.Where( n => n.Action.Step == Step.OnError ).ToList();
        for( int i = onErrors.Count - 1; i >= 0; i-- )
        {
            await CallAsync( monitor, s, nodes, onErrors[i] ).ConfigureAwait( false );
        }
    }

    async Task<bool> CallAsync( IActivityMonitor monitor, ScopeInstance s, List<Node> nodes, Node n )
    {
        var a = n.Action;
        bool failed = false;
        object? result = null;
        if( _debugMode ) monitor.Debug( $"Calling '{n.Name}'." );
        using( monitor.OnError( () => failed = true ) )
        {
            try
            {
                var r = a.Method.MethodInfo.Invoke( a.IsStatic ? null : n.Handler.Instance, CreateArguments( monitor, s, a ) );
                result = a.IsAsync
                            ? await AwaitAsync( r, a.AsyncResultType != typeof( void ) ).ConfigureAwait( false )
                            : r;
                if( failed )
                {
                    // What a failed action returns is ignored: its product doesn't exist.
                }
                else if( a.ProductType != null )
                {
                    if( result == null )
                    {
                        monitor.Error( $"'{n.Name}' returned null in {s.Name}: an action that returns a product can't return null." );
                    }
                    else
                    {
                        s.Products[a.ProductType] = result;
                        if( result is ResSpaceData data ) AddSpaceOrder( nodes, data );
                    }
                }
                else if( a.OpenedScope != null )
                {
                    if( result is not IEnumerable instances )
                    {
                        monitor.Error( $"'{n.Name}' returned null in {s.Name}: an opener returns its scope instances (or none)." );
                    }
                    else
                    {
                        n.Opened = instances.Cast<object>().ToList();
                        if( n.Opened.Contains( null! ) ) monitor.Error( $"'{n.Name}' returned a null scope instance in {s.Name}." );
                    }
                }
            }
            catch( TargetInvocationException ex )
            {
                monitor.Error( $"While calling '{n.Name}' in {s.Name}.", ex.InnerException ?? ex );
            }
            catch( Exception ex )
            {
                monitor.Error( $"While calling '{n.Name}' in {s.Name}.", ex );
            }
        }
        var line = new string( ' ', 2 * s.Type.Depth ) + n.Name;
        if( failed ) line += " [failed]";
        else if( a.ProductType != null ) line += " -> " + a.ProductType.Name;
        else if( n.Opened != null ) line += " -> " + (n.Opened.Count == 0 ? "(none)" : string.Join( ", ", n.Opened ));
        _calls.Add( line );
        return !failed;
    }

    object?[] CreateArguments( IActivityMonitor monitor, ScopeInstance s, ActionDef a )
    {
        var args = new object?[a.Parameters.Length];
        for( int i = 0; i < args.Length; i++ )
        {
            var p = a.Parameters[i];
            args[i] = p.Kind switch
            {
                ParamKind.Monitor => monitor,
                ParamKind.Scope => s.FindScope( p.Type ),
                ParamKind.Marker => CreateMarker( p.ParameterType, s.Instance ),
                ParamKind.ClosedProduct => CreateMarker( p.ParameterType, s.Products[p.Type] ),
                // An optional product that doesn't exist is null.
                _ => s.TryFindProduct( p.Type, out var product ) ? product : null
            };
        }
        return args;
    }

    object CreateMarker( Type markerType, object value )
    {
        if( !_markerConstructors.TryGetValue( markerType, out var ctor ) )
        {
            ctor = markerType.GetConstructors( BindingFlags.Instance | BindingFlags.NonPublic )[0];
            _markerConstructors.Add( markerType, ctor );
        }
        return ctor.Invoke( [value] );
    }

    static async Task<object?> AwaitAsync( object? returned, bool hasResult )
    {
        if( returned == null ) throw new InvalidOperationException( "An asynchronous action returned a null task." );
        if( returned is not Task task )
        {
            // A ValueTask or a ValueTask<T>.
            task = (Task)returned.GetType().GetMethod( "AsTask" )!.Invoke( returned, null )!;
        }
        await task.ConfigureAwait( false );
        return hasResult ? task.GetType().GetProperty( "Result" )!.GetValue( task ) : null;
    }
}
