namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Temporary Trivy cache directory named by <c>TRIVY_CACHE_DIR</c> for the scope; the variable is restored and the directory removed on disposal
/// </summary>
internal sealed class TrivyCacheDirectoryScope : IDisposable
{
    #region Constants

    /// <summary>
    /// Name of the environment variable that names Trivy's cache directory
    /// </summary>
    public const string Variable = "TRIVY_CACHE_DIR";

    /// <summary>
    /// File name of the Java DB
    /// </summary>
    public const string DatabaseFile = "trivy-java.db";

    /// <summary>
    /// File name of the Java DB metadata
    /// </summary>
    public const string MetadataFile = "metadata.json";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Value of the variable before the scope
    /// </summary>
    private readonly string? _previousValue;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="setVariable">Should the variable name the directory, or be unset for the scope?</param>
    public TrivyCacheDirectoryScope(bool setVariable = true)
    {
        CacheDirectory = Directory.CreateTempSubdirectory("dug-test-cache-").FullName;
        _previousValue = Environment.GetEnvironmentVariable(Variable);

        Environment.SetEnvironmentVariable(Variable, setVariable ? CacheDirectory : null);
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Full path of the cache directory
    /// </summary>
    public string CacheDirectory { get; }

    /// <summary>
    /// Directory of the Java DB that scans read
    /// </summary>
    public string JavaDbDirectory => Path.Combine(CacheDirectory, "java-db");

    /// <summary>
    /// Staging directory of a download
    /// </summary>
    public string StagingDirectory => Path.Combine(CacheDirectory, "dockerupdateguard-java-db");

    /// <summary>
    /// Directory of the Java DB inside the staging directory
    /// </summary>
    public string StagedJavaDbDirectory => Path.Combine(StagingDirectory, "java-db");

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Write a file, creating its directory
    /// </summary>
    /// <param name="directory">Directory</param>
    /// <param name="fileName">File name</param>
    /// <param name="content">Content</param>
    public static void Write(string directory, string fileName, string content)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, fileName), content);
    }

    /// <summary>
    /// Read a file
    /// </summary>
    /// <param name="directory">Directory</param>
    /// <param name="fileName">File name</param>
    /// <returns>Content, or a marker when the file does not exist</returns>
    private static string Read(string directory, string fileName)
    {
        var path = Path.Combine(directory, fileName);

        return File.Exists(path) ? File.ReadAllText(path) : "<none>";
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Describe the Java DB that scans read
    /// </summary>
    /// <returns>Content of the database and of the metadata, separated by a bar</returns>
    public string DescribeJavaDb()
    {
        return $"{Read(JavaDbDirectory, DatabaseFile)}|{Read(JavaDbDirectory, MetadataFile)}";
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        Environment.SetEnvironmentVariable(Variable, _previousValue);

        if (Directory.Exists(CacheDirectory))
        {
            Directory.Delete(CacheDirectory, true);
        }
    }

    #endregion // IDisposable
}