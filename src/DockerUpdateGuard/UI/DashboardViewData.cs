namespace DockerUpdateGuard.UI;

/// <summary>
/// Dashboard view data
/// </summary>
public class DashboardViewData
{
    #region Properties

    /// <summary>
    /// Manually-registered observed image count
    /// </summary>
    public int ObservedImageCount { get; set; }

    /// <summary>
    /// Discovery-owned observed image count
    /// </summary>
    public int MyImageCount { get; set; }

    /// <summary>
    /// Docker instance count
    /// </summary>
    public int DockerInstanceCount { get; set; }

    /// <summary>
    /// Runtime container count
    /// </summary>
    public int RuntimeContainerCount { get; set; }

    /// <summary>
    /// Shared base image count
    /// </summary>
    public int BaseImageCount { get; set; }

    /// <summary>
    /// Number of running containers with an available update
    /// </summary>
    public int UpdateCount { get; set; }

    /// <summary>
    /// Running containers with an available update, as shown on the dashboard
    /// </summary>
    public IReadOnlyList<DashboardUpdateItemData> Updates { get; set; } = [];

    /// <summary>
    /// Number of active advisories on running image versions
    /// </summary>
    public int VulnerabilityCount { get; set; }

    /// <summary>
    /// Active advisories on running image versions, as shown on the dashboard
    /// </summary>
    public IReadOnlyList<DashboardVulnerabilityItemData> Vulnerabilities { get; set; } = [];

    /// <summary>
    /// Advisory counts per severity for the active advisories on running image versions
    /// </summary>
    public VulnerabilitySeveritySummaryViewData VulnerabilityAdvisorySeveritySummary { get; set; } = new();

    /// <summary>
    /// Number of own images with a base runtime warning
    /// </summary>
    public int RuntimeWarningCount { get; set; }

    /// <summary>
    /// Own images with a base runtime warning, as shown on the dashboard
    /// </summary>
    public IReadOnlyList<DashboardRuntimeWarningItemData> RuntimeWarnings { get; set; } = [];

    /// <summary>
    /// Indicates whether vulnerability scanning is enabled
    /// </summary>
    public bool VulnerabilityScanningEnabled { get; set; }

    /// <summary>
    /// Configuration hint that should be surfaced for the vulnerability setup
    /// </summary>
    public VulnerabilityConfigurationHintKind VulnerabilityConfigurationHint { get; set; }

    /// <summary>
    /// Recent scan list
    /// </summary>
    public IReadOnlyList<ScanHistoryItemData> RecentScans { get; set; } = [];

    #endregion // Properties
}