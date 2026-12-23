using CK.Core;
using CK.TypeCache;
using CK.TypeSet;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CK.Setup;

/// <summary>
/// The context of an App, created by <see cref="CKonfHost.CreateApp"/>.
/// </summary>
sealed class CKonfApp : ICKonfApp
{
    readonly BinPathTypeGroup _group;
    readonly Dictionary<Type, object> _shared;
    IPocoTypeSystem? _pocoTypeSystem;
    bool _pocoTypeSystemFailed;

    internal CKonfApp( string name, ImmutableConfigurationSection configuration, BinPathTypeGroup group )
    {
        Name = name;
        Configuration = configuration;
        _group = group;
        Assemblies = group.ConfiguredTypes.AllTypes.Select( t => t.Assembly ).Distinct().OrderBy( a => a.Name, StringComparer.Ordinal ).ToList();
        _shared = new Dictionary<Type, object>();
    }

    public string Name { get; }

    public ImmutableConfigurationSection Configuration { get; }

    public GlobalTypeCache TypeCache => _group.TypeCache;

    public IReadOnlyCollection<CachedAssembly> Assemblies { get; }

    public IReadOnlyCollection<ICachedType> Types => _group.ConfiguredTypes.AllTypes;

    public BinPathConfiguration BinPath => _group.Configurations[0];

    public IReadOnlyDictionary<string, IReadOnlySet<ICachedType>> TypeSets => _group.TypeSets;

    public IPocoTypeSystem? GetPocoTypeSystem( IActivityMonitor monitor )
    {
        Throw.CheckNotNullArgument( monitor );
        if( _pocoTypeSystem == null && !_pocoTypeSystemFailed )
        {
            using( monitor.OpenInfo( $"Building the Poco type system of the App '{Name}'." ) )
            {
                bool hasError = false;
                using( monitor.OnError( () => hasError = true ) )
                {
                    // As the build starts it: its IPoco interfaces, then the Poco types that its types register.
                    var builder = new PocoTypeSystemBuilder( new ExtMemberInfoFactory() );
                    var members = _group.ConfiguredTypes.AllTypes;
                    if( builder.Initialize( monitor, members.Where( IsPocoInterface ) ) )
                    {
                        PocoTypeSystemHandler.RegisterAlsoTypes( monitor, members, builder );
                    }
                    var typeSystem = builder.Lock( monitor );
                    if( hasError ) _pocoTypeSystemFailed = true;
                    else _pocoTypeSystem = typeSystem;
                }
            }
        }
        return _pocoTypeSystem;

        // An IPoco interface that is neither a generic definition nor excluded ([ExcludedCKType], [StObjGen]).
        static bool IsPocoInterface( ICachedType t ) => t.Type.IsInterface
                                                        && !t.IsTypeDefinition
                                                        && typeof( IPoco ).IsAssignableFrom( t.Type )
                                                        && !t.AttributesData.Any( a => a.AttributeType.Name is "ExcludedCKTypeAttribute" or "StObjGenAttribute" );
    }

    public T GetOrAdd<T>( IActivityMonitor monitor, Func<IActivityMonitor, ICKonfApp, T> factory ) where T : class
    {
        Throw.CheckNotNullArgument( monitor );
        Throw.CheckNotNullArgument( factory );
        if( !_shared.TryGetValue( typeof( T ), out var o ) )
        {
            o = factory( monitor, this );
            _shared.Add( typeof( T ), o );
        }
        return (T)o;
    }

    public override string ToString() => $"App '{Name}'";
}
