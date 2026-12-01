using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Panel with a titled header and a body
/// </summary>
public partial class SectionPanel
{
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
    /// Title content shown instead of the title text
    /// </summary>
    [Parameter]
    public RenderFragment? TitleContent { get; set; }

    /// <summary>
    /// Subtitle content shown beside the title
    /// </summary>
    [Parameter]
    public RenderFragment? SubtitleContent { get; set; }

    /// <summary>
    /// Header content shown instead of the meta text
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

    /// <summary>
    /// CSS classes of the panel
    /// </summary>
    private string CssClass => Flush ? "dug-panel dug-panel--flush" : "dug-panel";

    #endregion // Properties
}