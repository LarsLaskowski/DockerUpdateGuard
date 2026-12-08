using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Weighted bar of the active findings by severity
/// </summary>
public partial class SeverityBar
{
    #region Fields

    /// <summary>
    /// Segments of the severities with at least one finding, in the order critical, high, medium, low
    /// </summary>
    private List<(string Name, int Count)> _segments = [];

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Severity summary to show
    /// </summary>
    [Parameter]
    public VulnerabilitySeveritySummaryViewData? Summary { get; set; }

    /// <summary>
    /// Spoken label of the severity distribution
    /// </summary>
    private string Label => $"Severity distribution: {string.Join(", ", _segments.Select(segment => $"{segment.Count} {segment.Name}"))}";

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Create the segments of the severities with at least one finding
    /// </summary>
    /// <param name="summary">Severity summary</param>
    /// <returns>Segments in the order critical, high, medium, low</returns>
    private static List<(string Name, int Count)> CreateSegments(VulnerabilitySeveritySummaryViewData? summary)
    {
        var segments = new List<(string Name, int Count)>();

        if (summary is null)
        {
            return segments;
        }

        AddSegment(segments, "critical", summary.CriticalCount);
        AddSegment(segments, "high", summary.HighCount);
        AddSegment(segments, "medium", summary.MediumCount);
        AddSegment(segments, "low", summary.LowCount + summary.OtherCount);

        return segments;
    }

    /// <summary>
    /// Add a segment when its count is above zero
    /// </summary>
    /// <param name="segments">Segments</param>
    /// <param name="name">Severity name</param>
    /// <param name="count">Number of findings</param>
    private static void AddSegment(List<(string Name, int Count)> segments, string name, int count)
    {
        if (count > 0)
        {
            segments.Add((name, count));
        }
    }

    #endregion // Static methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        _segments = CreateSegments(Summary);
    }

    #endregion // ComponentBase
}