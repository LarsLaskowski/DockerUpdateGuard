namespace DockerUpdateGuard.UI;

/// <summary>
/// Update check of a runtime container shown in its check history
/// </summary>
public class ContainerCheckViewData
{
    #region Properties

    /// <summary>
    /// Time the snapshot was recorded
    /// </summary>
    public DateTimeOffset RecordedAtUtc { get; set; }

    /// <summary>
    /// Update assessment status display name
    /// </summary>
    public string UpdateStatus { get; set; } = "Not evaluated";

    /// <summary>
    /// Update assessment message
    /// </summary>
    public string? UpdateMessage { get; set; }

    /// <summary>
    /// Trigger source of the stored scan run, null without a stored run
    /// </summary>
    public string? TriggerSource { get; set; }

    #endregion // Properties
}