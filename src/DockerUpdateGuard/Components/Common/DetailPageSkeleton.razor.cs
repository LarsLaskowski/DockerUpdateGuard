using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Skeleton placeholder that mirrors a detail page while data is loading
/// </summary>
public partial class DetailPageSkeleton
{
    #region Properties

    /// <summary>
    /// Whether the skeleton renders the details column next to the main panels
    /// </summary>
    [Parameter]
    public bool ShowDetailsColumn { get; set; } = true;

    #endregion // Properties
}