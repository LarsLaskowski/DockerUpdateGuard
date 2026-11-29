namespace DockerUpdateGuard.UI;

/// <summary>
/// Composes the texts and names of the dashboard scan strip
/// </summary>
public static class DashboardScanStripFormatter
{
    #region Constants

    /// <summary>
    /// Message of the skeleton bodies
    /// </summary>
    private const string SkeletonMessage = "Skeleton: not implemented";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Counts the scans per status in display order
    /// </summary>
    /// <param name="scans">Recent scans</param>
    /// <returns>Status counts</returns>
    public static IReadOnlyList<DashboardScanCountData> GetStatusCounts(IReadOnlyList<ScanHistoryItemData> scans)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <summary>
    /// Formats one status count
    /// </summary>
    /// <param name="count">Status count</param>
    /// <returns>Count text</returns>
    public static string FormatCountText(DashboardScanCountData count)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <summary>
    /// Formats the accessible label of the strip
    /// </summary>
    /// <param name="counts">Status counts</param>
    /// <returns>Label text</returns>
    public static string FormatStripLabel(IReadOnlyList<DashboardScanCountData> counts)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <summary>
    /// Formats the title of a strip segment
    /// </summary>
    /// <param name="scan">Scan</param>
    /// <returns>Title text</returns>
    public static string FormatSegmentTitle(ScanHistoryItemData scan)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <summary>
    /// Maps a scan status to its segment CSS name
    /// </summary>
    /// <param name="status">Scan status</param>
    /// <returns>CSS name</returns>
    public static string GetSegmentCssName(string status)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <summary>
    /// Finds the first failed or partial scan with an error message
    /// </summary>
    /// <param name="scans">Recent scans</param>
    /// <returns>Scan or null</returns>
    public static ScanHistoryItemData? FindLatestProblemScan(IReadOnlyList<ScanHistoryItemData> scans)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <summary>
    /// Formats the line describing a problem scan
    /// </summary>
    /// <param name="scan">Problem scan</param>
    /// <returns>Line text</returns>
    public static string FormatProblemScanLine(ScanHistoryItemData scan)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    #endregion // Methods
}