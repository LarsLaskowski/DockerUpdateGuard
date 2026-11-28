using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Colored chip showing a status text in a tone
/// </summary>
public partial class StatusChip
{
    #region Constants

    /// <summary>
    /// Skeleton failure message
    /// </summary>
    private const string SkeletonMessage = "Skeleton: not implemented";

    #endregion // Constants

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

#pragma warning disable S2325, CA1822 // Skeleton: removed with the implementation
    /// <summary>
    /// CSS classes of the chip
    /// </summary>
    private string CssClass => throw new InvalidOperationException(SkeletonMessage);
#pragma warning restore S2325, CA1822 // Skeleton: removed with the implementation

    #endregion // Properties
}