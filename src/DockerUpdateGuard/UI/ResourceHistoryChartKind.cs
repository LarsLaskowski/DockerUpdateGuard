namespace DockerUpdateGuard.UI;

/// <summary>
/// Kind of resource history a chart shows
/// </summary>
public enum ResourceHistoryChartKind
{
    /// <summary>
    /// No kind set
    /// </summary>
    NotSet = 0,

    /// <summary>
    /// CPU usage
    /// </summary>
    Cpu,

    /// <summary>
    /// Memory usage
    /// </summary>
    Memory,

    /// <summary>
    /// Network traffic
    /// </summary>
    Network
}