using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Status dot with text for a scan status
/// </summary>
public partial class ScanStatusIndicator
{
    #region Constants

    /// <summary>
    /// Skeleton failure message
    /// </summary>
    private const string SkeletonMessage = "Skeleton: not implemented";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Scan status text
    /// </summary>
    [Parameter]
    public string? Status { get; set; }

#pragma warning disable S2325, CA1822 // Skeleton: removed with the implementation
    /// <summary>
    /// CSS classes of the indicator
    /// </summary>
    private string CssClass => throw new InvalidOperationException(SkeletonMessage);
#pragma warning restore S2325, CA1822 // Skeleton: removed with the implementation

    #endregion // Properties
}