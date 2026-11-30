using CK.Core;
using CK.TypeCache;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CK.Setup;

// What GenContext and AppGenContext share to read the configuration of a configurable type: the presence rule
// (ConfigurableTypePresence), then the Compile view of its model.
static class ConfigurationReading
{
    // The configuration of the AppContext as an immutable section: a root that is not a section is named "ckonf" (the
    // name of the root section of a "ckonf.json").
    public static ImmutableConfigurationSection? ToSection( IConfiguration? configuration )
    {
        switch( configuration )
        {
            case null: return null;
            case ImmutableConfigurationSection s: return s;
            case IConfigurationSection s: return new ImmutableConfigurationSection( s );
            default:
                var m = new MutableConfigurationSection( "ckonf" );
                m.Add( configuration.AsEnumerable( makePathsRelative: true ) );
                return new ImmutableConfigurationSection( m );
        }
    }

    // The names of the options of the owner in a type set: keys of its section that are not its model's.
    public static IEnumerable<string> GetOptionNames( IActivityMonitor monitor, IEnumerable<ICachedType> types, Type owner )
    {
        foreach( var t in types )
        {
            if( t.Type.GetInterfaces().Any( i => i.IsGenericType
                                                 && i.GetGenericTypeDefinition() == typeof( IConfigurableOption<> )
                                                 && i.GetGenericArguments()[0].IsAssignableFrom( owner ) )
                && t.TryGetConfigurableType( monitor, out var option )
                && option != null )
            {
                yield return option.Name;
            }
        }
    }

    // Reads the Compile view of the model of a configurable type, from its key under its parent section (the root of the
    // App or of the AppContext, null without configuration). The model is null when the type is disabled.
    public static bool TryRead<TModel>( IActivityMonitor monitor,
                                        ICachedType configurable,
                                        ImmutableConfigurationSection? parent,
                                        string keyPath,
                                        TypeActivation activation,
                                        string kind,
                                        string name,
                                        IEnumerable<string>? reservedKeys,
                                        out TModel? model ) where TModel : class
    {
        model = null;
        Type? modelType;
        bool hasOwnProperties = false;
        // A configurable type that is a configuration model is its own model (its properties are the keys of its section).
        if( ConfigurationOwner.IsModel( configurable.Type ) )
        {
            modelType = configurable.Type;
        }
        else if( !ConfigurationOwner.TryGet( configurable.Type, out modelType, out hasOwnProperties, out var error ) )
        {
            monitor.Error( $"Invalid configuration of the {kind} '{name}'. {error}" );
            return false;
        }
        if( modelType != typeof( TModel ) )
        {
            var actual = modelType != null
                            ? $"the model '{modelType.ToCSharpName()}'"
                            : hasOwnProperties
                                ? "its own properties (only a configuration model is read)"
                                : "no configuration model";
            monitor.Error( $"The {kind} '{name}' ('{configurable.CSharpName}') is configured by {actual}, not by '{typeof( TModel ).ToCSharpName()}'." );
            return false;
        }
        var key = parent?.TryGetSection( keyPath );
        if( !ConfigurableTypePresence.TryGetPresence( monitor, key, activation, kind, name, out var isPresent ) ) return false;
        if( !isPresent ) return true;
        var path = key?.Path ?? (parent != null ? $"{parent.Path}:{keyPath}" : keyPath);
        var collector = new UserMessageCollector( new CurrentCultureInfo( new TranslationService(), NormalizedCultureInfo.CodeDefault ) );
        bool success = ConfigurationModelReader.TryReadCompileView( [ConfigurableTypePresence.GetSection( key )], path, collector, out model, reservedKeys );
        collector.DumpLogs( monitor );
        return success;
    }
}
