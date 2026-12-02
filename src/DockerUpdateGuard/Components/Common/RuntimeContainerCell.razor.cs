using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Container cell of the runtime container tables: link, tag with resolved version and own image link
/// </summary>
public partial class RuntimeContainerCell
{
    #region Properties

    /// <summary>
    /// Runtime container to show
    /// </summary>
    [Parameter]
    public RuntimeContainerListItemData Container { get; set; } = new();

    #endregion // Properties
}