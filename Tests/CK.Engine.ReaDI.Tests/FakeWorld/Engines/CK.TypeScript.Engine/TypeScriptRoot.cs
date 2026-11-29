using CK.Core;
using System.Collections.Generic;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The TypeScript code of a target: everybody writes in it until it is published.
/// </summary>
public sealed class TypeScriptRoot
{
    readonly List<string> _files = new();
    bool _published;

    public IReadOnlyList<string> Files => _files;

    public void Write( string file )
    {
        Throw.CheckState( "The code is published.", !_published );
        _files.Add( file );
    }

    public TypeScriptCode Publish()
    {
        _published = true;
        return new TypeScriptCode( _files );
    }
}
