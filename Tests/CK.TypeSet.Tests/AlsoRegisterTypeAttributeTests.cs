using CK.Core;
using CK.TypeCache;
using CK.Setup;
using NUnit.Framework;
using Shouldly;
using System.Linq;
using static CK.Testing.MonitorTestHelper;

namespace CK.TypeSet.Tests;

[TestFixture]
public partial class AlsoRegisterTypeAttributeTests
{
    [AlsoRegisterType<INestedPoco>]
    public partial class StartingPoint : IRealObject
    {
        [AlsoRegisterType<ARealObject, AnEnum>]
        public partial interface INestedPoco : IPoco
        {
        }

        public partial interface IOtherNestedPoco : IPoco
        {
        }

    }

    public class ARealObject : IRealObject
    {
    }

    [AlsoRegisterType<StartingPoint.IOtherNestedPoco>]
    public enum AnEnum
    {
    }

    [Test]
    public void AlsoRegisterTypeAttribute_works_recursively()
    {
        var configuration = new EngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( StartingPoint ) );

        var binPathResults = BinPathTypeGroup.Run( TestHelper.Monitor, configuration ).ShouldNotBeNull();
        binPathResults.Success.ShouldBeTrue();
        binPathResults.Groups.ShouldHaveSingleItem().ConfiguredTypes.AllTypes.Select( cT => cT.Type )
            .ShouldBe( [
                typeof(StartingPoint),
                typeof(StartingPoint.INestedPoco),
                typeof(ARealObject),
                typeof(AnEnum),
                typeof(StartingPoint.IOtherNestedPoco)
                ], ignoreOrder: true );
    }

    public class BroughtService : ISingletonAutoService
    {
    }

    // An attribute class that brings the BroughtService wherever it is used.
    [AlsoRegisterType<BroughtService>]
    [System.AttributeUsage( System.AttributeTargets.Method )]
    public sealed class BringsServiceAttribute : System.Attribute
    {
    }

    public class WithMember : IRealObject
    {
        [BringsService]
        public void Handle() { }
    }

    public class InheritsMember : WithMember
    {
    }

    [TestCase( typeof( WithMember ) )]
    [TestCase( typeof( InheritsMember ) )]
    public void a_member_brings_the_types_of_its_attribute( System.Type type )
    {
        var configuration = new EngineConfiguration();
        configuration.FirstBinPath.Types.Add( type );
        var binPathResults = BinPathTypeGroup.Run( TestHelper.Monitor, configuration ).ShouldNotBeNull();
        binPathResults.Success.ShouldBeTrue();
        binPathResults.Groups.ShouldHaveSingleItem().ConfiguredTypes.AllTypes.Select( cT => cT.Type ).ShouldContain( typeof( BroughtService ) );
    }

    [Test]
    public void excluding_a_type_that_a_member_brings_is_an_error()
    {
        var configuration = new EngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( WithMember ) );
        configuration.FirstBinPath.ExcludedTypes.Add( typeof( BroughtService ) );
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            var binPathResults = BinPathTypeGroup.Run( TestHelper.Monitor, configuration );
            (binPathResults == null || !binPathResults.Success).ShouldBeTrue();
            texts.ShouldContain( t => t.Contains( "is excluded from BinPath" )
                                      && t.Contains( "but 'CK.TypeSet.Tests.AlsoRegisterTypeAttributeTests.WithMember' requires it (" ) );
        }
    }
}
