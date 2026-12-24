namespace DockerUpdateGuard.Images.Enums;

/// <summary>
/// Outcome of the synchronization of one discovered repository
/// </summary>
internal enum RepositorySynchronizationOutcome
{
    /// <summary>
    /// No outcome set
    /// </summary>
    NotSet = 0,

    /// <summary>
    /// The repository was synchronized
    /// </summary>
    Synchronized,

    /// <summary>
    /// The repository was skipped because the user disabled or ignored its image
    /// </summary>
    SkippedByUserDecision,

    /// <summary>
    /// The repository was skipped for another reason
    /// </summary>
    Skipped
}