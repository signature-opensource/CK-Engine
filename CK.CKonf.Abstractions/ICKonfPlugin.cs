using CK.Core;

namespace CK.Setup;

/// <summary>
/// A plugin of the configurator: a public class of a CKonf assembly with a public parameterless constructor. The host
/// creates it once and calls <see cref="Register"/>.
/// </summary>
public interface ICKonfPlugin
{
    /// <summary>
    /// Registers the analyzers of this plugin.
    /// </summary>
    /// <param name="registry">The registry.</param>
    void Register( ICKonfRegistry registry );
}

/// <summary>
/// The registry that a <see cref="ICKonfPlugin"/> receives.
/// </summary>
public interface ICKonfRegistry
{
    /// <summary>
    /// Registers an analyzer of the sections of a configuration model. Several analyzers can analyze the sections of the
    /// same model: they run in the dependency order of their assemblies, each one adding to the same report.
    /// </summary>
    /// <typeparam name="TModel">The configuration model (a <c>CK.Cris.CrisFrontierConfiguration</c>, for instance).</typeparam>
    /// <param name="analyzer">The analyzer.</param>
    void AddAnalyzer<TModel>( ICKonfSectionAnalyzer analyzer ) where TModel : class;
}

/// <summary>
/// Analyzes the sections of a configuration model (see <see cref="ICKonfRegistry.AddAnalyzer{TModel}(ICKonfSectionAnalyzer)"/>).
/// An analyzer never edits: its fixes are data (<see cref="CKonfProblem.Fix"/>) that the configurator applies.
/// </summary>
public interface ICKonfSectionAnalyzer
{
    /// <summary>
    /// Analyzes a section and adds what it finds to the report. An exception is caught by the host: it becomes an error
    /// of the section.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="section">The section to analyze.</param>
    /// <param name="report">The report of the section.</param>
    void Analyze( IActivityMonitor monitor, CKonfSection section, CKonfReport report );
}
