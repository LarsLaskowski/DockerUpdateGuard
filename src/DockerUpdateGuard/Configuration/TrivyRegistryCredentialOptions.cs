namespace DockerUpdateGuard.Configuration;

/// <summary>
/// Credentials of a private registry whose images Trivy scans
/// </summary>
public class TrivyRegistryCredentialOptions
{
    #region Properties

    /// <summary>
    /// Registry host with an optional port, as written in the image reference
    /// </summary>
    public string Registry { get; set; } = string.Empty;

    /// <summary>
    /// User name of the registry account
    /// </summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>
    /// Password or access token of the registry account
    /// </summary>
    public string Password { get; set; } = string.Empty;

    #endregion // Properties
}