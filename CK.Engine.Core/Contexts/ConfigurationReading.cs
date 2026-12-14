using CK.Core;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CK.Setup;

// The single reading of the two kinds of configurable types without activation: a configurable real object (GenContext
// reads it at the root of the AppContext) and a configurable singleton (AppGenContext reads it at the root of its App).
static class ConfigurationReading
{
    // The configuration of the AppContext as an immutable section: a root that is not a section is named "ckonf" (the
    // name of the root section of a "ckonf.jsonc").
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

    public static string KindName( ConfigurableTypeKind kind ) => kind == ConfigurableTypeKind.RealObject ? "real object" : "singleton";

    // Finds the configurable type that a set configures for T: T is the decorated class or one of its specializations,
    // up to the most specialized type of the set (the model). Null when the set doesn't hold it.
    public static ConfigurableType? Find( IReadOnlyList<ConfigurableType> all, ConfigurableTypeKind kind, Type t )
    {
        return all.FirstOrDefault( c => c.Kind == kind && c.DecoratedType.IsAssignableFrom( t ) && t.IsAssignableFrom( c.Type ) );
    }

    // Reads the model of a configurable type (an instance of its most specialized type) from its key, its name, under
    // its parent section (the root of the AppContext for a real object, of the App for a singleton; null without
    // configuration): the rule of a type without activation (ConfigurableTypePresence.CheckWithoutActivation), then the
    // Compile view of the model or, with compileView false, the whole validated model. The optional resolveSecrets
    // replaces the handles of the section by their values (it returns null on error).
    public static bool TryRead( IActivityMonitor monitor,
                                ConfigurableType c,
                                ImmutableConfigurationSection? parent,
                                bool compileView,
                                Func<ImmutableConfigurationSection, ImmutableConfigurationSection?>? resolveSecrets,
                                out object? model )
    {
        model = null;
        var kind = KindName( c.Kind );
        var key = parent?.TryGetSection( c.Name );
        if( !ConfigurableTypePresence.CheckWithoutActivation( monitor, key, kind, c.Name ) ) return false;
        var path = key?.Path ?? (parent != null ? $"{parent.Path}:{c.Name}" : c.Name);
        if( !ConfigurationModelDescription.TryGet( c.Type, out var description, out var error ) )
        {
            monitor.Error( $"Invalid configuration model of the {kind} '{c.Name}'. {error}" );
            return false;
        }
        var section = ConfigurableTypePresence.GetSection( key );
        if( section != null && resolveSecrets != null )
        {
            section = resolveSecrets( section );
            if( section == null ) return false;
        }
        var collector = new UserMessageCollector( new CurrentCultureInfo( new TranslationService(), NormalizedCultureInfo.CodeDefault ) );
        model = ConfigurationModelReader.TryRead( description, [section], path, collector, compileView: compileView );
        collector.DumpLogs( monitor );
        return model != null;
    }
}
