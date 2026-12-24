using DockerUpdateGuard.DockerHub;

namespace DockerUpdateGuard.Images.Data;

/// <summary>
/// Pinned tag of a runtime container as input of an evaluation
/// </summary>
public class UpdatePinData
{
    #region Properties

    /// <summary>
    /// Pinned tag
    /// </summary>
    public string Tag { get; set; } = string.Empty;

    /// <summary>
    /// Optional digest stored with the pin
    /// </summary>
    public string? Digest { get; set; }

    /// <summary>
    /// Time at which the tag was pinned
    /// </summary>
    public DateTimeOffset PinnedAtUtc { get; set; }

    /// <summary>
    /// Registry data of the pinned tag, null when the registry does not find it
    /// </summary>
    public DockerHubTagData? RegistryTag { get; set; }

    #endregion // Properties
}