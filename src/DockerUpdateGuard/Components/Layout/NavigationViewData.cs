namespace DockerUpdateGuard.Components.Layout;

/// <summary>
/// Navigation state shared by the header row and the drawer
/// </summary>
public sealed class NavigationViewData
{
    #region Properties

    /// <summary>
    /// Whether the My Images entry is shown
    /// </summary>
    public bool ShowMyImages { get; init; }

    /// <summary>
    /// Whether the Base Images entry is shown
    /// </summary>
    public bool ShowBaseImages { get; init; }

    /// <summary>
    /// Version displayed at the end of every page and in the drawer
    /// </summary>
    public string DisplayVersion { get; init; } = "unknown";

    #endregion // Properties
}