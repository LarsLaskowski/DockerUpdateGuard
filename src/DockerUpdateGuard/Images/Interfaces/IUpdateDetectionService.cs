using DockerUpdateGuard.DockerHub;
using DockerUpdateGuard.Images.Data;

namespace DockerUpdateGuard.Images.Interfaces;

/// <summary>
/// Update detection contract
/// </summary>
public interface IUpdateDetectionService
{
    #region Methods

    /// <summary>
    /// Evaluate update state for a concrete image reference
    /// </summary>
    /// <param name="currentImage">Current image reference</param>
    /// <param name="availableTags">Available tags</param>
    /// <returns>Evaluation result</returns>
    UpdateEvaluationResult Evaluate(ImageReference currentImage, IReadOnlyList<DockerHubTagData> availableTags);

    /// <summary>
    /// Evaluate update state for a concrete image reference with an optional pinned tag
    /// </summary>
    /// <param name="currentImage">Current image reference</param>
    /// <param name="availableTags">Available tags</param>
    /// <param name="pin">Pinned tag, null without a pin</param>
    /// <returns>Evaluation result</returns>
    UpdateEvaluationResult Evaluate(ImageReference currentImage, IReadOnlyList<DockerHubTagData> availableTags, UpdatePinData? pin);

    #endregion // Methods
}