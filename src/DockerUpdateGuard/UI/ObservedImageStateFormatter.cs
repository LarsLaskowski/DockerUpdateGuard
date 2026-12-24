using DockerUpdateGuard.Data.Entities;

namespace DockerUpdateGuard.UI;

/// <summary>
/// Formats the state of an observed image
/// </summary>
internal static class ObservedImageStateFormatter
{
    #region Static methods

    /// <summary>
    /// Resolve the status text of a state
    /// </summary>
    /// <param name="stateReason">State reason</param>
    /// <returns>Status text</returns>
    public static string GetStatusText(ObservedImageStateReason stateReason)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Static methods
}