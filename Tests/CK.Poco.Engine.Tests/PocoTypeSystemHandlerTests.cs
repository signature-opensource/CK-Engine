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
    [RegisterPocoType( typeof( List<int> ) )]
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
    public async Task a_RegisterPocoType_is_registered_before_the_lock_Async()
    {
        var configuration = new EngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IThing ) );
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
        // The registration is called before the lock, the reader after it.
        var calls = readi.Calls.Select( c => c.Trim() ).ToList();
        var register = calls.FindIndex( c => c.Contains( "RegisterPocoType" ) );
        var lockCall = calls.FindIndex( c => c.Contains( "PocoTypeSystemHandler.Lock" ) );
        var read = calls.FindIndex( c => c.Contains( "Host.Read" ) );
        register.ShouldBeGreaterThan( -1 );
        lockCall.ShouldBeGreaterThan( register );
        read.ShouldBeGreaterThan( lockCall );
    }
}
