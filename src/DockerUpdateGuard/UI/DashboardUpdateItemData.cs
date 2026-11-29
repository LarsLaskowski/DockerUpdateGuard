namespace DockerUpdateGuard.UI;

/// <summary>
/// Dashboard list item of a running container with an available update
/// </summary>
public class DashboardUpdateItemData
{
    #region Properties

    /// <summary>
    /// Docker instance identifier
    /// </summary>
    public Guid DockerInstanceId { get; set; }

    /// <summary>
    /// Container identifier
    /// </summary>
    public string ContainerId { get; set; } = string.Empty;

    /// <summary>
    /// Container name
    /// </summary>
    public string ContainerName { get; set; } = string.Empty;

    /// <summary>
    /// Docker instance name
    /// </summary>
    public string DockerInstanceName { get; set; } = string.Empty;

    /// <summary>
    /// Tag the container currently runs
    /// </summary>
    public string CurrentTag { get; set; } = string.Empty;

    /// <summary>
    /// Version tag the current tag resolves to
    /// </summary>
    public string? ResolvedVersionTag { get; set; }

    /// <summary>
    /// Version tag of the available update
    /// </summary>
    public string? AvailableUpdateVersionTag { get; set; }

    #endregion // Properties
}