using CK.CodeGen;
using CK.Core;
using CK.TypeSet;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace CK.Setup;

/// <summary>
/// Root generation context that contains all the applications to generate: the root scope of the ReaDI run, whose
/// <see cref="Apps"/> are its child scope instances.
/// </summary>
public sealed class GenContext
{
    readonly ImmutableArray<AppGenContext> _apps;

    /// <summary>
    /// Initializes a new root context: one <see cref="AppGenContext"/> per group, with a new code workspace.
    /// This is called by the engine (CK.Engine) that runs the groups.
    /// </summary>
    /// <param name="typeGroups">The groups of the BinPaths: the first one is the unified one.</param>
    public GenContext( IReadOnlyList<BinPathTypeGroup> typeGroups )
    {
        Throw.CheckNotNullArgument( typeGroups );
        var apps = new AppGenContext[typeGroups.Count];
        for( int i = 0; i < apps.Length; ++i )
        {
            apps[i] = new AppGenContext( apps.Length, typeGroups[i], CodeWorkspace.Create(), i == 0 ? null : apps[0].Memory );
        }

        _apps = ImmutableCollectionsMarshal.AsImmutableArray( apps );
    }

    /// <summary>
    /// Gets the Application contexts to generate.
    /// </summary>
    public ImmutableArray<AppGenContext> Apps => _apps;
}
