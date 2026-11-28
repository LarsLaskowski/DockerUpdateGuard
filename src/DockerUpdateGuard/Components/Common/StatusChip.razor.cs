using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Colored chip showing a status text in a tone
/// </summary>
public partial class StatusChip
{
    #region Properties

    /// <summary>
    /// Chip text
    /// </summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>
    /// Tone of the chip
    /// </summary>
    [Parameter]
    public StatusTone Tone { get; set; }

    /// <summary>
    /// CSS classes of the chip
    /// </summary>
    private string CssClass => $"dug-chip dug-chip--{StatusToneFormatter.GetCssName(Tone)}";

    #endregion // Properties
}