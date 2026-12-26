namespace DockerUpdateGuard.Configuration;

/// <summary>
/// Maps the forwarded headers settings to the options of the platform
/// </summary>
public static class ForwardedHeadersConfiguration
{
    #region Methods

    /// <summary>
    /// Create the platform options for the configured trust
    /// </summary>
    /// <param name="trust">Forwarded headers settings</param>
    /// <returns>Options of the forwarded headers middleware</returns>
    public static ForwardedHeadersOptions CreateOptions(ForwardedHeaderTrustOptions trust)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Methods
}