namespace DockerUpdateGuard.UI;

/// <summary>
/// Composes the texts and display decisions of the runtime container list
/// </summary>
internal static class RuntimeContainerListFormatter
{
    #region Methods

    /// <summary>
    /// Formats the meta text of the container inventory panel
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

    #endregion // Methods
}