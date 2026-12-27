using System.Text;
using System.Text.Json.Nodes;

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
    internal const string DirectoryPrefix = "dockerupdateguard-trivy-";

    /// <summary>
    /// Name of the file a running scan holds open in its directory
    /// </summary>
    internal const string LockFileName = "in-use.lock";

    /// <summary>
    /// Failure reason reported when the directory cannot be created
    /// </summary>
    private const string NotCreatedReason = "the temporary directory of the scan could not be created";

    /// <summary>
    /// Failure reason reported when the Docker configuration with the registry credentials cannot be written
    /// </summary>
    private const string CredentialsNotWrittenReason = "the registry credentials of the scan could not be written";

    /// <summary>
    /// Name of the subdirectory that holds the Docker configuration
    /// </summary>
    private const string DockerConfigurationDirectoryName = "docker";

    /// <summary>
    /// Name of the Docker configuration file
    /// </summary>
    private const string DockerConfigurationFileName = "config.json";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Lock file held open while the scan runs, so a starting instance keeps the directory
    /// </summary>
    private readonly FileStream _lockFile;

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
    /// <param name="lockFile">Open lock file of the directory</param>
    /// <param name="logger">Logger</param>
    private TrivyScanDirectory(string fullPath, FileStream lockFile, ILogger logger)
    {
        FullPath = fullPath;
        _lockFile = lockFile;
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
            var directory = Directory.CreateTempSubdirectory(DirectoryPrefix).FullName;

            return new TrivyScanDirectory(directory, Lock(directory), logger);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ReportableException(NotCreatedReason, ex);
        }
    }

    /// <summary>
    /// Create the lock file of a scan directory and hold it open exclusively
    /// </summary>
    /// <param name="directory">Full path of the scan directory</param>
    /// <returns>Open lock file, held until it is disposed</returns>
    internal static FileStream Lock(string directory)
    {
        var path = Path.Combine(directory, LockFileName);
        FileStream? lockFile = null;

        try
        {
            lockFile = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);

            // A starting instance can have removed the directory between creating and locking the file
            if (File.Exists(path) == false)
            {
                throw new IOException("The lock file of the scan directory was removed before it was locked");
            }

            return lockFile;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            lockFile?.Dispose();
            DeleteUnlockedDirectory(directory);

            throw;
        }
    }

    /// <summary>
    /// Remove a scan directory that could not be locked, as far as possible
    /// </summary>
    /// <param name="directory">Full path of the scan directory</param>
    private static void DeleteUnlockedDirectory(string directory)
    {
        try
        {
            Directory.Delete(directory, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The failure to lock is the one that is reported
        }
    }

    /// <summary>
    /// Encode user name and password as the auth value of a Docker configuration entry
    /// </summary>
    /// <param name="credential">Credentials of the registry</param>
    /// <returns>Base64 of user name, colon and password in UTF-8</returns>
    private static string EncodeAuth(TrivyRegistryCredentialOptions credential)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes($"{credential.Username}:{credential.Password}"));
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Write the Docker configuration with the credentials of one registry into the scan's directory
    /// </summary>
    /// <param name="registry">Registry as it stands in the scan target</param>
    /// <param name="credential">Credentials of the registry</param>
    /// <returns>Full path of the directory that holds the Docker configuration</returns>
    public string WriteDockerConfiguration(string registry, TrivyRegistryCredentialOptions credential)
    {
        var configuration = new JsonObject
                            {
                                ["auths"] = new JsonObject
                                            {
                                                [registry] = new JsonObject
                                                             {
                                                                 ["auth"] = EncodeAuth(credential),
                                                             },
                                            },
                            };

        try
        {
            var directory = Directory.CreateDirectory(Path.Combine(FullPath, DockerConfigurationDirectoryName)).FullName;

            // Stored unprotected on purpose (record 0118): Trivy has to read it, and the scan directory is removed with the scan
            File.WriteAllText(Path.Combine(directory, DockerConfigurationFileName), configuration.ToJsonString());

            return directory;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ReportableException(CredentialsNotWrittenReason, ex);
        }
    }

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
        _lockFile.Dispose();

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