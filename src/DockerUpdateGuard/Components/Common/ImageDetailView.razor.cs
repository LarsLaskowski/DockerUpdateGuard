using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Shared view of the my image and observed image detail pages
/// </summary>
public partial class ImageDetailView
{
    #region Properties

    /// <summary>
    /// Image detail to render
    /// </summary>
    [Parameter]
    public ObservedImageDetailViewData Detail { get; set; } = new();

    /// <summary>
    /// Kind of the page that hosts the view
    /// </summary>
    [Parameter]
    public ImageDetailPageKind PageKind { get; set; }

    /// <summary>
    /// Route key of the displayed image, which resets the rescan control on a route change
    /// </summary>
    [Parameter]
    public string RouteKey { get; set; } = string.Empty;

    /// <summary>
    /// Raised after a manual rescan completed
    /// </summary>
    [Parameter]
    public EventCallback OnRescanned { get; set; }

    #endregion // Properties
}