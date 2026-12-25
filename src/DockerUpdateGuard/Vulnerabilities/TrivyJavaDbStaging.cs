namespace DockerUpdateGuard.Vulnerabilities;

/// <summary>
/// Staging directory of a Java DB download inside Trivy's cache directory, removed with everything in it when disposed
/// </summary>
internal sealed class TrivyJavaDbStaging : IDisposable
{
    #region Constants

    /// <summary>
    /// Name of the staging directory inside the cache directory
    /// </summary>
    private const string DirectoryName = "dockerupdateguard-java-db";

    /// <summary>
    /// Name of the directory Trivy keeps its Java DB in, inside a cache directory
    /// </summary>
    private const string JavaDbDirectoryName = "java-db";

    /// <summary>
    /// File name of the Java DB
    /// </summary>
    private const string DatabaseFileName = "trivy-java.db";

    /// <summary>
    /// File name of the Java DB metadata
    /// </summary>
    private const string MetadataFileName = "metadata.json";

    /// <summary>
    /// Name of the directory for Trivy's temporary files inside the staging directory
    /// </summary>
    private const string TemporaryDirectoryName = "tmp";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Trivy cache directory
    /// </summary>
    private readonly string _cacheDirectory;

    /// <summary>
    /// Logger
    /// </summary>
    private readonly ILogger _logger;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="cacheDirectory">Trivy cache directory</param>
    /// <param name="logger">Logger</param>
    private TrivyJavaDbStaging(string cacheDirectory, ILogger logger)
    {
        _cacheDirectory = cacheDirectory;
        _logger = logger;
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Full path of the staging directory
    /// </summary>
    public string FullPath => GetFullPath(_cacheDirectory);

    /// <summary>
    /// Directory for Trivy's temporary files inside the staging directory
    /// </summary>
    public string TemporaryDirectory => Path.Combine(FullPath, TemporaryDirectoryName);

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
        var staging = new TrivyJavaDbStaging(cacheDirectory, logger);

        // A leftover that cannot be removed stops the download: a partial database in it could otherwise be installed
        Delete(staging.FullPath);

        var isPrepared = false;

        try
        {
            Directory.CreateDirectory(staging.TemporaryDirectory);
            staging.CopyCurrentMetadata();

            isPrepared = true;

            return staging;
        }
        finally
        {
            if (isPrepared == false)
            {
                staging.Dispose();
            }
        }
    }

    /// <summary>
    /// Remove a staging directory left behind by an earlier run, logging a failure instead of throwing
    /// </summary>
    /// <param name="cacheDirectory">Trivy cache directory</param>
    /// <param name="logger">Logger</param>
    public static void RemoveLeftover(string cacheDirectory, ILogger logger)
    {
        var fullPath = GetFullPath(cacheDirectory);

        try
        {
            Delete(fullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.JavaDbStagingNotRemoved(fullPath, ex);
        }
    }

    /// <summary>
    /// Get the full path of the staging directory
    /// </summary>
    /// <param name="cacheDirectory">Trivy cache directory</param>
    /// <returns>Full path</returns>
    private static string GetFullPath(string cacheDirectory)
    {
        return Path.Combine(cacheDirectory, DirectoryName);
    }

    /// <summary>
    /// Delete a directory with everything in it, when it exists
    /// </summary>
    /// <param name="directory">Directory</param>
    private static void Delete(string directory)
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, true);
        }
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Move a downloaded Java DB into the cache directory
    /// </summary>
    /// <returns>True when a new Java DB was installed, false when the download produced none</returns>
    public bool TryInstall()
    {
        var sourceDirectory = Path.Combine(FullPath, JavaDbDirectoryName);
        var database = Path.Combine(sourceDirectory, DatabaseFileName);

        if (File.Exists(database) == false)
        {
            return false;
        }

        var targetDirectory = Path.Combine(_cacheDirectory, JavaDbDirectoryName);

        Directory.CreateDirectory(targetDirectory);

        // The metadata goes last: an interruption between the two moves only leads to another download
        File.Move(database, Path.Combine(targetDirectory, DatabaseFileName), true);
        File.Move(Path.Combine(sourceDirectory, MetadataFileName), Path.Combine(targetDirectory, MetadataFileName), true);

        return true;
    }

    /// <summary>
    /// Copy the metadata of a complete Java DB into the staging directory, so Trivy decides whether a download is due
    /// </summary>
    private void CopyCurrentMetadata()
    {
        var currentDirectory = Path.Combine(_cacheDirectory, JavaDbDirectoryName);
        var metadata = Path.Combine(currentDirectory, MetadataFileName);

        if (File.Exists(metadata) == false || File.Exists(Path.Combine(currentDirectory, DatabaseFileName)) == false)
        {
            return;
        }

        var stagedDirectory = Path.Combine(FullPath, JavaDbDirectoryName);

        Directory.CreateDirectory(stagedDirectory);
        File.Copy(metadata, Path.Combine(stagedDirectory, MetadataFileName));
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        RemoveLeftover(_cacheDirectory, _logger);
    }

    #endregion // IDisposable
}