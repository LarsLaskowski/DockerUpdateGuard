using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Chart of the resource usage history of a container
/// </summary>
public partial class ResourceHistoryChart
{
    #region Properties

    /// <summary>
    /// Resource usage history to chart
    /// </summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<ResourceUsagePointViewData> History { get; set; } = [];

    /// <summary>
    /// Kind of resource history to chart
    /// </summary>
    [Parameter]
    public ResourceHistoryChartKind Kind { get; set; }

    #endregion // Properties
}