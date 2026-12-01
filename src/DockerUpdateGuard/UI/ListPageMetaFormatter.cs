namespace DockerUpdateGuard.UI;

/// <summary>
/// Composes the meta texts of the list page panels
/// </summary>
internal static class ListPageMetaFormatter
{
    #region Methods

    /// <summary>
    /// Formats the meta text of the My Images panel
    /// </summary>
    /// <param name="images">Listed images</param>
    /// <returns>Meta text</returns>
    public static string FormatMyImagesMeta(IReadOnlyList<ObservedImageListItemData> images)
    {
        var running = images.Count(image => image.LinkedRuntimeContainerCount > 0);

        return $"{DashboardTextFormatter.FormatCount(images.Count, "image", "images")} · {running} running";
    }

    /// <summary>
    /// Formats the meta text of the Docker Instances panel
    /// </summary>
    /// <param name="instances">Listed Docker instances</param>
    /// <returns>Meta text</returns>
    public static string FormatDockerInstancesMeta(IReadOnlyList<DockerInstanceListItemData> instances)
    {
        var containers = instances.Sum(instance => instance.RuntimeContainerCount);

        return $"{DashboardTextFormatter.FormatCount(instances.Count, "instance", "instances")} · {DashboardTextFormatter.FormatCount(containers, "container", "containers")}";
    }

    /// <summary>
    /// Formats the meta text of the Scan History panel
    /// </summary>
    /// <param name="scans">Listed scans</param>
    /// <returns>Meta text</returns>
    public static string FormatScanHistoryMeta(IReadOnlyList<ScanHistoryItemData> scans)
    {
        return string.Join(" · ", DashboardScanStripFormatter.GetStatusCounts(scans).Select(DashboardScanStripFormatter.FormatCountText));
    }

    #endregion // Methods
}