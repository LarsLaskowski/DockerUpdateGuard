using DockerUpdateGuard.Data.Entities;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// One stored container with its latest snapshot, finding and pin; the defaults are a pin that the latest scan confirmed
/// </summary>
internal sealed class PinViewSeed
{
    #region Properties

    /// <summary>
    /// Container identifier and name
    /// </summary>
    public string ContainerId { get; init; } = "container-a";

    /// <summary>
    /// Digest of the running image
    /// </summary>
    public string? RunningDigest { get; init; } = "sha256:run";

    /// <summary>
    /// Assessment status of the snapshot
    /// </summary>
    public UpdateAssessmentStatus Status { get; init; } = UpdateAssessmentStatus.UpdateAvailable;

    /// <summary>
    /// Assessment message of the snapshot
    /// </summary>
    public string? Message { get; init; } = "Pinned: Pinned tag '16.3' is the update target";

    /// <summary>
    /// Available update version of the snapshot
    /// </summary>
    public string? AvailableVersion { get; init; } = "16.3";

    /// <summary>
    /// Pinned tag, null without a pin
    /// </summary>
    public string? PinTag { get; init; } = "16.3";

    /// <summary>
    /// Pinned digest
    /// </summary>
    public string? PinDigest { get; init; } = "sha256:163";

    /// <summary>
    /// Repository the pin was made for
    /// </summary>
    public string PinRepository { get; init; } = "library/postgres";

    /// <summary>
    /// Time of the pin relative to the start of the scan run
    /// </summary>
    public TimeSpan PinnedAfterScanStart { get; init; } = TimeSpan.FromHours(-1);

    /// <summary>
    /// Has the snapshot an active finding that recommends the target?
    /// </summary>
    public bool HasFinding { get; init; } = true;

    /// <summary>
    /// Digest of the recommended tag 16.3 and of its candidate
    /// </summary>
    public string TargetDigest { get; init; } = "sha256:163";

    #endregion // Properties
}