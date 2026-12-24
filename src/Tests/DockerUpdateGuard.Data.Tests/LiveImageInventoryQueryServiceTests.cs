using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Data.Queries;
using DockerUpdateGuard.Data.Tests.Data;

namespace DockerUpdateGuard.Data.Tests;

/// <summary>
/// Tests for <see cref="LiveImageInventoryQueryService"/>
/// </summary>
[TestClass]
public class LiveImageInventoryQueryServiceTests
{
    #region Properties

    /// <summary>
    /// Context for the tests
    /// </summary>
    public TestContext TestContext { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Verify the live inventory contains observed, running and base image versions while excluding orphaned versions
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task LiveImageInventoryQueryServiceReturnsObservedRunningAndBaseVersionsAsync()
    {
        using (var database = new SqliteTestDatabase())
        {
            var dbContext = database.CreateDbContext();

            await using (dbContext.ConfigureAwait(false))
            {
                var appRepository = new RegistryRepository
                                    {
                                        Registry = "docker.io",
                                        Repository = "company/app"
                                    };
                var appVersion = new ImageVersion
                                 {
                                     RegistryRepository = appRepository,
                                     Tag = "1.0.0",
                                     Digest = "sha256:app"
                                 };
                var baseRepository = new RegistryRepository
                                     {
                                         Registry = "docker.io",
                                         Repository = "library/debian"
                                     };
                var baseVersion = new ImageVersion
                                  {
                                      RegistryRepository = baseRepository,
                                      Tag = "12-slim",
                                      Digest = "sha256:base"
                                  };
                var runningRepository = new RegistryRepository
                                        {
                                            Registry = "docker.io",
                                            Repository = "company/worker"
                                        };
                var runningVersion = new ImageVersion
                                     {
                                         RegistryRepository = runningRepository,
                                         Tag = "2.0.0",
                                         Digest = "sha256:running"
                                     };
                var staleRepository = new RegistryRepository
                                      {
                                          Registry = "docker.io",
                                          Repository = "company/legacy"
                                      };
                var staleVersion = new ImageVersion
                                   {
                                       RegistryRepository = staleRepository,
                                       Tag = "latest",
                                       Digest = "sha256:stale"
                                   };
                var observedImage = new ObservedImage
                                    {
                                        Name = "Company App",
                                        CurrentImageVersion = appVersion
                                    };
                var dockerInstance = new DockerInstance
                                     {
                                         Name = "Production",
                                         EndpointUri = "https://docker.example.test",
                                         ConnectionKind = DockerConnectionKind.Https
                                     };
                var previousScanRun = new ScanRun
                                      {
                                          Type = ScanRunType.RuntimeContainer,
                                          StartedAtUtc = DateTimeOffset.UtcNow.AddHours(-2)
                                      };
                var latestScanRun = new ScanRun
                                    {
                                        Type = ScanRunType.RuntimeContainer,
                                        StartedAtUtc = DateTimeOffset.UtcNow
                                    };
                var staleSnapshot = new ContainerSnapshot
                                    {
                                        DockerInstance = dockerInstance,
                                        ImageVersion = staleVersion,
                                        ScanRun = previousScanRun,
                                        ContainerId = "container-1",
                                        Name = "worker-old",
                                        RecordedAtUtc = DateTimeOffset.UtcNow.AddHours(-2)
                                    };
                var runningSnapshot = new ContainerSnapshot
                                      {
                                          DockerInstance = dockerInstance,
                                          ImageVersion = runningVersion,
                                          ScanRun = latestScanRun,
                                          ContainerId = "container-1",
                                          Name = "worker-new",
                                          RecordedAtUtc = DateTimeOffset.UtcNow
                                      };
                var relationship = new ImageRelationship
                                   {
                                       ChildImageVersion = appVersion,
                                       BaseImageVersion = baseVersion,
                                       RelationshipType = ImageRelationshipType.BaseImage,
                                       Depth = 1
                                   };

                dbContext.AddRange(appVersion,
                                   baseVersion,
                                   runningVersion,
                                   staleVersion,
                                   observedImage,
                                   dockerInstance,
                                   previousScanRun,
                                   latestScanRun,
                                   staleSnapshot,
                                   runningSnapshot,
                                   relationship);

                await dbContext.SaveChangesAsync(TestContext.CancellationToken).ConfigureAwait(false);

                var queryService = new LiveImageInventoryQueryService(dbContext);

                var liveImageVersionIds = await queryService.GetLiveImageVersionIdsAsync(TestContext.CancellationToken).ConfigureAwait(false);

                Assert.Contains(id => id == appVersion.Id, liveImageVersionIds, "The current version of an observed image must be live");
                Assert.Contains(id => id == baseVersion.Id, liveImageVersionIds, "The base image of an observed image must be live");
                Assert.Contains(id => id == runningVersion.Id, liveImageVersionIds, "The image version from the latest runtime scan must be live");
                Assert.DoesNotContain(id => id == staleVersion.Id, liveImageVersionIds, "An image version only present in an older runtime scan must not be live");
            }
        }
    }

    /// <summary>
    /// Verify only the current versions of enabled observed images are live
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task LiveImageInventoryQueryServiceGetLiveImageVersionIdsExcludesDisabledObservedImagesAsync()
    {
        using (var database = new SqliteTestDatabase())
        {
            var dbContext = database.CreateDbContext();

            await using (dbContext.ConfigureAwait(false))
            {
                var images = Enum.GetValues<ObservedImageStateReason>()
                                 .Select(CreateObservedImage)
                                 .ToList();

                dbContext.ObservedImages.AddRange(images);

                await dbContext.SaveChangesAsync(TestContext.CancellationToken).ConfigureAwait(false);

                var queryService = new LiveImageInventoryQueryService(dbContext);

                var liveImageVersionIds = await queryService.GetLiveImageVersionIdsAsync(TestContext.CancellationToken).ConfigureAwait(false);
                var enabledVersionId = images.Single(image => image.IsEnabled).CurrentImageVersionId;

                Assert.AreSequenceEqual([enabledVersionId], liveImageVersionIds.ToList(), "Disabled, missing and ignored images must not be live");
            }
        }
    }

    /// <summary>
    /// Verify snapshots without a runtime scan run fall back to the latest snapshot per container
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task LiveImageInventoryQueryServiceFallsBackToLatestSnapshotPerContainerWithoutRuntimeScanAsync()
    {
        using (var database = new SqliteTestDatabase())
        {
            var dbContext = database.CreateDbContext();

            await using (dbContext.ConfigureAwait(false))
            {
                var repository = new RegistryRepository
                                 {
                                     Registry = "docker.io",
                                     Repository = "company/worker"
                                 };
                var olderVersion = new ImageVersion
                                   {
                                       RegistryRepository = repository,
                                       Tag = "latest",
                                       Digest = "sha256:older"
                                   };
                var newerVersion = new ImageVersion
                                   {
                                       RegistryRepository = repository,
                                       Tag = "latest",
                                       Digest = "sha256:newer"
                                   };
                var dockerInstance = new DockerInstance
                                     {
                                         Name = "Production",
                                         EndpointUri = "https://docker.example.test",
                                         ConnectionKind = DockerConnectionKind.Https
                                     };
                var olderSnapshot = new ContainerSnapshot
                                    {
                                        DockerInstance = dockerInstance,
                                        ImageVersion = olderVersion,
                                        ContainerId = "container-1",
                                        Name = "worker",
                                        RecordedAtUtc = DateTimeOffset.UtcNow.AddHours(-1)
                                    };
                var newerSnapshot = new ContainerSnapshot
                                    {
                                        DockerInstance = dockerInstance,
                                        ImageVersion = newerVersion,
                                        ContainerId = "container-1",
                                        Name = "worker",
                                        RecordedAtUtc = DateTimeOffset.UtcNow
                                    };

                dbContext.AddRange(olderVersion,
                                   newerVersion,
                                   dockerInstance,
                                   olderSnapshot,
                                   newerSnapshot);

                await dbContext.SaveChangesAsync(TestContext.CancellationToken).ConfigureAwait(false);

                var queryService = new LiveImageInventoryQueryService(dbContext);

                var liveImageVersionIds = await queryService.GetLiveImageVersionIdsAsync(TestContext.CancellationToken).ConfigureAwait(false);

                Assert.Contains(id => id == newerVersion.Id, liveImageVersionIds, "Without a runtime scan run the newest snapshot per container must be live");
                Assert.DoesNotContain(id => id == olderVersion.Id, liveImageVersionIds, "An older snapshot of the same container must not be live");
            }
        }
    }

    /// <summary>
    /// Verify the live inventory is empty when no image versions are observed or running
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task LiveImageInventoryQueryServiceReturnsEmptyWhenNothingObservedOrRunningAsync()
    {
        using (var database = new SqliteTestDatabase())
        {
            var dbContext = database.CreateDbContext();

            await using (dbContext.ConfigureAwait(false))
            {
                var orphanRepository = new RegistryRepository
                                       {
                                           Registry = "docker.io",
                                           Repository = "company/orphan"
                                       };
                var orphanVersion = new ImageVersion
                                    {
                                        RegistryRepository = orphanRepository,
                                        Tag = "latest",
                                        Digest = "sha256:orphan"
                                    };

                dbContext.Add(orphanVersion);

                await dbContext.SaveChangesAsync(TestContext.CancellationToken).ConfigureAwait(false);

                var queryService = new LiveImageInventoryQueryService(dbContext);

                var liveImageVersionIds = await queryService.GetLiveImageVersionIdsAsync(TestContext.CancellationToken).ConfigureAwait(false);

                Assert.IsEmpty(liveImageVersionIds,
                               "An image version that is neither observed, running, nor a base image must not appear in the live inventory");
            }
        }
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Create an observed image in a state, with its own repository and version
    /// </summary>
    /// <param name="stateReason">State reason</param>
    /// <returns>Observed image</returns>
    private static ObservedImage CreateObservedImage(ObservedImageStateReason stateReason)
    {
        return new ObservedImage
               {
                   Name = stateReason.ToString(),
                   IsEnabled = stateReason == ObservedImageStateReason.None,
                   StateReason = stateReason,
                   CurrentImageVersion = new ImageVersion
                                         {
                                             RegistryRepository = new RegistryRepository
                                                                  {
                                                                      Registry = "docker.io",
                                                                      Repository = $"company/{stateReason}",
                                                                  },
                                             Tag = "1.0.0",
                                             Digest = $"sha256:{stateReason}",
                                         },
               };
    }

    #endregion // Static methods
}