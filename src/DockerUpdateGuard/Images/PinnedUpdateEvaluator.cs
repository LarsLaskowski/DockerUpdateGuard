using DockerUpdateGuard.DockerHub;
using DockerUpdateGuard.Images.Data;

namespace DockerUpdateGuard.Images;

/// <summary>
/// Evaluation of a runtime container with a pinned tag
/// </summary>
internal static class PinnedUpdateEvaluator
{
    #region Static methods

    /// <summary>
    /// Evaluate the update state of an image against its pinned tag
    /// </summary>
    /// <param name="currentImage">Current image reference</param>
    /// <param name="availableTags">Available tags</param>
    /// <param name="pin">Pinned tag</param>
    /// <param name="unpinnedResult">Result of the evaluation without the pin</param>
    /// <param name="maximumCandidateCount">Maximum number of tag candidates</param>
    /// <returns>Evaluation result</returns>
    public static UpdateEvaluationResult Evaluate(ImageReference currentImage,
                                                  IReadOnlyList<DockerHubTagData> availableTags,
                                                  UpdatePinData pin,
                                                  UpdateEvaluationResult unpinnedResult,
                                                  int maximumCandidateCount)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Static methods
}