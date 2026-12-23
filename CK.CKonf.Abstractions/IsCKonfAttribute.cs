using System;

namespace CK.Setup;

/// <summary>
/// Marks the contract of the configurator's plugins (this assembly, CK.CKonf.Abstractions). Being a CKonf is transitive:
/// an assembly that references a CKonf one is a CKonf (a plugin), and a CKonf assembly is an engine (the
/// <c>AssemblyKind.CKonf</c> of CK.TypeCache, that reads this attribute by its name).
/// <para>
/// A plugin is never referenced by an App and never loaded by a build: the configurator runs it, with the packages of the
/// profile of the edited solution.
/// </para>
/// </summary>
[AttributeUsage( AttributeTargets.Assembly, AllowMultiple = false )]
public sealed class IsCKonfAttribute : Attribute
{
}
