namespace DockerUpdateGuard.UI;

/// <summary>
/// Number of recent scans with one status
/// </summary>
public class DashboardScanCountData
{
    #region Properties

    /// <summary>
    /// Scan status
    /// </summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// Number of scans with the status
    /// </summary>
    public int Count { get; set; }

    #endregion // Properties
}