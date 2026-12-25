namespace DockerUpdateGuard.Vulnerabilities.Interfaces;

/// <summary>
/// Background download of Trivy's Java DB
/// </summary>
public interface ITrivyJavaDbDownload
{
    #region Properties

    /// <summary>
    /// Is a download requested or running?
    /// </summary>
    bool IsRunning { get; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Request a background download of the Java DB; ignored while one is running
    /// </summary>
    void Request();

    #endregion // Methods
}