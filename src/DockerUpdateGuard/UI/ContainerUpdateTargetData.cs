namespace DockerUpdateGuard.UI;

/// <summary>
/// Effective update target of a runtime container
/// </summary>
public class ContainerUpdateTargetData
{
    #region Properties

    /// <summary>
    /// Target tag
    /// </summary>
    public string Tag { get; set; } = string.Empty;

    /// <summary>
    /// Optional target digest
    /// </summary>
    public string? Digest { get; set; }

    #endregion // Properties
}