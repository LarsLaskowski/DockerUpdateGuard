using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.Vulnerabilities;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="TrivyScanDirectory"/>
/// </summary>
[TestClass]
public class TrivyScanDirectoryTests
{
    #region Constants

    /// <summary>
    /// Name of the lock file of a scan
    /// </summary>
    private const string LockFileName = "in-use.lock";

    #endregion // Constants

    #region Static methods

    /// <summary>
    /// Open the lock file of a scan directory exclusively, as another instance does, and close it again
    /// </summary>
    /// <param name="directory">Scan directory</param>
    private static void OpenLockFile(string directory)
    {
        using (new FileStream(Path.Combine(directory, LockFileName),
                              FileMode.Open,
                              FileAccess.ReadWrite,
                              FileShare.None))
        {
            // Opening the file is all that is checked
        }
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify a Docker configuration that cannot be written is reported with a fixed reason
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void TrivyScanDirectoryWriteDockerConfigurationWhenDirectoryIsBlockedThrowsReportableException()
    {
        var credential = new TrivyRegistryCredentialOptions
                         {
                             Registry = "registry.example.com",
                             Username = "svc-scan",
                             Password = "pull-only-token",
                         };

        using var scanDirectory = TrivyScanDirectory.Create(new TestLogger<TrivyVulnerabilityProvider>());

        // A file of this name keeps the directory of the Docker configuration from being created
        File.WriteAllText(Path.Combine(scanDirectory.FullPath, "docker"), string.Empty);

        var exception = Assert.ThrowsExactly<ReportableException>(() => scanDirectory.WriteDockerConfiguration("registry.example.com", credential),
                                                                  "A configuration that cannot be written must be reported");

        Assert.AreEqual("the registry credentials of the scan could not be written",
                        exception.Message,
                        "The reason must be the fixed text without path or credentials");
    }

    /// <summary>
    /// Verify a scan directory holds its lock file open exclusively until it is disposed and is then gone
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    [OSCondition(OperatingSystems.Linux)]
    public void TrivyScanDirectoryCreateHoldsLockUntilDisposed()
    {
        using (new TemporaryDirectoryScope())
        {
            string directory;

            using (var scanDirectory = TrivyScanDirectory.Create(new TestLogger<TrivyVulnerabilityProvider>()))
            {
                directory = scanDirectory.FullPath;

                // The exact type tells a held lock from a missing file, whose exception is derived from it
                Assert.ThrowsExactly<IOException>(() => OpenLockFile(directory), "The lock file must exist and be held while the scan directory lives");
            }

            Assert.IsFalse(Directory.Exists(directory), "The scan directory must be gone with its lock file after the scan");
        }
    }

    /// <summary>
    /// Verify a lock file that cannot be created removes the scan directory and raises the exception
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    [OSCondition(OperatingSystems.Linux)]
    public void TrivyScanDirectoryLockWhenLockFileExistsRemovesDirectoryAndThrows()
    {
        using (var scope = new TemporaryDirectoryScope())
        {
            var directory = scope.CreateDirectory("dockerupdateguard-trivy-abc123");

            File.WriteAllText(Path.Combine(directory, LockFileName), string.Empty);

            Assert.ThrowsExactly<IOException>(() => TrivyScanDirectory.Lock(directory).Dispose(), "A lock file the scan did not create itself must be refused");
            Assert.IsFalse(Directory.Exists(directory), "A directory that could not be locked must not stay behind");
        }
    }

    #endregion // Methods
}