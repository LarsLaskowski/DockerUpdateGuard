using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Page header with title, description, breadcrumb and actions
/// </summary>
public partial class PageHeader
{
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
    /// Rich content shown below the title in place of the plain description
    /// </summary>
    [Parameter]
    public RenderFragment? DescriptionContent { get; set; }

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
    /// Content shown next to the title in the title row
    /// </summary>
    [Parameter]
    public RenderFragment? TitleContent { get; set; }

    #endregion // Properties
}