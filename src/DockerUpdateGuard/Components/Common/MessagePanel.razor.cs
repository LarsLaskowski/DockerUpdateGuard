using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Panel with a title and a text for error and not-found pages
/// </summary>
public partial class MessagePanel
{
    #region Properties

    /// <summary>
    /// Title of the panel
    /// </summary>
    [Parameter]
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Text below the title
    /// </summary>
    [Parameter]
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// Additional content below the text
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    #endregion // Properties
}