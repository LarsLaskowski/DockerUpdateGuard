using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Data.Queries;
using DockerUpdateGuard.Data.Repositories;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.EntityFrameworkCore;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for how <see cref="ApplicationViewService"/> treats ignored images
/// </summary>
[TestClass]
public class ApplicationViewServiceIgnoredImageTests
{
    #region Static methods

    /// <summary>
    /// Create an empty in-memory database context
    /// </summary>
    /// <returns>Database context</returns>
    private static DockerUpdateGuardDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<DockerUpdateGuardDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString())
                                                                               .Options;

        return new DockerUpdateGuardDbContext(options);
    }

    /// <summary>
    /// Create the Docker instance the containers run on
    /// </summary>
    /// <returns>Docker instance</returns>
    private static DockerInstance CreateDockerInstance()
    {
        return new DockerInstance
               {
                   Name = "Production",
                   EndpointUri = "https://docker.example.test",
                   ConnectionKind = DockerConnectionKind.Https,
               };
    }

    /// <summary>
    /// Create the view service
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <returns>View service</returns>
    private static ApplicationViewService CreateService(DockerUpdateGuardDbContext dbContext)
    {
        return new ApplicationViewService(dbContext,
                                          new ImageReferenceParser(),
                                          new TestOptionsMonitor<DockerUpdateGuardOptions>(new DockerUpdateGuardOptions()),
                                          new SharedBaseImageQueryService(dbContext));
    }

    /// <summary>
    /// Add a discovered image in a state, a container running its version and a vulnerability of that version
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="dockerInstance">Docker instance</param>
    /// <param name="name">Image name, also the container identifier and, lower-cased, the repository</param>
    /// <param name="stateReason">State reason</param>
    /// <returns>Observed image</returns>
    private static async Task<ObservedImage> AddRunningOwnImageAsync(DockerUpdateGuardDbContext dbContext,
                                                                     DockerInstance dockerInstance,
                                                                     string name,
                                                                     ObservedImageStateReason stateReason)
    {
        var repository = $"company/{name.ToLowerInvariant()}";
        var imageVersion = await new ImageCatalogRepository(dbContext).GetOrCreateImageVersionAsync("docker.io",
                                                                                                    repository,
                                                                                                    "1.0.0",
                                                                                                    $"sha256:{name}",
                                                                                                    cancellationToken: CancellationToken.None)
                                                                      .ConfigureAwait(false);
        var observedImage = ObservedImageStates.Apply(new ObservedImage
                                                      {
                                                          Name = name,
                                                          CurrentImageVersionId = imageVersion.Id,
                                                          Source = RegistrationSource.Discovery,
                                                      },
                                                      stateReason);

        dbContext.ObservedImages.Add(observedImage);
        dbContext.ContainerSnapshots.Add(new ContainerSnapshot
                                         {
                                             DockerInstance = dockerInstance,
                                             ImageVersionId = imageVersion.Id,
                                             ContainerId = name,
                                             Name = name,
                                             Status = ContainerRuntimeStatus.Running,
                                             IsRunning = true,
                                         });
        dbContext.VulnerabilityFindings.Add(new VulnerabilityFinding
                                            {
                                                ImageVersionId = imageVersion.Id,
                                                AdvisoryId = "CVE-2026-0001",
                                                Title = "Shared finding",
                                                Severity = VulnerabilitySeverity.High,
                                                Source = VulnerabilitySource.Trivy,
                                                IsActive = true,
                                            });

        return observedImage;
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify an ignored image is in no list, has no detail and is no own image of a container or an affected image, while a disabled one stays
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC11")]
    public async Task ApplicationViewServiceIgnoredImageIsHiddenAsync()
    {
        var dbContext = CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var dockerInstance = CreateDockerInstance();
            var ignored = await AddRunningOwnImageAsync(dbContext, dockerInstance, "ignored", ObservedImageStateReason.Ignored).ConfigureAwait(false);
            var disabled = await AddRunningOwnImageAsync(dbContext, dockerInstance, "disabled", ObservedImageStateReason.DisabledByUser).ConfigureAwait(false);

            await dbContext.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);

            var service = CreateService(dbContext);
            var allImages = await service.GetObservedImagesAsync(CancellationToken.None).ConfigureAwait(false);
            var discoveryImages = await service.GetDiscoveryObservedImagesAsync(CancellationToken.None).ConfigureAwait(false);
            var ignoredDetail = await service.GetObservedImageDetailAsync(ignored.Id, CancellationToken.None).ConfigureAwait(false);
            var disabledDetail = await service.GetObservedImageDetailAsync(disabled.Id, CancellationToken.None).ConfigureAwait(false);
            var containers = await service.GetRuntimeContainersAsync(CancellationToken.None).ConfigureAwait(false);
            var ignoredContainer = await service.GetRuntimeContainerDetailAsync(dockerInstance.Id, "ignored", CancellationToken.None).ConfigureAwait(false);
            var overview = await service.GetVulnerabilityOverviewAsync(CancellationToken.None).ConfigureAwait(false);
            var affectedImages = overview.Single().AffectedImages;
            var ignoredAffected = affectedImages.Single(entity => entity.ImageVersionId == ignored.CurrentImageVersionId);
            var disabledAffected = affectedImages.Single(entity => entity.ImageVersionId == disabled.CurrentImageVersionId);

            Assert.AreSequenceEqual(["disabled"], allImages.Select(entity => entity.Name).ToList(), "The image list must leave out the ignored image only");
            Assert.AreSequenceEqual(["disabled"], discoveryImages.Select(entity => entity.Name).ToList(), "The own image list must leave out the ignored image only");
            Assert.AreEqual(ObservedImageStateReason.DisabledByUser, discoveryImages[0].StateReason, "The list item must carry the state");
            Assert.IsNull(ignoredDetail, "An ignored image must have no detail");
            Assert.AreEqual(ObservedImageStateReason.DisabledByUser, disabledDetail?.StateReason, "The detail must carry the state");
            Assert.IsNull(containers.Single(entity => entity.ContainerId == "ignored").LinkedObservedImageId, "No container may refer to the ignored image");
            Assert.AreEqual(disabled.Id, containers.Single(entity => entity.ContainerId == "disabled").LinkedObservedImageId, "A disabled image keeps its containers");
            Assert.IsNull(ignoredContainer?.LinkedObservedImageId, "The container detail must not refer to the ignored image");
            Assert.IsNull(ignoredAffected.ObservedImageId, "The affected image must not link the ignored image");
            Assert.IsFalse(ignoredAffected.IsOwnImage, "The affected image must not be an own image");
            Assert.AreEqual(disabled.Id, disabledAffected.ObservedImageId, "A disabled image stays linked from the affected image");
        }
    }

    /// <summary>
    /// Verify the ignored images are listed by name with their repository and the time they were ignored
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC11")]
    public async Task ApplicationViewServiceIgnoredImagesAreListedByNameAsync()
    {
        var dbContext = CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var dockerInstance = CreateDockerInstance();
            var zulu = await AddRunningOwnImageAsync(dbContext, dockerInstance, "zulu", ObservedImageStateReason.Ignored).ConfigureAwait(false);
            var alpha = await AddRunningOwnImageAsync(dbContext, dockerInstance, "Bravo", ObservedImageStateReason.Ignored).ConfigureAwait(false);

            await AddRunningOwnImageAsync(dbContext, dockerInstance, "enabled", ObservedImageStateReason.None).ConfigureAwait(false);
            await AddRunningOwnImageAsync(dbContext, dockerInstance, "disabled", ObservedImageStateReason.DisabledByUser).ConfigureAwait(false);

            zulu.StateChangedAtUtc = new DateTimeOffset(2026, 3, 5, 12, 0, 0, TimeSpan.Zero);
            await dbContext.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);

            var service = CreateService(dbContext);

            var ignored = await service.GetIgnoredObservedImagesAsync(CancellationToken.None).ConfigureAwait(false);

            Assert.AreSequenceEqual(["Bravo", "zulu"], ignored.Select(entity => entity.Name).ToList(), "Only the ignored images, by name ignoring letter case");
            Assert.AreEqual(alpha.Id, ignored[0].Id, "The entry must carry the identifier");
            Assert.AreEqual("docker.io/company/zulu", ignored[1].Repository, "The repository must name registry and repository");
            Assert.AreEqual(zulu.StateChangedAtUtc, ignored[1].IgnoredAtUtc, "The time must be the time of the state change");
        }
    }

    #endregion // Methods
}