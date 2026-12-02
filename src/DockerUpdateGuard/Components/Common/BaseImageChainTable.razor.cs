using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// BaseImageChainTable
/// </summary>
public partial class BaseImageChainTable
{
    #region Properties

    /// <summary>
    /// Base image relationships to show
    /// </summary>
    [Parameter]
    public IReadOnlyList<BaseImageRelationshipData> BaseImages { get; set; } = [];

    /// <summary>
    /// Text shown when there are no base images
    /// </summary>
    [Parameter]
    public string EmptyText { get; set; } = string.Empty;

    #endregion // Properties
}