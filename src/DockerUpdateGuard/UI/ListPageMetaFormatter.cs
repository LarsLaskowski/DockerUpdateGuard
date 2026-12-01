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
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    /// <summary>
    /// Formats the meta text of the Docker Instances panel
    /// </summary>
    /// <param name="instances">Listed Docker instances</param>
    /// <returns>Meta text</returns>
    public static string FormatDockerInstancesMeta(IReadOnlyList<DockerInstanceListItemData> instances)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    /// <summary>
    /// Formats the meta text of the Scan History panel
    /// </summary>
    /// <param name="scans">Listed scans</param>
    /// <returns>Meta text</returns>
    public static string FormatScanHistoryMeta(IReadOnlyList<ScanHistoryItemData> scans)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Methods
}