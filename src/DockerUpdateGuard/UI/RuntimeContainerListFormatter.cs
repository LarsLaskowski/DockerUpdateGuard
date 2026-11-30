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
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    /// <summary>
    /// Formats the count line of the active findings
    /// </summary>
    /// <param name="summary">Active finding counts per severity</param>
    /// <returns>Count line</returns>
    public static string FormatActiveFindings(VulnerabilitySeveritySummaryViewData summary)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    /// <summary>
    /// Determines whether the vulnerability status is shown as a chip beside the severity chip
    /// </summary>
    /// <param name="container">Listed runtime container</param>
    /// <returns><c>true</c> when the status chip is shown</returns>
    public static bool IsStatusShownBesideSeverity(RuntimeContainerListItemData container)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Methods
}