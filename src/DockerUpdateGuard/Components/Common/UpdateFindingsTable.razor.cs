using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Table of update findings with their tag candidates, or an empty note
/// </summary>
public partial class UpdateFindingsTable
{
    #region Properties

    /// <summary>
    /// Update findings to show
    /// </summary>
    [Parameter]
    public IReadOnlyList<UpdateFindingViewData> Findings { get; set; } = [];

    /// <summary>
    /// Text shown when there are no findings
    /// </summary>
    [Parameter]
    public string EmptyText { get; set; } = string.Empty;

    #endregion // Properties
}