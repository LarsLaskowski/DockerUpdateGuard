using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Resource usage cells: current CPU, memory and network values with their history charts and an empty-history message
/// </summary>
public partial class ResourceUsageCells
{
    #region Properties

    /// <summary>
    /// Current usage point
    /// </summary>
    [Parameter]
    public ResourceUsagePointViewData? CurrentUsage { get; set; }

    /// <summary>
    /// Usage history of the last 24 hours
    /// </summary>
    [Parameter]
    public IReadOnlyList<ResourceUsagePointViewData> History { get; set; } = [];

    /// <summary>
    /// Text shown when there is no history
    /// </summary>
    [Parameter]
    public string EmptyText { get; set; } = string.Empty;

    #endregion // Properties
}