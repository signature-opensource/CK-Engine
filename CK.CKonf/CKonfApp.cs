using CK.Core;
using CK.TypeCache;
using CK.TypeSet;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CK.Setup;

/// <summary>
/// The context of an App, created by <see cref="CKonfHost.CreateApp"/>: its configuration and its cache for the plugins,
/// on the types of the App (<see cref="CKonfAppTypes"/>, shared by the Apps of the same engine configuration).
/// </summary>
sealed class CKonfApp : ICKonfApp
{
    readonly CKonfAppTypes _types;
    readonly Dictionary<Type, object> _shared;

    internal CKonfApp( string name, ImmutableConfigurationSection configuration, CKonfAppTypes types )
    {
        Name = name;
        Configuration = configuration;
        _types = types;
        _shared = new Dictionary<Type, object>();
    }

    public string Name { get; }

    public ImmutableConfigurationSection Configuration { get; }

    public GlobalTypeCache TypeCache => _types.Group.TypeCache;

    public IReadOnlyCollection<CachedAssembly> Assemblies => _types.Assemblies;

    public IReadOnlyCollection<ICachedType> Types => _types.Group.ConfiguredTypes.AllTypes;

    public BinPathConfiguration BinPath => _types.Group.Configurations[0];

    public IReadOnlyDictionary<string, IReadOnlySet<ICachedType>> TypeSets => _types.Group.TypeSets;

    public IPocoTypeSystem? GetPocoTypeSystem( IActivityMonitor monitor ) => _types.GetPocoTypeSystem( monitor, Name );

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

/// <summary>
/// The types of an App: its <see cref="BinPathTypeGroup"/> and its Poco type system (built once), cached by the host per
/// engine configuration (see <see cref="CKonfHost.CreateApp"/>).
/// </summary>
sealed class CKonfAppTypes
{
    IPocoTypeSystem? _pocoTypeSystem;
    bool _pocoTypeSystemFailed;

    internal CKonfAppTypes( BinPathTypeGroup group )
    {
        Group = group;
        Assemblies = group.ConfiguredTypes.AllTypes.Select( t => t.Assembly ).Distinct().OrderBy( a => a.Name, StringComparer.Ordinal ).ToList();
    }

    public BinPathTypeGroup Group { get; }

    public IReadOnlyCollection<CachedAssembly> Assemblies { get; }

    public IPocoTypeSystem? GetPocoTypeSystem( IActivityMonitor monitor, string appName )
    {
        Throw.CheckNotNullArgument( monitor );
        if( _pocoTypeSystem == null && !_pocoTypeSystemFailed )
        {
            using( monitor.OpenInfo( $"Building the Poco type system of the App '{appName}'." ) )
            {
                bool hasError = false;
                using( monitor.OnError( () => hasError = true ) )
                {
                    // As the build starts it: its IPoco interfaces, then the Poco types that its types register.
                    var builder = new PocoTypeSystemBuilder( new ExtMemberInfoFactory() );
                    var members = Group.ConfiguredTypes.AllTypes;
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
}
