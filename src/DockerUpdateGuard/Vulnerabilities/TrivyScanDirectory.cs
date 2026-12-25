namespace DockerUpdateGuard.Vulnerabilities;

/// <summary>
/// Temporary directory of a single Trivy scan, removed with everything in it when disposed
/// </summary>
internal sealed class TrivyScanDirectory : IDisposable
{
    #region Properties

    /// <summary>
    /// Full path of the directory
    /// </summary>
#pragma warning disable CA1822, S2325 // Skeleton: removed with the implementation
    public string FullPath => throw new InvalidOperationException("Skeleton: not implemented");
#pragma warning restore CA1822, S2325

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Create a new temporary directory for one scan
    /// </summary>
    /// <param name="logger">Logger</param>
    /// <returns>Scan directory</returns>
    public static TrivyScanDirectory Create(ILogger logger)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Determine whether the directory holds the archive of an unfinished Java DB download
    /// </summary>
    /// <returns>True when the Java DB archive is present</returns>
#pragma warning disable CA1822, S2325 // Skeleton: removed with the implementation
    public bool ContainsJavaDbDownload()
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }
#pragma warning restore CA1822, S2325

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        // Skeleton: removed with the implementation
    }

    #endregion // IDisposable
}