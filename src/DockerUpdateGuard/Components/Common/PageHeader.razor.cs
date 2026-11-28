using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Page header with title, description, breadcrumb and actions
/// </summary>
public partial class PageHeader
{
    #region Constants

    /// <summary>
    /// Skeleton failure message
    /// </summary>
    private const string SkeletonMessage = "Skeleton: not implemented";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Page title
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Description below the title
    /// </summary>
    [Parameter]
    public string? Description { get; set; }

    /// <summary>
    /// Actions shown beside the title
    /// </summary>
    [Parameter]
    public RenderFragment? Actions { get; set; }

    /// <summary>
    /// Breadcrumb shown above the title
    /// </summary>
    [Parameter]
    public RenderFragment? Breadcrumb { get; set; }

    /// <summary>
    /// Content replacing the plain title text
    /// </summary>
    [Parameter]
    public RenderFragment? TitleContent { get; set; }

#pragma warning disable S2325, CA1822 // Skeleton: removed with the implementation
    /// <summary>
    /// CSS classes of the header
    /// </summary>
    private string CssClass => throw new InvalidOperationException(SkeletonMessage);
#pragma warning restore S2325, CA1822 // Skeleton: removed with the implementation

    #endregion // Properties
}