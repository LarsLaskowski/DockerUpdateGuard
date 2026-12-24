using DockerUpdateGuard.DockerHub;
using DockerUpdateGuard.Infrastructure;

namespace DockerUpdateGuard.Images.Data;

/// <summary>
/// Registry data and pin of a runtime container
/// </summary>
internal sealed class RuntimeContainerTagData
{
    #region Properties

    /// <summary>
    /// Result of the lookup of the running tag
    /// </summary>
    public ExternalOperationResult<DockerHubTagData> CurrentTagResult { get; init; } = null!;

    /// <summary>
    /// Result of the repository tag listing
    /// </summary>
    public ExternalOperationResult<IReadOnlyList<DockerHubTagData>> TagsResult { get; init; } = null!;

    /// <summary>
    /// Tag metadata of the running image, null when its lookup did not succeed
    /// </summary>
    public DockerHubTagData? CurrentTagData => CurrentTagResult.Status == ExternalOperationStatus.Succeeded
                                                   ? CurrentTagResult.Data
                                                   : null;

    /// <summary>
    /// Pin that applies to the container, or null
    /// </summary>
    public UpdatePinData? Pin { get; set; }

    #endregion // Properties
}