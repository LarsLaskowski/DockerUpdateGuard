namespace DockerUpdateGuard.UI;

/// <summary>
/// State action of an observed image
/// </summary>
public enum ObservedImageAction
{
    /// <summary>
    /// No action set
    /// </summary>
    NotSet = 0,

    /// <summary>
    /// Disable the image
    /// </summary>
    Disable,

    /// <summary>
    /// Enable the image
    /// </summary>
    Enable,

    /// <summary>
    /// Delete the image
    /// </summary>
    Delete,

    /// <summary>
    /// Restore an ignored image
    /// </summary>
    Restore
}