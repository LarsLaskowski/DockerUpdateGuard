namespace DockerUpdateGuard.UI;

/// <summary>
/// Composes the texts and display decisions of the runtime container list
/// </summary>
internal static class RuntimeContainerListFormatter
{
    #region Methods

    /// <summary>
    /// Formats the inventory meta text shown in the page header
    /// </summary>
    /// <param name="containers">Listed runtime containers</param>
    /// <returns>Meta text</returns>
    public static string FormatInventoryMeta(IReadOnlyList<RuntimeContainerListItemData> containers)
    {
        var instanceCount = containers.Select(container => container.DockerInstanceId)
                                      .Distinct()
                                      .Count();

        return $"{DashboardTextFormatter.FormatCount(containers.Count, "container", "containers")} on {DashboardTextFormatter.FormatCount(instanceCount, "Docker instance", "Docker instances")}";
    }

    /// <summary>
    /// Formats the count line of the active findings
    /// </summary>
    /// <param name="summary">Active finding counts per severity</param>
    /// <returns>Count line</returns>
    public static string FormatActiveFindings(VulnerabilitySeveritySummaryViewData summary)
    {
        if (summary.TotalCount == 0)
        {
            return string.Empty;
        }

        var counts = new List<string>();

        AddCount(counts, summary.CriticalCount, "critical");
        AddCount(counts, summary.HighCount, "high");
        AddCount(counts, summary.MediumCount, "medium");
        AddCount(counts, summary.LowCount, "low");
        AddCount(counts, summary.OtherCount, "unknown");

        return $"{summary.TotalCount} active · {string.Join(", ", counts)}";
    }

    /// <summary>
    /// Determines whether the vulnerability status is shown as a chip beside the severity chip
    /// </summary>
    /// <param name="container">Listed runtime container</param>
    /// <returns><c>true</c> when the status chip is shown</returns>
    public static bool IsStatusShownBesideSeverity(RuntimeContainerListItemData container)
    {
        return container.VulnerabilitySeveritySummary.TotalCount > 0
               && string.Equals(container.VulnerabilityStatus, "Findings detected", StringComparison.OrdinalIgnoreCase) == false;
    }

    #endregion // Methods

    #region Helper methods

    /// <summary>
    /// Adds a count text when the count is above zero
    /// </summary>
    /// <param name="counts">Count texts</param>
    /// <param name="count">Count</param>
    /// <param name="label">Severity label</param>
    private static void AddCount(List<string> counts, int count, string label)
    {
        if (count > 0)
        {
            counts.Add($"{count} {label}");
        }
    }

    #endregion // Helper methods
}