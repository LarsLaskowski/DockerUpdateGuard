namespace DockerUpdateGuard.UI;

/// <summary>
/// Dashboard list item of an own image with a base runtime warning
/// </summary>
public class DashboardRuntimeWarningItemData
{
    #region Properties

    /// <summary>
    /// Observed image identifier
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Image name
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Summary of the base runtime alert
    /// </summary>
    public string BaseRuntimeAlertSummary { get; set; } = string.Empty;

    #endregion // Properties
}