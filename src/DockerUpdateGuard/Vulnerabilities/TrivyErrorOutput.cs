using DockerUpdateGuard.Infrastructure;

namespace DockerUpdateGuard.Vulnerabilities;

/// <summary>
/// Handling of the error output of a Trivy process
/// </summary>
internal static class TrivyErrorOutput
{
    #region Constants

    /// <summary>
    /// Error text that replaces Trivy's error output when the configured base URL may carry credentials
    /// </summary>
    private const string WithheldErrorOutput = "error output withheld because TrivyBaseUrl may carry credentials";

    /// <summary>
    /// Error text that replaces Trivy's error output when the process got registry credentials
    /// </summary>
    private const string WithheldRegistryErrorOutput = "error output withheld because it may carry the registry credentials";

    #endregion // Constants

    #region Static methods

    /// <summary>
    /// Extract a compact error excerpt from the standard error output
    /// </summary>
    /// <param name="standardError">Captured standard error output</param>
    /// <param name="trivyBaseUrl">Configured Trivy server base URL</param>
    /// <param name="hasRegistryCredentials">Whether the process got registry credentials</param>
    /// <returns>Error excerpt, withheld when the base URL contains an @ because Trivy may repeat its user info, or when the process got registry credentials because the registry chooses text that Trivy repeats</returns>
    public static string GetExcerpt(string standardError, string trivyBaseUrl, bool hasRegistryCredentials)
    {
        var lastLine = standardError.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                                    .LastOrDefault();

        if (string.IsNullOrWhiteSpace(lastLine))
        {
            return "no error output";
        }

        if (trivyBaseUrl.Contains('@'))
        {
            return WithheldErrorOutput;
        }

        return hasRegistryCredentials ? WithheldRegistryErrorOutput : ResponseBodyExcerpt.Truncate(lastLine, ResponseBodyExcerpt.MaxBodyLength);
    }

    #endregion // Static methods
}