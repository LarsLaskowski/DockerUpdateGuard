namespace DockerUpdateGuard.Data.Entities;

/// <summary>
/// Observed target image configured by the user
/// </summary>
public class ObservedImage
{
    #region Properties

    /// <summary>
    /// Entity identifier
    /// </summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Display name
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Optional description
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Indicates whether monitoring is enabled
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Reason why the image is not enabled
    /// </summary>
    public ObservedImageStateReason StateReason { get; set; }

    /// <summary>
    /// Timestamp of the last state change
    /// </summary>
    public DateTimeOffset? StateChangedAtUtc { get; set; }

    /// <summary>
    /// Registration source
    /// </summary>
    public RegistrationSource Source { get; set; } = RegistrationSource.Manual;

    /// <summary>
    /// Creation timestamp
    /// </summary>
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Last update timestamp
    /// </summary>
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Current normalized image version identifier
    /// </summary>
    public Guid CurrentImageVersionId { get; set; }

    /// <summary>
    /// Current normalized image version
    /// </summary>
    public ImageVersion CurrentImageVersion { get; set; } = null!;

    /// <summary>
    /// Related scan runs
    /// </summary>
    public ICollection<ScanRun> ScanRuns { get; } = [];

    /// <summary>
    /// Related update findings
    /// </summary>
    public ICollection<UpdateFinding> UpdateFindings { get; } = [];

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Set the state of the image, keeping the enabled flag and the reason in step
    /// </summary>
    /// <param name="stateReason">Reason of the new state</param>
    /// <param name="changedAtUtc">Timestamp of the change</param>
    public void SetState(ObservedImageStateReason stateReason, DateTimeOffset changedAtUtc)
    {
        var isEnabled = stateReason == ObservedImageStateReason.None;

        if (StateReason == stateReason && IsEnabled == isEnabled)
        {
            return;
        }

        StateReason = stateReason;
        IsEnabled = isEnabled;
        StateChangedAtUtc = changedAtUtc;
        UpdatedAtUtc = changedAtUtc;
    }

    #endregion // Methods
}