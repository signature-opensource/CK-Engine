using CK.Core;
using CK.Setup;
using NUnit.Framework;
using Shouldly;
using System;
using static CK.Testing.MonitorTestHelper;

namespace CK.TypeSet.Tests;

[TestFixture]
public class SpaceRuleTests
{
    public interface IScriptSpaceKindAttribute : ISpaceKindAttribute { }

    public interface IWebSpaceKindAttribute : IScriptSpaceKindAttribute { }

    [AttributeUsage( AttributeTargets.Class, Inherited = false )]
    public sealed class ScriptAttribute : Attribute, IScriptSpaceKindAttribute { }

    [AttributeUsage( AttributeTargets.Class, Inherited = false )]
    public sealed class WebAttribute : Attribute, IWebSpaceKindAttribute { }

    [Web]
    public sealed class WebPackage : IResourceGroup { }

    [Script]
    public sealed class ScriptPackage : IResourceGroup { }

    // A web package includes a script package: a web type is a script type.
    [Web, Requires<ScriptPackage>]
    public sealed class WebOnScript : IResourceGroup { }

    // A type in no space includes what it wants.
    [Requires<WebPackage>, AlsoRegisterType<ScriptPackage>]
    public sealed class Free : IResourceGroup { }

    [Script, Requires<WebPackage>]
    public sealed class ScriptRequiresWeb : IResourceGroup { }

    [Script, AlsoRegisterType<WebPackage>]
    public sealed class ScriptAlsoWeb : IResourceGroup { }

    [Script, Children<WebPackage>]
    public sealed class ScriptGroupsWeb : IResourceGroup { }

    // An optional inclusion is not checked.
    [Script, OptionalRequires<WebPackage>]
    public sealed class ScriptMayUseWeb : IResourceGroup { }

    static BinPathTypeGroup.Result? Run( params Type[] types )
    {
        var c = new EngineConfiguration();
        foreach( var t in types ) c.FirstBinPath.Types.Add( t );
        return BinPathTypeGroup.Run( TestHelper.Monitor, c );
    }

    [Test]
    public void a_type_of_a_space_includes_the_types_of_its_spaces_or_of_no_space()
    {
        Run( typeof( WebPackage ), typeof( ScriptPackage ), typeof( WebOnScript ), typeof( Free ), typeof( ScriptMayUseWeb ) )
            .ShouldNotBeNull().Success.ShouldBeTrue();
    }

    [TestCase( typeof( ScriptRequiresWeb ), "[Requires]" )]
    [TestCase( typeof( ScriptAlsoWeb ), "[AlsoRegisterType]" )]
    [TestCase( typeof( ScriptGroupsWeb ), "[Children]" )]
    public void a_type_of_a_space_that_includes_a_type_of_another_space_is_an_error( Type source, string relation )
    {
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            var result = Run( typeof( WebPackage ), source );
            (result == null || !result.Success).ShouldBeTrue();
            texts.ShouldContain( t => t.Contains( $"(its {relation}) that is in the space of IWebSpaceKindAttribute" )
                                      && t.Contains( "must be in it too" ) );
        }
    }
}
