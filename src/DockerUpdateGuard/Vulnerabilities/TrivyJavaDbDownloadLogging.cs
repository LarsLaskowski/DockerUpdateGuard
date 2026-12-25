namespace DockerUpdateGuard.Vulnerabilities;

/// <summary>
/// Source-generated logging contracts for the background download of Trivy's Java DB
/// </summary>
internal static partial class TrivyJavaDbDownloadLogging
{
    #region Methods

    /// <summary>
    /// Log that the download of the Java DB started
    /// </summary>
    /// <param name="logger">Logger</param>
    [LoggerMessage(EventId = 3430,
                   Level = LogLevel.Information,
                   Message = "The background download of the Java DB started")]
    public static partial void JavaDbDownloadStarted(this ILogger logger);

    /// <summary>
    /// Log that a downloaded Java DB was installed
    /// </summary>
    /// <param name="logger">Logger</param>
    [LoggerMessage(EventId = 3431,
                   Level = LogLevel.Information,
                   Message = "The background download installed a new Java DB")]
    public static partial void JavaDbDownloadCompleted(this ILogger logger);

    /// <summary>
    /// Log that the Java DB needs no download
    /// </summary>
    /// <param name="logger">Logger</param>
    [LoggerMessage(EventId = 3432,
                   Level = LogLevel.Information,
                   Message = "The Java DB is up to date, nothing was downloaded")]
    public static partial void JavaDbUpToDate(this ILogger logger);

    /// <summary>
    /// Log that the download ran into its time limit
    /// </summary>
    /// <param name="logger">Logger</param>
    /// <param name="timeLimit">Time limit of the download</param>
    [LoggerMessage(EventId = 3433,
                   Level = LogLevel.Warning,
                   Message = "The background download of the Java DB timed out after {TimeLimit}")]
    public static partial void JavaDbDownloadTimedOut(this ILogger logger, TimeSpan timeLimit);

    /// <summary>
    /// Log that the download ended with a non-zero exit code
    /// </summary>
    /// <param name="logger">Logger</param>
    /// <param name="exitCode">Process exit code</param>
    /// <param name="error">Error excerpt from the Trivy output</param>
    [LoggerMessage(EventId = 3434,
                   Level = LogLevel.Warning,
                   Message = "The background download of the Java DB failed with exit code {ExitCode}: {Error}")]
    public static partial void JavaDbDownloadFailed(this ILogger logger,
                                                    int exitCode,
                                                    string error);

    /// <summary>
    /// Log that the download threw an exception
    /// </summary>
    /// <param name="logger">Logger</param>
    /// <param name="exception">Exception that was thrown</param>
    [LoggerMessage(EventId = 3435,
                   Level = LogLevel.Warning,
                   Message = "The background download of the Java DB failed")]
    public static partial void JavaDbDownloadError(this ILogger logger, Exception exception);

    /// <summary>
    /// Log that the staging directory could not be removed
    /// </summary>
    /// <param name="logger">Logger</param>
    /// <param name="directory">Directory that could not be removed</param>
    /// <param name="exception">Exception that was thrown</param>
    [LoggerMessage(EventId = 3436,
                   Level = LogLevel.Warning,
                   Message = "The staging directory {Directory} of the Java DB download could not be removed")]
    public static partial void JavaDbStagingNotRemoved(this ILogger logger,
                                                       string directory,
                                                       Exception exception);

    /// <summary>
    /// Log that no download is possible without a cache directory
    /// </summary>
    /// <param name="logger">Logger</param>
    /// <param name="variable">Name of the environment variable</param>
    [LoggerMessage(EventId = 3437,
                   Level = LogLevel.Warning,
                   Message = "The Java DB cannot be downloaded in the background: set {Variable} to the Trivy cache directory")]
    public static partial void JavaDbCacheDirectoryNotSet(this ILogger logger, string variable);

    #endregion // Methods
}