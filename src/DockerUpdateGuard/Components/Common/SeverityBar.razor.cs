using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Weighted bar of the active findings by severity
/// </summary>
public partial class SeverityBar
{
    #region Properties

    /// <summary>
    /// Severity summary to show
    /// </summary>
    [Parameter]
    public VulnerabilitySeveritySummaryViewData? Summary { get; set; }

    /// <summary>
    /// Segments of the severities with at least one finding, in the order critical, high, medium, low
    /// </summary>
    private List<(string Name, int Count)> Segments
    {
        get
        {
            var segments = new List<(string Name, int Count)>();

            if (Summary is null)
            {
                return segments;
            }

            AddSegment(segments, "critical", Summary.CriticalCount);
            AddSegment(segments, "high", Summary.HighCount);
            AddSegment(segments, "medium", Summary.MediumCount);
            AddSegment(segments, "low", Summary.LowCount + Summary.OtherCount);

            return segments;
        }
    }

    /// <summary>
    /// Spoken label of the severity distribution
    /// </summary>
    private string Label => $"Severity distribution: {string.Join(", ", Segments.Select(segment => $"{segment.Count} {segment.Name}"))}";

    #endregion // Properties

    #region Static methods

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
}