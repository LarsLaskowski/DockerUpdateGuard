namespace DockerUpdateGuard.UI;

/// <summary>
/// Outcome of a state action of an observed image
/// </summary>
public class ObservedImageActionResult
{
    #region Properties

    /// <summary>
    /// Executed action
    /// </summary>
    public ObservedImageAction Action { get; set; }

    /// <summary>
    /// Error message, or <c>null</c> on success
    /// </summary>
    public string? ErrorMessage { get; set; }

    #endregion // Properties
}