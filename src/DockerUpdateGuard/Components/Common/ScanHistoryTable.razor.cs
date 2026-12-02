using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Table of scan runs with status indicator, trigger, start time and error
/// </summary>
public partial class ScanHistoryTable
{
    #region Properties

    /// <summary>
    /// Scan history items to show
    /// </summary>
    [Parameter]
    public IReadOnlyList<ScanHistoryItemData> Scans { get; set; } = [];

    #endregion // Properties
}