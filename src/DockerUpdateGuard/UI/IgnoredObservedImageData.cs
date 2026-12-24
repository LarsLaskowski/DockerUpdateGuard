namespace DockerUpdateGuard.UI;

/// <summary>
/// Ignored observed image list item
/// </summary>
public class IgnoredObservedImageData
{
    #region Properties

    /// <summary>
    /// Observed image identifier
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Observed image name
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Registry and repository of the image
    /// </summary>
    public string Repository { get; set; } = string.Empty;

    /// <summary>
    /// Timestamp since which the image is ignored
    /// </summary>
    public DateTimeOffset? IgnoredAtUtc { get; set; }

    #endregion // Properties
}