using CK.Core;
using CK.Engine.ReaDI;
using CK.Setup;
using CK.TypeCache;
using CK.TypeSet;
using NUnit.Framework;
using Shouldly;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.Poco.Engine.Tests;

[TestFixture]
public partial class PocoTypeSystemHandlerTests
{
    public enum Level { None, Some }

    public record struct Rec( int A, string B );

    public record struct OptionalRec( int A );

    public record struct ExcludedOptionalRec( int A );

    // A service is not a Poco type: it is not registered (and this is not an error).
    public sealed class SomeService : IAutoService { }

    [AlsoRegisterType<List<int>, Level, Rec, SomeService>]
    [OptionalAlsoRegisterType<OptionalRec, ExcludedOptionalRec>]
    public partial interface IThing : IPoco
    {
        string Name { get; set; }
    }

    /// <summary>
    /// Plays the engine: it creates the builder of an App (the legacy collect in the real engine) and reads the
    /// locked type system.
    /// </summary>
    [ReaDI]
    public sealed class Host
    {
        public IPocoTypeSystem? TypeSystem;

        [ReaDI]
        public PocoTypeSystemBuilder Start( IActivityMonitor monitor, AppGenContext app )
        {
            var builder = new PocoTypeSystemBuilder( new ExtMemberInfoFactory() );
            builder.Initialize( monitor, app.Group.ConfiguredTypes.AllTypes.Where( t => t.Type.IsInterface && typeof( IPoco ).IsAssignableFrom( t.Type ) ) )
                   .ShouldBeTrue();
            return builder;
        }

        [ReaDI]
        public void Read( AppGenContext app, IPocoTypeSystem typeSystem ) => TypeSystem = typeSystem;
    }

    [Test]
    public async Task the_Poco_types_of_AlsoRegisterType_are_registered_before_the_lock_Async()
    {
        var configuration = new EngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IThing ) );
        configuration.FirstBinPath.ExcludedTypes.Add( typeof( ExcludedOptionalRec ) );
        var groups = BinPathTypeGroup.Run( TestHelper.Monitor, configuration ).ShouldNotBeNull();
        groups.Success.ShouldBeTrue();

        var gen = new GenContext( groups.Groups );
        var host = new Host();
        var readi = new ReaDIEngine( groups.TypeCache,
                                     gen,
                                     [new EngineCoreHandler(), host, new PocoTypeSystemHandler()],
                                     gen.Apps.SelectMany( a => a.Group.ConfiguredTypes.AllTypes ) )
        {
            DebugMode = true
        };
        (await readi.RunAsync( TestHelper.Monitor )).ShouldBeTrue();

        var typeSystem = host.TypeSystem.ShouldNotBeNull();
        typeSystem.FindByType<IPrimaryPocoType>( typeof( IThing ) ).ShouldNotBeNull();
        typeSystem.FindByType( typeof( List<int> ) ).ShouldNotBeNull();
        typeSystem.FindByType( typeof( Level ) ).ShouldNotBeNull();
        typeSystem.FindByType( typeof( Rec ) ).ShouldNotBeNull();
        typeSystem.FindByType( typeof( OptionalRec ) ).ShouldNotBeNull();
        typeSystem.FindByType( typeof( ExcludedOptionalRec ) ).ShouldBeNull();
        typeSystem.FindByType( typeof( SomeService ) ).ShouldBeNull();
        // The registration is called before the lock, the reader after it.
        var calls = readi.Calls.Select( c => c.Trim() ).ToList();
        var register = calls.FindIndex( c => c.Contains( "PocoTypeSystemHandler.RegisterAlsoTypes" ) );
        var lockCall = calls.FindIndex( c => c.Contains( "PocoTypeSystemHandler.Lock" ) );
        var read = calls.FindIndex( c => c.Contains( "Host.Read" ) );
        register.ShouldBeGreaterThan( -1 );
        lockCall.ShouldBeGreaterThan( register );
        read.ShouldBeGreaterThan( lockCall );
    }
}
