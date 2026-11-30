using CK.Core;
using CK.TypeCache;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CK.TypeSet;

public sealed partial class BinPathTypeGroup
{
    /// <summary>
    /// Adds the [OptionalAlsoRegisterType] of the members of a set, after its [AlsoRegisterType] closure: a target is added
    /// with its own closure (its required also types, then its own optional ones), but an excluded target is not an error:
    /// it is simply not added (logged). A target whose required also types are excluded is not added either (it can't be
    /// there without them).
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="members">The members of the set (their [AlsoRegisterType] closure is complete).</param>
    /// <param name="contains">Whether a type is a member.</param>
    /// <param name="add">Adds a type to the members.</param>
    /// <param name="excludedBy">The description of the exclusion of a type, null when it is not excluded.</param>
    /// <param name="where">The set (for the logs).</param>
    static void AddOptionalAlsoTypes( IActivityMonitor monitor,
                                      IEnumerable<ICachedType> members,
                                      Func<ICachedType, bool> contains,
                                      Action<ICachedType> add,
                                      Func<ICachedType, string?> excludedBy,
                                      string where )
    {
        var queue = new Queue<ICachedType>( members.Where( t => t.OptionalAlsoRegisterTypes.Length > 0 ) );
        while( queue.TryDequeue( out var source ) )
        {
            foreach( var also in source.OptionalAlsoRegisterTypes )
            {
                if( contains( also ) ) continue;
                // The target with its required also types: all of them, or none.
                var required = new HashSet<ICachedType> { also };
                var closure = CachedTypeExtensions.GetRegisterAlsoTypesClosure( required, t => contains( t ) || required.Contains( t ) );
                if( closure != null ) required.UnionWith( closure.Keys );
                string? exclusion = null;
                foreach( var t in required )
                {
                    if( contains( t ) ) continue;
                    if( excludedBy( t ) is string by )
                    {
                        exclusion = t == also ? by : $"its [AlsoRegisterType<{t.Name}>]: {by}";
                        break;
                    }
                }
                if( exclusion != null )
                {
                    monitor.Info( $"Type '{also}' is not added to {where} ([OptionalAlsoRegisterType<{also.Name}>] on '{source}'): {exclusion}." );
                    continue;
                }
                foreach( var t in required )
                {
                    if( contains( t ) ) continue;
                    add( t );
                    // Its own optional also types.
                    if( t.OptionalAlsoRegisterTypes.Length > 0 ) queue.Enqueue( t );
                }
                monitor.Debug( $"Type '{also}' will be considered because of [OptionalAlsoRegisterType<{also.Name}>] on '{source}'." );
            }
        }
    }
}
