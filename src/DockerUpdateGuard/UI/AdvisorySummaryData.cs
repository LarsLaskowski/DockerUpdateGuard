using DockerUpdateGuard.Data.Entities;

namespace DockerUpdateGuard.UI;

/// <summary>
/// Values shared by the dashboard and the vulnerability overview, summarized from the active findings of one advisory
/// </summary>
internal sealed class AdvisorySummaryData
{
    #region Properties

    /// <summary>
    /// Finding with the highest severity, then the highest CVSS score, which supplies the shown spelling and title
    /// </summary>
    public required VulnerabilityFinding RepresentativeFinding { get; init; }

    /// <summary>
    /// Highest severity of all findings
    /// </summary>
    public VulnerabilitySeverity Severity { get; init; }

    /// <summary>
    /// Highest CVSS score of all findings
    /// </summary>
    public decimal? CvssScore { get; init; }

    /// <summary>
    /// Affected packages of all findings
    /// </summary>
    public IReadOnlyList<string> AffectedPackages { get; init; } = [];

    /// <summary>
    /// Fixed versions of all findings
    /// </summary>
    public IReadOnlyList<string> FixedVersions { get; init; } = [];

    /// <summary>
    /// Number of running containers affected
    /// </summary>
    public int AffectedContainerCount { get; init; }

    #endregion // Properties
}