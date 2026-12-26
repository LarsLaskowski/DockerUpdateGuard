using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Vulnerabilities;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="TrivyScanDirectory"/>
/// </summary>
[TestClass]
public class TrivyScanDirectoryTests
{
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

    #endregion // Methods
}