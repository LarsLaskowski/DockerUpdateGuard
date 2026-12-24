namespace DockerUpdateGuard.Images.Enums;

/// <summary>
/// State of the pinned tag of a runtime container
/// </summary>
public enum ContainerPinState
{
    /// <summary>
    /// The container has no pin
    /// </summary>
    None = 0,

    /// <summary>
    /// The latest scan did not evaluate the container with this pin
    /// </summary>
    NotChecked,

    /// <summary>
    /// The latest scan confirmed the pinned tag as target
    /// </summary>
    Applies,

    /// <summary>
    /// The pinned tag points to a different digest
    /// </summary>
    TagMoved,

    /// <summary>
    /// The pinned tag is no longer available in the registry
    /// </summary>
    TagMissing,

    /// <summary>
    /// The pin was made for another repository than the one of the current image
    /// </summary>
    OtherRepository
}