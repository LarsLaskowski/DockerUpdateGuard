using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Table of the base image chain with each base image's vulnerabilities, or an empty note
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