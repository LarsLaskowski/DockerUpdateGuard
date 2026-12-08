using DockerUpdateGuard.Data.Entities;

namespace DockerUpdateGuard.UI;

/// <summary>
/// Composes the texts and names of the dashboard scan strip
/// </summary>
public static class DashboardScanStripFormatter
{
    #region Constants

    /// <summary>
    /// Name of the pending status, also the CSS name of every unknown status
    /// </summary>
    private const string PendingStatus = nameof(ScanRunStatus.Pending);

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Scan statuses in display order
    /// </summary>
    private static readonly string[] _statusOrder = [nameof(ScanRunStatus.Succeeded), nameof(ScanRunStatus.Running), PendingStatus, nameof(ScanRunStatus.Partial), nameof(ScanRunStatus.Failed)];

    #endregion // Fields

    #region Static methods

    /// <summary>
    /// Counts the scans per status in display order
    /// </summary>
    /// <param name="scans">Recent scans</param>
    /// <returns>Status counts</returns>
    public static IReadOnlyList<DashboardScanCountData> GetStatusCounts(IReadOnlyList<ScanHistoryItemData> scans)
    {
        return [
                   .. _statusOrder.Select(status => new DashboardScanCountData
                                                    {
                                                        Status = status,
                                                        Count = scans.Count(scan => scan.Status == status),
                                                    })
                                  .Where(count => count.Count > 0)
               ];
    }

    /// <summary>
    /// Formats one status count
    /// </summary>
    /// <param name="count">Status count</param>
    /// <returns>Count text</returns>
    public static string FormatCountText(DashboardScanCountData count)
    {
        return $"{count.Count} {count.Status.ToLowerInvariant()}";
    }

    /// <summary>
    /// Formats the accessible label of the strip
    /// </summary>
    /// <param name="counts">Status counts</param>
    /// <returns>Label text</returns>
    public static string FormatStripLabel(IReadOnlyList<DashboardScanCountData> counts)
    {
        return string.Join(", ", counts.Select(FormatCountText));
    }

    /// <summary>
    /// Formats the title of a strip segment
    /// </summary>
    /// <param name="scan">Scan</param>
    /// <returns>Title text</returns>
    public static string FormatSegmentTitle(ScanHistoryItemData scan)
    {
        var subject = string.IsNullOrEmpty(scan.SubjectName) ? string.Empty : $"{scan.SubjectName} · ";

        return $"{scan.Type} · {subject}{scan.Status} · {TimestampFormatter.Format(scan.StartedAtUtc)}";
    }

    /// <summary>
    /// Maps a scan status to its segment CSS name
    /// </summary>
    /// <param name="status">Scan status</param>
    /// <returns>CSS name</returns>
    public static string GetSegmentCssName(string status)
    {
        return _statusOrder.Contains(status) && status != PendingStatus
                   ? status.ToLowerInvariant()
                   : PendingStatus.ToLowerInvariant();
    }

    /// <summary>
    /// Finds the first failed or partial scan with an error message
    /// </summary>
    /// <param name="scans">Recent scans</param>
    /// <returns>Scan or null</returns>
    public static ScanHistoryItemData? FindLatestProblemScan(IReadOnlyList<ScanHistoryItemData> scans)
    {
        return scans.FirstOrDefault(scan => (scan.Status == nameof(ScanRunStatus.Failed) || scan.Status == nameof(ScanRunStatus.Partial))
                                            && string.IsNullOrEmpty(scan.ErrorMessage) == false);
    }

    /// <summary>
    /// Formats the line describing a problem scan
    /// </summary>
    /// <param name="scan">Problem scan</param>
    /// <returns>Line text</returns>
    public static string FormatProblemScanLine(ScanHistoryItemData scan)
    {
        var subject = string.IsNullOrEmpty(scan.SubjectName) ? string.Empty : $"{scan.SubjectName} · ";

        return $"{subject}{scan.ErrorMessage}";
    }

    #endregion // Static methods
}