using CK.Core;
using CK.Engine.ReaDI;
using CK.Setup;
using CK.TypeSet;
using NUnit.Framework;
using Shouldly;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.Engine.Core.Tests;

[TestFixture]
public class AppDescriptionTests
{
    /// <summary>
    /// Two contributors and a reader of the closed description.
    /// </summary>
    [ReaDI]
    public sealed class Contributors
    {
        public AppDescription? Closed;

        [ReaDI]
        public void AddZ( IActivityMonitor monitor, AppGenContext app, AppDescription description )
            => description.Add( monitor, "Zeta", new JsonObject { ["Count"] = 1 }, "The zeta", "Its *content*." );

        [ReaDI]
        public void AddA( IActivityMonitor monitor, AppGenContext app, AppDescription description )
            => description.Add( monitor, "Alpha", new JsonArray( "x", "List<y>" ), "The alpha", "Its list." );

        [ReaDI]
        public void Read( AppGenContext app, Closed<AppDescription> description ) => Closed = description.Value;
    }

    [Test]
    public async Task the_sections_of_the_description_are_ordered_by_their_name_Async()
    {
        var engine = new EngineConfiguration();
        var groups = BinPathTypeGroup.Run( TestHelper.Monitor, engine ).ShouldNotBeNull();
        var gen = new GenContext( groups.Groups, null );
        var contributors = new Contributors();
        var readi = new ReaDIEngine( gen.Apps[0].Group.TypeCache,
                                     gen,
                                     [new EngineCoreHandler(), contributors],
                                     gen.Apps.SelectMany( a => a.Group.ConfiguredTypes.AllTypes ) )
        {
            DebugMode = true
        };
        (await readi.RunAsync( TestHelper.Monitor )).ShouldBeTrue();
        var d = contributors.Closed.ShouldNotBeNull();
        d.Sections.Select( s => s.Name ).ShouldBe( ["Alpha", "Zeta"] );
        d.Find( "Zeta" ).ShouldNotBeNull().Title.ShouldBe( "The zeta" );
        d.Find( "Other" ).ShouldBeNull();
        d.ToJsonString().ReplaceLineEndings( "\n" ).ShouldBe( """
            {
              "Alpha": [
                "x",
                "List<y>"
              ],
              "Zeta": {
                "Count": 1
              }
            }

            """.ReplaceLineEndings( "\n" ) );
        // A name is unique.
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            d.Add( TestHelper.Monitor, "Alpha", new JsonObject(), "Again", "" ).ShouldBeFalse();
            texts.ShouldContain( "The description of the App already has a section 'Alpha'." );
        }
    }
}
