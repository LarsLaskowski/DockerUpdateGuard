namespace DockerUpdateGuard.Vulnerabilities;

/// <summary>
/// Source-generated logging contracts for <see cref="TrivyScanDirectoryCleanup"/>
/// </summary>
internal static partial class TrivyScanDirectoryCleanupLogging
{
    #region Methods

    /// <summary>
    /// Log how many leftover scan directories were removed
    /// </summary>
    /// <param name="logger">Logger</param>
    /// <param name="count">Number of removed directories</param>
    [LoggerMessage(EventId = 3429,
                   Level = LogLevel.Information,
                   Message = "Removed {Count} leftover temporary directories of Trivy scans")]
    public static partial void LeftoverScanDirectoriesRemoved(this ILogger logger, int count);

    /// <summary>
    /// Log that a scan directory is kept because its scan is still running
    /// </summary>
    /// <param name="logger">Logger</param>
    /// <param name="directory">Directory that is kept</param>
    [LoggerMessage(EventId = 3438,
                   Level = LogLevel.Information,
                   Message = "The temporary directory {Directory} of a Trivy scan is kept because the scan is still running")]
    public static partial void ScanDirectoryInUse(this ILogger logger, string directory);

    /// <summary>
    /// Log that the leftover scan directories could not be searched
    /// </summary>
    /// <param name="logger">Logger</param>
    /// <param name="directory">Temporary directory that was to be searched</param>
    /// <param name="exception">Exception that was thrown</param>
    [LoggerMessage(EventId = 3439,
                   Level = LogLevel.Warning,
                   Message = "Leftover temporary directories of Trivy scans in {Directory} could not be searched")]
    public static partial void LeftoverScanDirectoriesNotSearched(this ILogger logger, string directory, Exception exception);

    #endregion // Methods
}