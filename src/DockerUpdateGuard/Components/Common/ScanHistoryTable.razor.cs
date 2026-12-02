using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// ScanHistoryTable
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