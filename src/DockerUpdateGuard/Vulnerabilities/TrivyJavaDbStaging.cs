namespace DockerUpdateGuard.Vulnerabilities;

/// <summary>
/// Staging directory of a Java DB download inside Trivy's cache directory, removed with everything in it when disposed
/// </summary>
internal sealed class TrivyJavaDbStaging : IDisposable
{
    #region Constants

    // Skeleton: removed with the implementation
    /// <summary>
    /// Message of the exception a skeleton body throws
    /// </summary>
    private const string SkeletonMessage = "Skeleton: not implemented";

    #endregion // Constants

    #region Properties

    // Skeleton: removed with the implementation
#pragma warning disable CA1822, S2325

    /// <summary>
    /// Full path of the staging directory
    /// </summary>
    public string FullPath => throw new InvalidOperationException(SkeletonMessage);

    /// <summary>
    /// Directory for Trivy's temporary files inside the staging directory
    /// </summary>
    public string TemporaryDirectory => throw new InvalidOperationException(SkeletonMessage);
#pragma warning restore CA1822, S2325

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Create an empty staging directory, holding a copy of the current Java DB metadata when the Java DB is complete
    /// </summary>
    /// <param name="cacheDirectory">Trivy cache directory</param>
    /// <param name="logger">Logger</param>
    /// <returns>Staging directory</returns>
    public static TrivyJavaDbStaging Create(string cacheDirectory, ILogger logger)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <summary>
    /// Remove a staging directory left behind by an earlier run, logging a failure instead of throwing
    /// </summary>
    /// <param name="cacheDirectory">Trivy cache directory</param>
    /// <param name="logger">Logger</param>
    public static void RemoveLeftover(string cacheDirectory, ILogger logger)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    #endregion // Static methods

    #region Methods

    // Skeleton: removed with the implementation
#pragma warning disable CA1822, S2325
    /// <summary>
    /// Move a downloaded Java DB into the cache directory
    /// </summary>
    /// <returns>True when a new Java DB was installed, false when the download produced none</returns>
    public bool TryInstall()
    {
        throw new InvalidOperationException(SkeletonMessage);
    }
#pragma warning restore CA1822, S2325

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
    }

    #endregion // IDisposable
}