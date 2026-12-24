using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images;

namespace DockerUpdateGuard.UI;

/// <summary>
/// Pin-related view data of runtime containers
/// </summary>
internal static class PinViewHelper
{
    #region Static methods

    /// <summary>
    /// Create the tag candidates that are available for the runtime image of a container snapshot
    /// </summary>
    /// <param name="mappedUpdateFindings">Mapped update findings of the container snapshot</param>
    /// <param name="latestSnapshot">Latest container snapshot</param>
    /// <param name="currentPin">Pin of the current repository, if any</param>
    /// <returns>Available tag candidates</returns>
    public static List<TagCandidateViewData> CreateAvailableTagCandidates(List<UpdateFindingViewData> mappedUpdateFindings,
                                                                          ContainerSnapshot latestSnapshot,
                                                                          RuntimeContainerTagSelection? currentPin)
    {
        var visibleCandidates = TagCandidateViewHelper.FilterVisibleTagCandidates(mappedUpdateFindings.SelectMany(entity => entity.TagCandidates)
                                                                                                      .OrderByDescending(entity => entity.IsRecommended)
                                                                                                      .ThenBy(entity => entity.Tag, StringComparer.OrdinalIgnoreCase));
        var currentCandidates = TagCandidateViewHelper.FilterRuntimeAvailableTagCandidates(visibleCandidates,
                                                                                           latestSnapshot.ImageVersion.Tag,
                                                                                           latestSnapshot.ResolvedVersionTag,
                                                                                           latestSnapshot.ImageVersion.PublishedAtUtc)
                                                      .ToHashSet();
        var isEvaluatedWithPin = ContainerPinAssessment.IsEvaluatedWithPin(latestSnapshot);

        return [
                   .. visibleCandidates.Where(entity => currentCandidates.Contains(entity)
                                                        || (entity.IsRecommended
                                                            && (isEvaluatedWithPin
                                                                || string.Equals(entity.Tag, currentPin?.Tag, StringComparison.OrdinalIgnoreCase))))
               ];
    }

    /// <summary>
    /// Select the pin when it belongs to the repository of the current image
    /// </summary>
    /// <param name="pin">Pin of the container, if any</param>
    /// <param name="snapshot">Latest snapshot of the container</param>
    /// <returns>Pin of the current repository, or null</returns>
    public static RuntimeContainerTagSelection? SelectCurrentPin(RuntimeContainerTagSelection? pin, ContainerSnapshot snapshot)
    {
        return ContainerPinAssessment.IsForCurrentImage(ContainerPinAssessment.GetState(pin, snapshot)) ? pin : null;
    }

    /// <summary>
    /// Is the candidate the pinned one: same tag, and same digest when the pin holds one
    /// </summary>
    /// <param name="candidate">Candidate</param>
    /// <param name="pin">Pin of the current repository, if any</param>
    /// <returns>True when the candidate is the pinned one</returns>
    public static bool IsPinnedCandidate(TagCandidate candidate, RuntimeContainerTagSelection? pin)
    {
        return pin is not null
               && string.Equals(candidate.Tag, pin.Tag, StringComparison.OrdinalIgnoreCase)
               && (pin.Digest is null || string.Equals(candidate.Digest, pin.Digest, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Can the running tag be pinned: the running digest is known and exactly this tag and digest are not pinned
    /// </summary>
    /// <param name="imageVersion">Running image version</param>
    /// <param name="currentPin">Pin of the current repository, if any</param>
    /// <returns>True when the running tag can be pinned</returns>
    public static bool CanPinCurrentTag(ImageVersion imageVersion, RuntimeContainerTagSelection? currentPin)
    {
        if (string.IsNullOrWhiteSpace(imageVersion.Digest))
        {
            return false;
        }

        return currentPin is null
               || string.Equals(currentPin.Tag, imageVersion.Tag, StringComparison.Ordinal) == false
               || string.Equals(currentPin.Digest, imageVersion.Digest, StringComparison.OrdinalIgnoreCase) == false;
    }

    #endregion // Static methods
}