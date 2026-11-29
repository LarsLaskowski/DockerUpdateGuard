using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Status dot with text for a scan status
/// </summary>
public partial class ScanStatusIndicator
{
    #region Properties

    /// <summary>
    /// Scan status text
    /// </summary>
    [Parameter]
    public string? Status { get; set; }

    /// <summary>
    /// CSS classes of the indicator
    /// </summary>
    private string CssClass => $"dug-status dug-status--{StatusToneFormatter.GetCssName(StatusToneFormatter.GetStatusTone(Status))}";

    #endregion // Properties
}