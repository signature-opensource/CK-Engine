using CK.Core;
using System.Collections.Generic;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The ".proto" files of a target: everybody writes in it until it is compiled.
/// </summary>
public sealed class ProtoFiles
{
    readonly List<string> _files = new();
    bool _compiled;

    public IReadOnlyList<string> Files => _files;

    public void Write( string file )
    {
        Throw.CheckState( "The files are compiled.", !_compiled );
        _files.Add( file );
    }

    public ProtoDescriptor Compile()
    {
        _compiled = true;
        return new ProtoDescriptor( _files );
    }
}
