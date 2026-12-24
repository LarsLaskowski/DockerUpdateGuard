namespace DockerUpdateGuard.Data.Entities;

/// <summary>
/// Reason why an observed image is not tracked
/// </summary>
public enum ObservedImageStateReason
{
    /// <summary>
    /// No reason, the image is enabled
    /// </summary>
    None = 0,

    /// <summary>
    /// Disabled by the user
    /// </summary>
    DisabledByUser = 1,

    /// <summary>
    /// No longer listed in the Docker Hub account
    /// </summary>
    MissingFromAccount = 2,

    /// <summary>
    /// Deleted by the user and ignored by the account discovery
    /// </summary>
    Ignored = 3
}