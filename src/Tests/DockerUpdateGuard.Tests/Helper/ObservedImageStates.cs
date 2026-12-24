using DockerUpdateGuard.Data.Entities;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Puts observed images of test data into a stored state
/// </summary>
internal static class ObservedImageStates
{
    #region Static methods

    /// <summary>
    /// Set the enabled flag and the reason of an image as the database holds them
    /// </summary>
    /// <param name="observedImage">Observed image</param>
    /// <param name="stateReason">Reason of the state</param>
    /// <returns>The image</returns>
    public static ObservedImage Apply(ObservedImage observedImage, ObservedImageStateReason stateReason)
    {
        observedImage.StateReason = stateReason;
        observedImage.IsEnabled = stateReason == ObservedImageStateReason.None;

        return observedImage;
    }

    #endregion // Static methods
}