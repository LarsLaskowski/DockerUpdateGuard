using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Infrastructure;

namespace DockerUpdateGuard.Vulnerabilities;

/// <summary>
/// Temporary directory of a single Trivy scan, removed with everything in it when disposed
/// </summary>
internal sealed class TrivyScanDirectory : IDisposable
{
    #region Constants

    /// <summary>
    /// Start of the name of every scan directory
    /// </summary>
    private const string DirectoryPrefix = "dockerupdateguard-trivy-";

    /// <summary>
    /// Failure reason reported when the directory cannot be created
    /// </summary>
    private const string NotCreatedReason = "the temporary directory of the scan could not be created";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Logger
    /// </summary>
    private readonly ILogger _logger;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="fullPath">Full path of the created directory</param>
    /// <param name="logger">Logger</param>
    private TrivyScanDirectory(string fullPath, ILogger logger)
    {
        FullPath = fullPath;
        _logger = logger;
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Full path of the directory
    /// </summary>
    public string FullPath { get; }

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Create a new temporary directory for one scan
    /// </summary>
    /// <param name="logger">Logger</param>
    /// <returns>Scan directory</returns>
    public static TrivyScanDirectory Create(ILogger logger)
    {
        try
        {
            return new TrivyScanDirectory(Directory.CreateTempSubdirectory(DirectoryPrefix).FullName, logger);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ReportableException(NotCreatedReason, ex);
        }
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Write the Docker configuration with the credentials of one registry into the scan's directory
    /// </summary>
    /// <param name="registry">Registry as it stands in the scan target</param>
    /// <param name="credential">Credentials of the registry</param>
    /// <returns>Full path of the directory that holds the Docker configuration</returns>
#pragma warning disable CA1822, S2325 // Skeleton: removed with the implementation
    public string WriteDockerConfiguration(string registry, TrivyRegistryCredentialOptions credential)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }
#pragma warning restore CA1822, S2325 // Skeleton: removed with the implementation

    /// <summary>
    /// Determine whether the directory holds the archive of an unfinished Java DB download
    /// </summary>
    /// <returns>True when the Java DB archive is present, false when it is not or the directory cannot be read</returns>
    public bool ContainsJavaDbDownload()
    {
        try
        {
            // Only Trivy's own download location counts, not files it extracts from the scanned image
            return Directory.EnumerateDirectories(FullPath, "trivy-*")
                            .SelectMany(trivyDirectory => Directory.EnumerateDirectories(trivyDirectory, "oci-download-*"))
                            .Any(downloadDirectory => File.Exists(Path.Combine(downloadDirectory, "javadb.tar.gz")));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        try
        {
            Directory.Delete(FullPath, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.TrivyScanDirectoryNotRemoved(FullPath, ex);
        }
    }

    #endregion // IDisposable
}