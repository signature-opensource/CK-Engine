using CK.Core;
using CK.TypeCache;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The engine of Angular.
/// </summary>
[ReaDI]
public sealed class NgAppAttributeImpl : EngineAttributeImpl<ICachedType, NgAppAttribute>
{
    /// <summary>
    /// The Angular generator of the target is a product.
    /// </summary>
    [ReaDI]
    public AngularCodeGen StartAngular( IActivityMonitor monitor, TypeScriptGenContext target, TypeScriptRoot code )
    {
        var config = target.ReadConfiguration<NgAppConfiguration>( monitor, DecoratedItem );
        return new AngularCodeGen();
    }

    /// <summary>
    /// The "ck-gen" is installed: the Angular build.
    /// </summary>
    [ReaDI]
    public void Build( IActivityMonitor monitor, TypeScriptGenContext target, TypeScriptResult ts, AngularCodeGen angular )
    {
        monitor.Trace( $"Building {target} with the components {angular.Components.Concatenate()} and the providers {angular.Providers.Concatenate()}." );
    }
}
