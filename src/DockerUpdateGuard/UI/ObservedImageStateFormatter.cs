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
        return stateReason switch
               {
                   ObservedImageStateReason.None => "Enabled",
                   ObservedImageStateReason.DisabledByUser => "Disabled",
                   ObservedImageStateReason.MissingFromAccount => "Missing from account",
                   _ => "Ignored",
               };
    }

    #endregion // Static methods
}