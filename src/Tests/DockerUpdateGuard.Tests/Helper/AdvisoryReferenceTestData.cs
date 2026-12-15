using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Data.Queries;
using DockerUpdateGuard.Data.Repositories;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.UI;

using Microsoft.EntityFrameworkCore;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Stored data and the real view service for the render tests of the advisory link
/// </summary>
internal static class AdvisoryReferenceTestData
{
    #region Constants

    /// <summary>
    /// Advisory id of the seeded finding
    /// </summary>
    internal const string AdvisoryId = "CVE-2026-2401";

    /// <summary>
    /// Reference URL the https tests store
    /// </summary>
    internal const string SafeReferenceUrl = "https://nvd.nist.gov/vuln/detail/CVE-2026-2401";

    #endregion // Constants

    #region Static methods

    /// <summary>
    /// Assert that a form written as "java", a tab and "script" still holds its tab, so a lost escape fails the test
    /// </summary>
    /// <param name="referenceUrl">Reference URL of the test row</param>
    internal static void AssertTabFormIntact(string referenceUrl)
    {
        var isTabForm = referenceUrl.StartsWith("java", StringComparison.Ordinal)
                        && referenceUrl.Contains("script", StringComparison.Ordinal)
                        && referenceUrl.Contains("javascript", StringComparison.OrdinalIgnoreCase) == false;

        if (isTabForm)
        {
            Assert.Contains("\t", referenceUrl, "The tab form must keep its tab character");
        }
    }

    /// <summary>
    /// Create an empty InMemory database context
    /// </summary>
    /// <returns>Database context</returns>
    internal static DockerUpdateGuardDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<DockerUpdateGuardDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString())
                                                                               .Options;

        return new DockerUpdateGuardDbContext(options);
    }

    /// <summary>
    /// Create the real application view service over a database context
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <returns>View service</returns>
    internal static ApplicationViewService CreateService(DockerUpdateGuardDbContext dbContext)
    {
        return new ApplicationViewService(dbContext,
                                          new ImageReferenceParser(),
                                          new TestOptionsMonitor<DockerUpdateGuardOptions>(new DockerUpdateGuardOptions()),
                                          new SharedBaseImageQueryService(dbContext));
    }

    /// <summary>
    /// Store one image version, an observed image on it and one active finding with the given reference URL
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="referenceUrl">Reference URL stored on the finding</param>
    /// <returns>Id of the observed image</returns>
    internal static async Task<Guid> SeedAsync(DockerUpdateGuardDbContext dbContext, string referenceUrl)
    {
        var imageCatalogRepository = new ImageCatalogRepository(dbContext);
        var imageVersion = await imageCatalogRepository.GetOrCreateImageVersionAsync("docker.io",
                                                                                     "company/api",
                                                                                     "1.0.0",
                                                                                     "sha256:api",
                                                                                     cancellationToken: CancellationToken.None)
                                                       .ConfigureAwait(false);
        var observedImage = new ObservedImage
                            {
                                Name = "Company API",
                                CurrentImageVersionId = imageVersion.Id,
                            };

        dbContext.ObservedImages.Add(observedImage);
        dbContext.VulnerabilityFindings.Add(new VulnerabilityFinding
                                            {
                                                ImageVersionId = imageVersion.Id,
                                                AdvisoryId = AdvisoryId,
                                                Title = "Advisory with a stored reference",
                                                Severity = VulnerabilitySeverity.High,
                                                Source = VulnerabilitySource.Trivy,
                                                ReferenceUrl = referenceUrl,
                                                IsActive = true,
                                            });

        await dbContext.SaveChangesAsync(CancellationToken.None)
                       .ConfigureAwait(false);

        return observedImage.Id;
    }

    #endregion // Static methods
}