namespace CK.Engine.ReaDI.Tests;

/// <summary>
/// The configuration model of the "TypeScript" feature.
/// </summary>
public sealed class TypeScriptClientConfiguration
{
    public string? TargetProjectPath { get; init; }

    public bool InstallYarn { get; init; }
}
