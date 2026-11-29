namespace DockerUpdateGuard.UI;

/// <summary>
/// One coloured part of the dashboard headline
/// </summary>
public class DashboardHeadlineSegmentData
{
    #region Properties

    /// <summary>
    /// Segment text
    /// </summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// Segment tone
    /// </summary>
    public StatusTone Tone { get; set; }

    #endregion // Properties
}