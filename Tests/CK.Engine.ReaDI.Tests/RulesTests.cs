using CK.Core;
using CK.TypeCache;
using NUnit.Framework;
using Shouldly;
using System;
using System.Linq;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The rules, one at a time, with handlers of the host on the scopes of the fake world (two Apps, no type).
/// </summary>
[TestFixture]
public class RulesTests
{
    static async Task<(bool Success, ReaDIEngine Engine)> RunAsync( params object[] handlers )
    {
        var typeCache = new GlobalTypeCache();
        var gen = new GenContext( typeCache, new AppGenContext( typeCache, "A" ), new AppGenContext( typeCache, "B" ) );
        var all = new object[] { new CoreHandler() }.Concat( handlers );
        var engine = new ReaDIEngine( typeCache, gen, all, gen.AllTypes ) { DebugMode = true };
        return (await engine.RunAsync( TestHelper.Monitor ), engine);
    }

    #region The steps of a scope instance

    [ReaDI]
    public sealed class StepsHandler
    {
        [ReaDI] public void OnStarting( Starting<AppGenContext> app ) { }
        [ReaDI] public void OnMain( AppGenContext app, GenContext gen ) { }
        [ReaDI] public void OnEnding( Ending<AppGenContext> app ) { }
        [ReaDI] public void OnError( OnError<AppGenContext> app ) { }
        [ReaDI] public void OnEndingRun( Ending<GenContext> gen ) { }
        [ReaDI] public static void OnMainStatic( AppGenContext app ) { }
    }

    [Test]
    public async Task the_steps_of_a_scope_instance_Async()
    {
        var (success, engine) = await RunAsync( new StepsHandler() );
        success.ShouldBeTrue();
        string.Join( Environment.NewLine, engine.Calls ).ShouldBe( """
            CoreHandler.OpenApps -> App A, App B
            App A
              StepsHandler.OnStarting
              StepsHandler.OnMain
              StepsHandler.OnMainStatic
              StepsHandler.OnEnding
              CoreHandler.Emit
            App B
              StepsHandler.OnStarting
              StepsHandler.OnMain
              StepsHandler.OnMainStatic
              StepsHandler.OnEnding
              CoreHandler.Emit
            StepsHandler.OnEndingRun
            """.ReplaceLineEndings() );
    }

    #endregion

    #region The failures

    public sealed class Thing { }

    public sealed class OtherThing { }

    [ReaDI]
    public sealed class FailingHandler
    {
        [ReaDI]
        public Thing Fail( IActivityMonitor monitor, AppGenContext app )
        {
            monitor.Error( "Failing on purpose." );
            return new Thing();
        }

        // It depends on the failed action: not called.
        [ReaDI] public void Dependent( AppGenContext app, Thing thing ) { }

        // It doesn't: called, to get as many errors as possible in one run.
        [ReaDI] public OtherThing Independent( AppGenContext app ) => new OtherThing();

        [ReaDI] public void OnEnding( Ending<AppGenContext> app ) { }

        // It takes what exists.
        [ReaDI]
        public void OnError( IActivityMonitor monitor, OnError<AppGenContext> app, Thing? thing = null, OtherThing? other = null )
        {
            monitor.Info( $"OnError of {app.Value}: thing is {(thing == null ? "null" : "here")}, other is {(other == null ? "null" : "here")}." );
        }

        [ReaDI] public void OnErrorRun( OnError<GenContext> gen ) { }
    }

    [Test]
    public async Task a_failure_skips_the_dependent_actions_and_calls_OnError_Async()
    {
        using( TestHelper.Monitor.CollectTexts( out var logs ) )
        {
            var (success, engine) = await RunAsync( new FailingHandler() );
            success.ShouldBeFalse();
            // The second App is not started; the first one is not ended, not closed.
            string.Join( Environment.NewLine, engine.Calls ).ShouldBe( """
                CoreHandler.OpenApps -> App A, App B
                App A
                  FailingHandler.Fail [failed]
                  FailingHandler.Independent -> OtherThing
                  FailingHandler.OnError
                FailingHandler.OnErrorRun
                """.ReplaceLineEndings() );
            logs.ShouldContain( "'FailingHandler.Dependent' is not called in 'App A': 'FailingHandler.Fail' failed." );
            logs.ShouldContain( "OnError of App A: thing is null, other is here." );
        }
    }

    [ReaDI]
    public sealed class ThrowingHandler
    {
        [ReaDI] public void Throw( AppGenContext app ) => throw new InvalidOperationException( "Thrown on purpose." );
    }

    [Test]
    public async Task an_exception_is_a_failure_Async()
    {
        using( TestHelper.Monitor.CollectTexts( out var logs ) )
        {
            var (success, engine) = await RunAsync( new ThrowingHandler() );
            success.ShouldBeFalse();
            logs.ShouldContain( "While calling 'ThrowingHandler.Throw' in 'App A'." );
        }
    }

    [ReaDI]
    public sealed class NullHandler
    {
        [ReaDI] public Thing? ReturnsNull( AppGenContext app ) => null;
    }

    [Test]
    public async Task an_action_that_returns_null_has_failed_Async()
    {
        using( TestHelper.Monitor.CollectTexts( out var logs ) )
        {
            var (success, _) = await RunAsync( new NullHandler() );
            success.ShouldBeFalse();
            logs.ShouldContain( "'NullHandler.ReturnsNull' returned null in 'App A': an action that returns a product can't return null." );
        }
    }

    #endregion

    #region The products

    [ReaDI]
    public sealed class ProducerHandler
    {
        [ReaDI] public Thing Produce( AppGenContext app ) => new Thing();
    }

    [ReaDI]
    public sealed class OtherProducerHandler
    {
        [ReaDI] public Thing ProduceToo( AppGenContext app ) => new Thing();
    }

    [Test]
    public async Task in_one_scope_instance_a_product_is_returned_once_Async()
    {
        using( TestHelper.Monitor.CollectTexts( out var logs ) )
        {
            var (success, engine) = await RunAsync( new ProducerHandler(), new OtherProducerHandler() );
            success.ShouldBeFalse();
            logs.ShouldContain( "A 'Thing' is returned 2 times in 'App A': by 'ProducerHandler.Produce' and 'OtherProducerHandler.ProduceToo'. In one scope instance, a product is returned once." );
            // Found when the App opens: before any of its calls.
            engine.Calls.ShouldBe( ["CoreHandler.OpenApps -> App A, App B", "App A"] );
        }
    }

    public interface IThing { }

    public sealed class ConcreteThing : IThing { }

    [ReaDI]
    public sealed class ExactMatchHandler
    {
        [ReaDI] public ConcreteThing Produce( AppGenContext app ) => new ConcreteThing();

        // To offer the abstraction too, an action takes the product and returns it as the abstraction.
        [ReaDI] public IThing Expose( AppGenContext app, ConcreteThing thing ) => thing;

        [ReaDI] public void Consume( AppGenContext app, IThing thing ) { }
    }

    [Test]
    public async Task the_match_of_a_product_is_exact_Async()
    {
        var (success, engine) = await RunAsync( new ExactMatchHandler() );
        success.ShouldBeTrue();
        engine.Calls.Skip( 2 ).Take( 3 ).Select( l => l.Trim() ).ShouldBe( [
            "ExactMatchHandler.Produce -> ConcreteThing",
            "ExactMatchHandler.Expose -> IThing",
            "ExactMatchHandler.Consume"] );
    }

    [ReaDI]
    public sealed class OuterTakesInnerHandler
    {
        [ReaDI] public Thing Produce( AppGenContext app ) => new Thing();
        [ReaDI] public void Consume( Ending<GenContext> gen, Thing thing ) { }
    }

    [Test]
    public async Task an_outer_action_cannot_take_a_product_of_an_inner_scope_Async()
    {
        using( TestHelper.Monitor.CollectTexts( out var logs ) )
        {
            var (success, engine) = await RunAsync( new OuterTakesInnerHandler() );
            success.ShouldBeFalse();
            logs.ShouldContain( l => l.Contains( "takes 'Thing' that is a product of 'AppGenContext': a product is visible in its scope and in its inner scopes only." ) );
            // A check on the signatures: before any call of the run.
            engine.Calls.ShouldBeEmpty();
        }
    }

    [ReaDI]
    public sealed class CycleHandler
    {
        [ReaDI] public Thing First( AppGenContext app, OtherThing other ) => new Thing();
        [ReaDI] public OtherThing Second( AppGenContext app, Thing thing ) => new OtherThing();
    }

    [Test]
    public async Task a_cycle_is_an_error_of_the_scope_instance_Async()
    {
        using( TestHelper.Monitor.CollectTexts( out var logs ) )
        {
            var (success, engine) = await RunAsync( new CycleHandler() );
            success.ShouldBeFalse();
            logs.ShouldContain( "Cycle in 'App A': 'CycleHandler.First' waits for 'CycleHandler.Second'; 'CycleHandler.Second' waits for 'CycleHandler.First'." );
            engine.Calls.ShouldBe( ["CoreHandler.OpenApps -> App A, App B", "App A"] );
        }
    }

    #endregion

    #region Closed<B>

    public sealed class Builder
    {
        public int Count;
        public bool Closed;
        public void Add()
        {
            Throw.CheckState( !Closed );
            ++Count;
        }
    }

    public sealed class Built
    {
        public Built( int count ) => Count = count;
        public int Count { get; }
    }

    [ReaDI]
    public sealed class BuilderHandler
    {
        // The closing is declared first and its handler is the first one: it still waits for the contributors.
        [ReaDI]
        public Built Close( AppGenContext app, Closed<Builder> b )
        {
            b.Value.Closed = true;
            return new Built( b.Value.Count );
        }

        [ReaDI] public Builder Start( AppGenContext app ) => new Builder();

        [ReaDI] public void Use( IActivityMonitor monitor, AppGenContext app, Built built ) => monitor.Info( $"Built with {built.Count} contributions." );
    }

    [ReaDI]
    public sealed class ContributorHandler
    {
        [ReaDI] public void Contribute( AppGenContext app, Builder b ) => b.Add();
        [ReaDI] public static void ContributeOnce( AppGenContext app, Builder b ) => b.Add();
    }

    [Test]
    public async Task Closed_of_a_product_waits_for_every_action_that_takes_it_Async()
    {
        using( TestHelper.Monitor.CollectTexts( out var logs ) )
        {
            var (success, engine) = await RunAsync( new BuilderHandler(), new ContributorHandler(), new ContributorHandler() );
            success.ShouldBeTrue();
            engine.Calls.Skip( 2 ).Take( 6 ).Select( l => l.Trim() ).ShouldBe( [
                "BuilderHandler.Start -> Builder",
                "ContributorHandler.Contribute",
                "ContributorHandler.ContributeOnce",
                "ContributorHandler.Contribute",
                "BuilderHandler.Close -> Built",
                "BuilderHandler.Use"] );
            // An instance action is called once per handler object, a static one once.
            logs.ShouldContain( "Built with 3 contributions." );
        }
    }

    #endregion

    #region The signatures

    public sealed class NotReaDIHandler
    {
        [ReaDI] public void Forgotten( AppGenContext app ) { }
    }

    [Test]
    public async Task a_handler_of_the_host_is_a_ReaDI_class_Async()
    {
        using( TestHelper.Monitor.CollectTexts( out var logs ) )
        {
            var (success, _) = await RunAsync( new NotReaDIHandler() );
            success.ShouldBeFalse();
            logs.ShouldContain( l => l.Contains( "NotReaDIHandler' is not a [ReaDI] class." ) );
        }
    }

    [ReaDI]
    public sealed class BadSignaturesHandler
    {
        [ReaDI] public void NoScope( IActivityMonitor monitor ) { }
        [ReaDI] public void MarkerAndScope( Starting<AppGenContext> s, AppGenContext app ) { }
        [ReaDI] public void RequiredProductInOnError( OnError<AppGenContext> e, Thing thing ) { }
        [ReaDI] public void RuntimeType( AppGenContext app, string name ) { }
        [ReaDI] public async void AsyncVoid( AppGenContext app ) => await Task.Yield();
        [ReaDI] public void BuilderAndClosed( AppGenContext app, Builder b, Closed<Builder> closed ) { }
        public void MarkerWithoutReaDI( Ending<AppGenContext> app ) { }
        [ReaDI] void NotPublic( AppGenContext app ) { }
    }

    [Test]
    public async Task the_errors_of_the_signatures_are_reported_at_once_Async()
    {
        using( TestHelper.Monitor.CollectTexts( out var logs ) )
        {
            var (success, engine) = await RunAsync( new BadSignaturesHandler() );
            success.ShouldBeFalse();
            engine.Calls.ShouldBeEmpty();
            logs.ShouldContain( "it names no scope: it must take a scope or the marker of a scope." );
            logs.ShouldContain( "it takes 'Starting<AppGenContext>' and 'AppGenContext': where it is called can't be determined (the marker says one step, the scope another)." );
            logs.ShouldContain( "an OnError<T> action takes optional products only (a product may not exist when something failed)." );
            logs.ShouldContain( "its parameter 'name': 'String' is a type of the .NET runtime (a product is a type made for it)." );
            logs.ShouldContain( "it is 'async void': it can't be awaited (return a Task)." );
            logs.ShouldContain( "it takes 'Builder' and its Closed<Builder>." );
            logs.ShouldContain( l => l.Contains( "BadSignaturesHandler.MarkerWithoutReaDI' takes a '" ) && l.Contains( "but doesn't carry [ReaDI]." ) );
            // In debug mode.
            logs.ShouldContain( l => l.Contains( "BadSignaturesHandler.NotPublic' carries [ReaDI] but is not public: it is never called." ) );
        }
    }

    #endregion

    #region The asynchronous actions

    [ReaDI]
    public sealed class AsyncHandler
    {
        [ReaDI]
        public async Task<Thing> ProduceAsync( AppGenContext app )
        {
            await Task.Delay( 10 );
            return new Thing();
        }

        [ReaDI]
        public async ValueTask<OtherThing> ThenAsync( AppGenContext app, Thing thing )
        {
            await Task.Yield();
            return new OtherThing();
        }

        [ReaDI] public Task LastAsync( AppGenContext app, OtherThing other ) => Task.CompletedTask;
    }

    [Test]
    public async Task an_action_can_be_asynchronous_Async()
    {
        var (success, engine) = await RunAsync( new AsyncHandler() );
        success.ShouldBeTrue();
        engine.Calls.Skip( 2 ).Take( 3 ).Select( l => l.Trim() ).ShouldBe( [
            "AsyncHandler.ProduceAsync -> Thing",
            "AsyncHandler.ThenAsync -> OtherThing",
            "AsyncHandler.LastAsync"] );
    }

    #endregion
}
