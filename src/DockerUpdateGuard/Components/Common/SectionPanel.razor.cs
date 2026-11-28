using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Panel with a titled header and a body
/// </summary>
public partial class SectionPanel
{
    #region Constants

    /// <summary>
    /// Skeleton failure message
    /// </summary>
    private const string SkeletonMessage = "Skeleton: not implemented";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Panel title
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Meta text beside the title
    /// </summary>
    [Parameter]
    public string? Meta { get; set; }

    /// <summary>
    /// Extra header content
    /// </summary>
    [Parameter]
    public RenderFragment? HeaderContent { get; set; }

    /// <summary>
    /// Panel body
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Indicates whether the body has no padding
    /// </summary>
    [Parameter]
    public bool Flush { get; set; }

#pragma warning disable S2325, CA1822 // Skeleton: removed with the implementation
    /// <summary>
    /// CSS classes of the panel
    /// </summary>
    private string CssClass => throw new InvalidOperationException(SkeletonMessage);
#pragma warning restore S2325, CA1822 // Skeleton: removed with the implementation

    #endregion // Properties
}