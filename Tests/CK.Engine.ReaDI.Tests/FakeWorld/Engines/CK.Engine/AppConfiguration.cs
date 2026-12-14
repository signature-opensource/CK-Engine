using System;
using System.Collections.Generic;

namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The configuration of an App: plain data, as its "ckonf.jsonc". The engines of the packages read in it what
/// concerns them (AppIdentity: the local parties; TypeScript and gRPC: their targets).
/// </summary>
public sealed class AppConfiguration
{
    /// <summary>
    /// The names of the local parties.
    /// </summary>
    public List<string> Parties { get; } = new();

    /// <summary>
    /// The TypeScript targets and their types: one per client that declares "TypeScript", and the ones written in
    /// the App itself.
    /// </summary>
    public List<KeyValuePair<string, Type[]>> TypeScriptTargets { get; } = new();

    /// <summary>
    /// The gRPC targets and their types: one per client that declares "Grpc".
    /// </summary>
    public List<KeyValuePair<string, Type[]>> GrpcTargets { get; } = new();
}
