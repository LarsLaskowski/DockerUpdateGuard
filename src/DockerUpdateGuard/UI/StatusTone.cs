namespace DockerUpdateGuard.UI;

/// <summary>
/// Color tone of a status chip, status indicator or severity segment
/// </summary>
public enum StatusTone
{
    /// <summary>
    /// Neutral tone for unknown or informational-less values
    /// </summary>
    Neutral = 0,

    /// <summary>
    /// Informational tone
    /// </summary>
    Info,

    /// <summary>
    /// Success tone
    /// </summary>
    Success,

    /// <summary>
    /// Warning tone
    /// </summary>
    Warning,

    /// <summary>
    /// Danger tone for failures
    /// </summary>
    Danger,

    /// <summary>
    /// Critical vulnerability severity tone
    /// </summary>
    Critical,

    /// <summary>
    /// High vulnerability severity tone
    /// </summary>
    High,

    /// <summary>
    /// Medium vulnerability severity tone
    /// </summary>
    Medium,

    /// <summary>
    /// Low vulnerability severity tone
    /// </summary>
    Low
}