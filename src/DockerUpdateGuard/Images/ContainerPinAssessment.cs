using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images.Enums;

namespace DockerUpdateGuard.Images;

/// <summary>
/// Derivation of the state of a pinned tag from the pin and the latest snapshot
/// </summary>
internal static class ContainerPinAssessment
{
    #region Const fields

    /// <summary>
    /// Prefix of the assessment message of a snapshot that was evaluated with a pin
    /// </summary>
    public const string MessagePrefix = "Pinned: ";

    #endregion // Const fields

    #region Static methods

    /// <summary>
    /// Was the snapshot evaluated with a pin?
    /// </summary>
    /// <param name="snapshot">Container snapshot</param>
    /// <returns>True when the snapshot was evaluated with a pin</returns>
    public static bool IsEvaluatedWithPin(ContainerSnapshot snapshot)
    {
        return snapshot.UpdateAssessmentStatus != UpdateAssessmentStatus.Failed
               && snapshot.UpdateAssessmentMessage?.StartsWith(MessagePrefix, StringComparison.Ordinal) == true;
    }

    /// <summary>
    /// Does a pin in this state belong to the repository of the current image?
    /// </summary>
    /// <param name="state">State of the pin</param>
    /// <returns>True when the pin belongs to the repository of the current image</returns>
    public static bool IsForCurrentImage(ContainerPinState state)
    {
        return state != ContainerPinState.None
               && state != ContainerPinState.OtherRepository;
    }

    /// <summary>
    /// Derive the state of a pin
    /// </summary>
    /// <param name="pin">Pin of the container, null without a pin</param>
    /// <param name="snapshot">Latest snapshot of the container</param>
    /// <returns>State of the pin</returns>
    public static ContainerPinState GetState(RuntimeContainerTagSelection? pin, ContainerSnapshot snapshot)
    {
        if (pin is null)
        {
            return ContainerPinState.None;
        }

        if (pin.RegistryRepositoryId != snapshot.ImageVersion.RegistryRepositoryId)
        {
            return ContainerPinState.OtherRepository;
        }

        if (snapshot.ScanRun is null
            || pin.SelectedAtUtc > snapshot.ScanRun.StartedAtUtc
            || IsEvaluatedWithPin(snapshot) == false)
        {
            return ContainerPinState.NotChecked;
        }

        if (snapshot.UpdateAssessmentStatus != UpdateAssessmentStatus.ManualReviewRequired)
        {
            return ContainerPinState.Applies;
        }

        return snapshot.AvailableUpdateVersionTag is null
                   ? ContainerPinState.TagMissing
                   : ContainerPinState.TagMoved;
    }

    #endregion // Static methods
}