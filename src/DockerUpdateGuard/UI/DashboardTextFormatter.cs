namespace DockerUpdateGuard.UI;

/// <summary>
/// Composes the user-visible texts of the dashboard
/// </summary>
public static class DashboardTextFormatter
{
    #region Methods

    /// <summary>
    /// Builds the coloured parts of the headline
    /// </summary>
    /// <param name="updateCount">Number of updates</param>
    /// <param name="runtimeWarningCount">Number of runtime warnings</param>
    /// <param name="vulnerabilityCount">Number of vulnerabilities</param>
    /// <returns>Headline segments</returns>
    public static IReadOnlyList<DashboardHeadlineSegmentData> GetHeadlineSegments(int updateCount, int runtimeWarningCount, int vulnerabilityCount)
    {
        var parts = new List<DashboardHeadlineSegmentData>();

        if (updateCount > 0)
        {
            parts.Add(CreateSegment(FormatCount(updateCount, "update", "updates"), StatusTone.Warning));
        }

        if (runtimeWarningCount > 0)
        {
            parts.Add(CreateSegment(FormatCount(runtimeWarningCount, "runtime warning", "runtime warnings"), StatusTone.Warning));
        }

        if (vulnerabilityCount > 0)
        {
            parts.Add(CreateSegment(FormatCount(vulnerabilityCount, "vulnerability", "vulnerabilities"), StatusTone.Danger));
        }

        if (parts.Count == 0)
        {
            return [CreateSegment("Everything is up to date.", StatusTone.Success)];
        }

        var segments = new List<DashboardHeadlineSegmentData>();

        for (var index = 0; index < parts.Count; index++)
        {
            if (index > 0)
            {
                segments.Add(CreateSegment(index == parts.Count - 1 ? " and " : ", ", StatusTone.Neutral));
            }

            segments.Add(parts[index]);
        }

        var isSingleItem = parts.Count == 1 && (updateCount + runtimeWarningCount + vulnerabilityCount) == 1;

        segments.Add(CreateSegment(isSingleItem ? " needs attention." : " need attention.", StatusTone.Neutral));

        return segments;
    }

    /// <summary>
    /// Formats a count with its singular or plural noun
    /// </summary>
    /// <param name="count">Count</param>
    /// <param name="singular">Singular noun</param>
    /// <param name="plural">Plural noun</param>
    /// <returns>Count text</returns>
    public static string FormatCount(int count, string singular, string plural)
    {
        return $"{count} {(count == 1 ? singular : plural)}";
    }

    /// <summary>
    /// Formats the sub line under the headline
    /// </summary>
    /// <param name="dashboard">Dashboard view data</param>
    /// <returns>Sub line text</returns>
    public static string FormatSubLine(DashboardViewData dashboard)
    {
        var assetCount = dashboard.ObservedImageCount + dashboard.MyImageCount + dashboard.RuntimeContainerCount;
        var lastActivity = dashboard.RecentScans.Count > 0
                               ? TimestampFormatter.Format(dashboard.RecentScans[0].StartedAtUtc)
                               : "no scans yet";

        return $"{FormatCount(assetCount, "protected asset", "protected assets")} on {FormatCount(dashboard.DockerInstanceCount, "Docker instance", "Docker instances")} · last activity {lastActivity}";
    }

    /// <summary>
    /// Formats the footer link text of a list
    /// </summary>
    /// <param name="totalCount">Total number of entries</param>
    /// <param name="shownCount">Number of shown entries</param>
    /// <param name="pageName">Name of the target page</param>
    /// <returns>Footer link text</returns>
    public static string FormatFooterLink(int totalCount, int shownCount, string pageName)
    {
        return totalCount > shownCount
                   ? $"{totalCount - shownCount} more in {pageName}"
                   : $"Open {pageName}";
    }

    /// <summary>
    /// Formats the current tag of an update row
    /// </summary>
    /// <param name="item">Update item</param>
    /// <returns>Current tag text</returns>
    public static string FormatCurrentTag(DashboardUpdateItemData item)
    {
        return string.IsNullOrWhiteSpace(item.ResolvedVersionTag)
                   ? item.CurrentTag
                   : $"{item.CurrentTag} ({item.ResolvedVersionTag})";
    }

    /// <summary>
    /// Formats the title of a vulnerability row
    /// </summary>
    /// <param name="item">Vulnerability item</param>
    /// <returns>Title text</returns>
    public static string FormatVulnerabilityTitle(DashboardVulnerabilityItemData item)
    {
        return item.AffectedPackages.Count > 0
                   ? string.Join(", ", item.AffectedPackages)
                   : item.AdvisoryId;
    }

    /// <summary>
    /// Formats the advisory id suffix of a vulnerability row title, or null when the title already is the advisory id
    /// </summary>
    /// <param name="item">Vulnerability item</param>
    /// <returns>Suffix text, or null when none is needed</returns>
    public static string? FormatVulnerabilityAdvisorySuffix(DashboardVulnerabilityItemData item)
    {
        if (string.IsNullOrWhiteSpace(item.AdvisoryId)
            || string.Equals(FormatVulnerabilityTitle(item), item.AdvisoryId, StringComparison.Ordinal))
        {
            return null;
        }

        return $", {item.AdvisoryId}";
    }

    /// <summary>
    /// Formats the detail line of a vulnerability row
    /// </summary>
    /// <param name="item">Vulnerability item</param>
    /// <returns>Detail text</returns>
    public static string FormatVulnerabilityDetail(DashboardVulnerabilityItemData item)
    {
        var fix = item.FixedVersions.Count > 0
                      ? $"Fixed in {string.Join(", ", item.FixedVersions)}"
                      : "No fix available";

        return $"{fix} · {FormatCount(item.AffectedContainerCount, "running container", "running containers")}";
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Creates a headline segment
    /// </summary>
    /// <param name="text">Segment text</param>
    /// <param name="tone">Segment tone</param>
    /// <returns>Headline segment</returns>
    private static DashboardHeadlineSegmentData CreateSegment(string text, StatusTone tone)
    {
        return new DashboardHeadlineSegmentData
               {
                   Text = text,
                   Tone = tone,
               };
    }

    #endregion // Static methods
}