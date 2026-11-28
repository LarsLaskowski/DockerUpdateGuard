using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Weighted bar of the active findings by severity
/// </summary>
public partial class SeverityBar
{
    #region Constants

    /// <summary>
    /// Skeleton failure message
    /// </summary>
    private const string SkeletonMessage = "Skeleton: not implemented";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Severity summary to show
    /// </summary>
    [Parameter]
    public VulnerabilitySeveritySummaryViewData? Summary { get; set; }

#pragma warning disable S2325, CA1822 // Skeleton: removed with the implementation
    /// <summary>
    /// Spoken label of the severity distribution
    /// </summary>
    private string Label => throw new InvalidOperationException(SkeletonMessage);
#pragma warning restore S2325, CA1822 // Skeleton: removed with the implementation

    #endregion // Properties
}