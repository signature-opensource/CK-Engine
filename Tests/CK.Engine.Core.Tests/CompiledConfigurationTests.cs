using CK.Core;
using CK.Engine.ReaDI;
using CK.Setup;
using CK.TypeSet;
using NUnit.Framework;
using Shouldly;
using System.Linq;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.Engine.Core.Tests;

[TestFixture]
public class CompiledConfigurationTests
{
    /// <summary>
    /// Compiles the burnt "A:Frontier" (written as a list) and reads the closed builder.
    /// </summary>
    [ReaDI]
    public sealed class Compiler
    {
        public CompiledConfigurationBuilder? Closed;

        [ReaDI]
        public void Compile( IActivityMonitor monitor, AppGenContext app, CompiledConfigurationBuilder compiled )
        {
            compiled.Replace( monitor, "A:Frontier", "Frontier:A" ).ShouldBeTrue();
        }

        [ReaDI]
        public void Read( AppGenContext app, Closed<CompiledConfigurationBuilder> compiled ) => Closed = compiled.Value;
    }

    [Test]
    public async Task the_compiled_form_of_a_burnt_value_replaces_its_leaves_Async()
    {
        var engine = new EngineConfiguration();
        engine.FirstBinPath.CompiledValues["A:Frontier:0"] = "Public";
        engine.FirstBinPath.CompiledValues["A:Frontier:1"] = "X.ICommand, Asm";
        engine.FirstBinPath.CompiledValues["A:FrontierOther"] = "Kept";
        engine.FirstBinPath.CompiledValues["B"] = "Kept too";
        var groups = BinPathTypeGroup.Run( TestHelper.Monitor, engine ).ShouldNotBeNull();
        var gen = new GenContext( groups.Groups, null );
        var compiler = new Compiler();
        var readi = new ReaDIEngine( gen.Apps[0].Group.TypeCache,
                                     gen,
                                     [new EngineCoreHandler(), compiler],
                                     gen.Apps.SelectMany( a => a.Group.ConfiguredTypes.AllTypes ) )
        {
            DebugMode = true
        };
        (await readi.RunAsync( TestHelper.Monitor )).ShouldBeTrue();
        var c = compiler.Closed.ShouldNotBeNull();
        c.Values.OrderBy( kv => kv.Key ).Select( kv => $"{kv.Key}={kv.Value}" )
                .ShouldBe( ["A:Frontier=Frontier:A", "A:FrontierOther=Kept", "B=Kept too"] );

        // Replaced once: the same value is fine, another one is an error.
        c.Replace( TestHelper.Monitor, "a:frontier", "Frontier:A" ).ShouldBeTrue();
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            c.Replace( TestHelper.Monitor, "A:Frontier", "Frontier:B" ).ShouldBeFalse();
            texts.ShouldContain( "The compiled form of 'A:Frontier' is already 'Frontier:A': it can't be 'Frontier:B'." );
        }
        // Only a burnt value can be replaced.
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            c.Replace( TestHelper.Monitor, "C:Frontier", "Frontier:C" ).ShouldBeFalse();
            texts.ShouldContain( "Nothing is burnt at 'C:Frontier': only a burnt [Compile] value can be replaced by its compiled form." );
        }
        // A string value (a set name) is a leaf at the path itself.
        c.Add( TestHelper.Monitor, "D:Frontier", "Public" ).ShouldBeTrue();
        c.Replace( TestHelper.Monitor, "D:Frontier", "Frontier:Public" ).ShouldBeTrue();
        c.Values["D:Frontier"].ShouldBe( "Frontier:Public" );
    }
}
