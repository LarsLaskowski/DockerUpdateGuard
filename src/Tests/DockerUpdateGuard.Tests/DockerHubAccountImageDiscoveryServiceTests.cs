using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Data.Repositories;
using DockerUpdateGuard.DockerHub;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="DockerHubAccountImageDiscoveryService"/>
/// </summary>
[TestClass]
public class DockerHubAccountImageDiscoveryServiceTests
{
    #region Fields

    /// <summary>
    /// Timestamp of the seeded images
    /// </summary>
    private static readonly DateTimeOffset _seedTime = new(2026, 1, 10, 8, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Time of the injected clock
    /// </summary>
    private static readonly DateTimeOffset _now = new(2026, 2, 20, 9, 30, 0, TimeSpan.Zero);

    /// <summary>
    /// Time of a change made while the tags are looked up
    /// </summary>
    private static readonly DateTimeOffset _userChangeTime = new(2026, 2, 19, 7, 0, 0, TimeSpan.Zero);

    #endregion // Fields

    #region Static methods

    /// <summary>
    /// Store a discovered image of a repository in a state
    /// </summary>
    /// <param name="database">Database</param>
    /// <param name="repository">Repository path</param>
    /// <param name="stateReason">State reason</param>
    /// <returns>Stored image</returns>
    private static async Task<ObservedImage> SeedDiscoveredAsync(SqliteTestDatabase database, string repository, ObservedImageStateReason stateReason)
    {
        var dbContext = database.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var observedImage = ObservedImageStates.Apply(new ObservedImage
                                                          {
                                                              Name = repository,
                                                              Source = RegistrationSource.Discovery,
                                                              UpdatedAtUtc = _seedTime,
                                                              CurrentImageVersion = new ImageVersion
                                                                                    {
                                                                                        RegistryRepository = new RegistryRepository
                                                                                                             {
                                                                                                                 Registry = "docker.io",
                                                                                                                 Repository = repository,
                                                                                                             },
                                                                                        Tag = "1.0.0",
                                                                                        Digest = $"sha256:{repository}",
                                                                                        Source = ImageVersionSource.ObservedImage,
                                                                                    },
                                                          },
                                                          stateReason);

            dbContext.ObservedImages.Add(observedImage);
            await dbContext.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);

            return observedImage;
        }
    }

    /// <summary>
    /// Create a Docker Hub client that lists the repositories, each with the tag 2.0.0
    /// </summary>
    /// <param name="repositories">Listed repository paths</param>
    /// <returns>Client substitute</returns>
    private static IDockerHubClient CreateListingClient(params string[] repositories)
    {
        var dockerHubClient = Substitute.For<IDockerHubClient>();

        dockerHubClient.GetRepositoriesAsync("acme", CancellationToken.None)
                       .Returns(ExternalOperationResult.Succeeded<IReadOnlyList<DockerHubRepositoryData>>([
                                                                                                              .. repositories.Select(repository => new DockerHubRepositoryData
                                                                                                                                                   {
                                                                                                                                                       Registry = "docker.io",
                                                                                                                                                       Repository = repository,
                                                                                                                                                   })
                                                                                                          ]));
        dockerHubClient.GetTagsAsync("docker.io", Arg.Any<string>(), cancellationToken: CancellationToken.None)
                       .Returns(CreateTagResult());

        return dockerHubClient;
    }

    /// <summary>
    /// Create a tag lookup answer with the tag 2.0.0
    /// </summary>
    /// <returns>Answer</returns>
    private static ExternalOperationResult<IReadOnlyList<DockerHubTagData>> CreateTagResult()
    {
        return ExternalOperationResult.Succeeded<IReadOnlyList<DockerHubTagData>>([
                                                                                      new DockerHubTagData
                                                                                      {
                                                                                          Tag = "2.0.0",
                                                                                          Digest = "sha256:new",
                                                                                          PublishedAtUtc = _seedTime,
                                                                                      },
                                                                                  ]);
    }

    /// <summary>
    /// Run one discovery of the account with a clock at the test time
    /// </summary>
    /// <param name="database">Database</param>
    /// <param name="dockerHubClient">Docker Hub client</param>
    /// <returns>Logger of the run</returns>
    private static async Task<TestLogger<DockerHubAccountImageDiscoveryService>> SynchronizeAsync(SqliteTestDatabase database, IDockerHubClient dockerHubClient)
    {
        var logger = new TestLogger<DockerHubAccountImageDiscoveryService>();
        var timeProvider = Substitute.For<TimeProvider>();
        var options = new DockerUpdateGuardOptions
                      {
                          DockerHub = new DockerHubOptions
                                      {
                                          Registry = "docker.io",
                                          UserName = "acme",
                                          Pat = "configured-pat",
                                      },
                      };
        var dbContext = database.CreateDbContext();

        timeProvider.GetUtcNow().Returns(_now);

        await using (dbContext.ConfigureAwait(false))
        {
            var service = new DockerHubAccountImageDiscoveryService(dbContext,
                                                                    dockerHubClient,
                                                                    new ImageCatalogRepository(dbContext),
                                                                    logger,
                                                                    new TestOptionsMonitor<DockerUpdateGuardOptions>(options),
                                                                    timeProvider);

            await service.SynchronizeAccountImagesAsync(CancellationToken.None)
                         .ConfigureAwait(false);
        }

        return logger;
    }

    /// <summary>
    /// Read all observed images and the number of catalog versions
    /// </summary>
    /// <param name="database">Database</param>
    /// <returns>Images and version count</returns>
    private static async Task<(List<ObservedImage> Images, int VersionCount)> ReadStateAsync(SqliteTestDatabase database)
    {
        var dbContext = database.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var images = await dbContext.ObservedImages.AsNoTracking().ToListAsync(CancellationToken.None).ConfigureAwait(false);
            var versionCount = await dbContext.ImageVersions.CountAsync(CancellationToken.None).ConfigureAwait(false);

            return (images, versionCount);
        }
    }

    /// <summary>
    /// Assert a stored image is as it was seeded
    /// </summary>
    /// <param name="stored">Stored image</param>
    /// <param name="seeded">Seeded image</param>
    private static void AssertUnchanged(ObservedImage stored, ObservedImage seeded)
    {
        Assert.AreEqual(seeded.StateReason, stored.StateReason, $"The reason of {seeded.Name} must be unchanged");
        Assert.AreEqual(seeded.IsEnabled, stored.IsEnabled, $"The flag of {seeded.Name} must be unchanged");
        Assert.AreEqual(seeded.CurrentImageVersionId, stored.CurrentImageVersionId, $"The version of {seeded.Name} must be unchanged");
        Assert.AreEqual(_seedTime, stored.UpdatedAtUtc, $"The update time of {seeded.Name} must be unchanged");
    }

    /// <summary>
    /// Assert the completion log carries the counts
    /// </summary>
    /// <param name="logger">Logger of the run</param>
    /// <param name="counts">Text of the counts of the completion message</param>
    private static void AssertCompletion(TestLogger<DockerHubAccountImageDiscoveryService> logger, string counts)
    {
        var message = logger.Entries.Single(entry => entry.EventId.Id == 2096).Message;

        Assert.AreEqual($"Synchronized Docker Hub account acme with {counts}", message, "The completion log must count the repositories by outcome");
    }

    /// <summary>
    /// Run a discovery of a repository whose image is in a state the user chose, and assert nothing is looked up, written or changed
    /// </summary>
    /// <param name="stateReason">State chosen by the user</param>
    /// <returns>Task</returns>
    private static async Task AssertUserDecisionKeptAsync(ObservedImageStateReason stateReason)
    {
        using (var database = new SqliteTestDatabase())
        {
            var seeded = await SeedDiscoveredAsync(database, "acme/api", stateReason).ConfigureAwait(false);
            var dockerHubClient = CreateListingClient("acme/api");

            var logger = await SynchronizeAsync(database, dockerHubClient).ConfigureAwait(false);

            var (images, versionCount) = await ReadStateAsync(database).ConfigureAwait(false);

            await dockerHubClient.DidNotReceiveWithAnyArgs().GetTagsAsync(default!, default!, cancellationToken: default).ConfigureAwait(false);
            Assert.HasCount(1, images, "The repository must not get a second image");
            Assert.AreEqual(1, versionCount, "No catalog entry may be written");
            AssertUnchanged(images[0], seeded);
            AssertCompletion(logger, "1 repositories, 0 synchronized images, 0 disabled images, 0 skipped repositories, and 1 repositories skipped as disabled or ignored");
        }
    }

    /// <summary>
    /// Configure the Docker Hub client with the account repositories and their tags
    /// </summary>
    /// <param name="dockerHubClient">Docker Hub client substitute to configure</param>
    private static void ConfigureAccountRepositories(IDockerHubClient dockerHubClient)
    {
        dockerHubClient.GetRepositoriesAsync("acme", CancellationToken.None)
                       .Returns(ExternalOperationResult.Succeeded<IReadOnlyList<DockerHubRepositoryData>>([
                                                                                                              new DockerHubRepositoryData
                                                                                                              {
                                                                                                                  Registry = "docker.io",
                                                                                                                  Repository = "acme/api",
                                                                                                                  Description = "API service",
                                                                                                              },
                                                                                                              new DockerHubRepositoryData
                                                                                                              {
                                                                                                                  Registry = "docker.io",
                                                                                                                  Repository = "acme/web",
                                                                                                                  Description = "Web frontend",
                                                                                                              },
                                                                                                          ]));
        dockerHubClient.GetTagsAsync("docker.io",
                                     "acme/api",
                                     cancellationToken: CancellationToken.None)
                       .Returns(ExternalOperationResult.Succeeded<IReadOnlyList<DockerHubTagData>>([
                                                                                                       new DockerHubTagData
                                                                                                       {
                                                                                                           Tag = "1.1.0",
                                                                                                           Digest = "sha256:new-api",
                                                                                                           PublishedAtUtc = DateTimeOffset.UtcNow,
                                                                                                       },
                                                                                                   ]));
        dockerHubClient.GetTagsAsync("docker.io",
                                     "acme/web",
                                     cancellationToken: CancellationToken.None)
                       .Returns(ExternalOperationResult.Succeeded<IReadOnlyList<DockerHubTagData>>([
                                                                                                       new DockerHubTagData
                                                                                                       {
                                                                                                           Tag = "latest",
                                                                                                           Digest = "sha256:web",
                                                                                                           PublishedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-5),
                                                                                                       },
                                                                                                       new DockerHubTagData
                                                                                                       {
                                                                                                           Tag = "1.0.0",
                                                                                                           Digest = "sha256:web-old",
                                                                                                           PublishedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-10),
                                                                                                       },
                                                                                                   ]));
    }

    /// <summary>
    /// Seed discovered observed images for an existing and a removed repository and a manual observed image
    /// </summary>
    /// <param name="dbContext">Database context to seed</param>
    /// <param name="imageCatalogRepository">Image catalog repository of the context</param>
    /// <returns>Task</returns>
    private static async Task SeedDiscoveredAndManualImagesAsync(DockerUpdateGuardDbContext dbContext, ImageCatalogRepository imageCatalogRepository)
    {
        var existingRepositoryTask = imageCatalogRepository.GetOrCreateRegistryRepositoryAsync("docker.io",
                                                                                               "acme/api",
                                                                                               CancellationToken.None);
        var existingRepository = await existingRepositoryTask.ConfigureAwait(false);
        var existingVersion = new ImageVersion
                              {
                                  RegistryRepositoryId = existingRepository.Id,
                                  RegistryRepository = existingRepository,
                                  Tag = "1.0.0",
                                  Digest = "sha256:old",
                                  Source = ImageVersionSource.ObservedImage,
                              };
        var removedRepositoryTask = imageCatalogRepository.GetOrCreateRegistryRepositoryAsync("docker.io",
                                                                                              "acme/removed",
                                                                                              CancellationToken.None);
        var removedRepository = await removedRepositoryTask.ConfigureAwait(false);
        var removedVersion = new ImageVersion
                             {
                                 RegistryRepositoryId = removedRepository.Id,
                                 RegistryRepository = removedRepository,
                                 Tag = "0.9.0",
                                 Digest = "sha256:removed",
                                 Source = ImageVersionSource.ObservedImage,
                             };
        var manualRepositoryTask = imageCatalogRepository.GetOrCreateRegistryRepositoryAsync("docker.io",
                                                                                             "acme/manual",
                                                                                             CancellationToken.None);
        var manualRepository = await manualRepositoryTask.ConfigureAwait(false);
        var manualVersion = new ImageVersion
                            {
                                RegistryRepositoryId = manualRepository.Id,
                                RegistryRepository = manualRepository,
                                Tag = "2.0.0",
                                Digest = "sha256:manual",
                                Source = ImageVersionSource.ObservedImage,
                            };

        dbContext.ImageVersions.AddRange(existingVersion,
                                         removedVersion,
                                         manualVersion);
        dbContext.ObservedImages.AddRange(new ObservedImage
                                          {
                                              Name = "acme/api",
                                              CurrentImageVersion = existingVersion,
                                              Source = RegistrationSource.Discovery,
                                          },
                                          new ObservedImage
                                          {
                                              Name = "acme/removed",
                                              CurrentImageVersion = removedVersion,
                                              Source = RegistrationSource.Discovery,
                                          },
                                          new ObservedImage
                                          {
                                              Name = "Manual image",
                                              CurrentImageVersion = manualVersion,
                                              Source = RegistrationSource.Manual,
                                          });
        await dbContext.SaveChangesAsync(CancellationToken.None)
                       .ConfigureAwait(false);
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify Docker Hub account synchronization creates, updates and disables discovered observed images
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task DockerHubAccountImageDiscoveryServiceSynchronizeAccountImagesAsyncSynchronizesRepositoriesAsync()
    {
        using (var database = new SqliteTestDatabase())
        {
            var dbContext = database.CreateDbContext();

            await using (dbContext.ConfigureAwait(false))
            {
                var imageCatalogRepository = new ImageCatalogRepository(dbContext);
                var logger = new TestLogger<DockerHubAccountImageDiscoveryService>();
                var dockerHubClient = Substitute.For<IDockerHubClient>();
                var optionsMonitor = new TestOptionsMonitor<DockerUpdateGuardOptions>(new DockerUpdateGuardOptions
                                                                                      {
                                                                                          DockerHub = new DockerHubOptions
                                                                                                      {
                                                                                                          Registry = "docker.io",
                                                                                                          UserName = "acme",
                                                                                                          Pat = "configured-pat",
                                                                                                      },
                                                                                      });

                await SeedDiscoveredAndManualImagesAsync(dbContext, imageCatalogRepository).ConfigureAwait(false);

                ConfigureAccountRepositories(dockerHubClient);

                var service = new DockerHubAccountImageDiscoveryService(dbContext,
                                                                        dockerHubClient,
                                                                        imageCatalogRepository,
                                                                        logger,
                                                                        optionsMonitor,
                                                                        TimeProvider.System);

                await service.SynchronizeAccountImagesAsync(CancellationToken.None)
                             .ConfigureAwait(false);

                var discoveredImages = await dbContext.ObservedImages.Include(entity => entity.CurrentImageVersion.RegistryRepository)
                                                                     .Where(entity => entity.Source == RegistrationSource.Discovery)
                                                                     .OrderBy(entity => entity.Name)
                                                                     .ToListAsync(CancellationToken.None)
                                                                     .ConfigureAwait(false);
                var apiImage = discoveredImages.Single(entity => entity.Name == "acme/api");
                var webImage = discoveredImages.Single(entity => entity.Name == "acme/web");
                var removedImage = discoveredImages.Single(entity => entity.Name == "acme/removed");
                var manualImageTask = dbContext.ObservedImages.SingleAsync(entity => entity.Name == "Manual image", CancellationToken.None);
                var manualImage = await manualImageTask.ConfigureAwait(false);

                Assert.HasCount(3,
                                discoveredImages,
                                "Synchronization must keep existing discovered images and add new ones as needed");
                Assert.AreEqual("1.1.0",
                                apiImage.CurrentImageVersion.Tag,
                                "Synchronization must update existing discovered images to the selected repository tag");
                Assert.AreEqual("API service",
                                apiImage.Description,
                                "Synchronization must refresh the discovered image description");
                Assert.AreEqual("latest",
                                webImage.CurrentImageVersion.Tag,
                                "Synchronization must prefer the latest tag when it is present");
                Assert.IsTrue(webImage.IsEnabled, "Synchronization must enable newly discovered images");
                Assert.IsFalse(removedImage.IsEnabled, "Synchronization must disable discovered images that are no longer present in the account");
                Assert.IsTrue(manualImage.IsEnabled, "Synchronization must not modify manual observed images");
                Assert.Contains(entry => entry.EventId.Id == 2096, logger.Entries, "Synchronization must emit a completion log entry");
            }
        }
    }

    /// <summary>
    /// Verify a discovered repository name over 200 characters is cut for the observed image name, new and existing, while the catalog keeps the repository whole
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task DockerHubAccountImageDiscoveryServiceSynchronizeAccountImagesAsyncWhenRepositoryExceedsNameLengthCutsNameAsync()
    {
        using (var database = new SqliteTestDatabase())
        {
            var dbContext = database.CreateDbContext();

            await using (dbContext.ConfigureAwait(false))
            {
                var imageCatalogRepository = new ImageCatalogRepository(dbContext);
                var dockerHubClient = Substitute.For<IDockerHubClient>();
                var existingLongRepository = "acme/" + new string('a', 250);
                var newLongRepository = "acme/" + new string('b', 250);
                var optionsMonitor = new TestOptionsMonitor<DockerUpdateGuardOptions>(new DockerUpdateGuardOptions
                                                                                      {
                                                                                          DockerHub = new DockerHubOptions
                                                                                                      {
                                                                                                          Registry = "docker.io",
                                                                                                          UserName = "acme",
                                                                                                          Pat = "configured-pat",
                                                                                                      },
                                                                                      });
                var existingRepository = await imageCatalogRepository.GetOrCreateRegistryRepositoryAsync("docker.io",
                                                                                                         existingLongRepository,
                                                                                                         CancellationToken.None)
                                                                     .ConfigureAwait(false);
                var existingVersion = new ImageVersion
                                      {
                                          RegistryRepositoryId = existingRepository.Id,
                                          RegistryRepository = existingRepository,
                                          Tag = "1.0.0",
                                          Digest = "sha256:old",
                                          Source = ImageVersionSource.ObservedImage,
                                      };

                dbContext.ImageVersions.Add(existingVersion);
                dbContext.ObservedImages.Add(new ObservedImage
                                             {
                                                 Name = "Previous name",
                                                 CurrentImageVersion = existingVersion,
                                                 Source = RegistrationSource.Discovery,
                                             });
                await dbContext.SaveChangesAsync(CancellationToken.None)
                               .ConfigureAwait(false);

                dockerHubClient.GetRepositoriesAsync("acme", CancellationToken.None)
                               .Returns(ExternalOperationResult.Succeeded<IReadOnlyList<DockerHubRepositoryData>>([
                                                                                                                      new DockerHubRepositoryData
                                                                                                                      {
                                                                                                                          Registry = "docker.io",
                                                                                                                          Repository = existingLongRepository,
                                                                                                                      },
                                                                                                                      new DockerHubRepositoryData
                                                                                                                      {
                                                                                                                          Registry = "docker.io",
                                                                                                                          Repository = newLongRepository,
                                                                                                                      },
                                                                                                                  ]));
                dockerHubClient.GetTagsAsync("docker.io",
                                             Arg.Any<string>(),
                                             cancellationToken: CancellationToken.None)
                               .Returns(ExternalOperationResult.Succeeded<IReadOnlyList<DockerHubTagData>>([
                                                                                                               new DockerHubTagData
                                                                                                               {
                                                                                                                   Tag = "latest",
                                                                                                                   Digest = "sha256:new",
                                                                                                                   PublishedAtUtc = DateTimeOffset.UtcNow,
                                                                                                               },
                                                                                                           ]));

                var service = new DockerHubAccountImageDiscoveryService(dbContext,
                                                                        dockerHubClient,
                                                                        imageCatalogRepository,
                                                                        new TestLogger<DockerHubAccountImageDiscoveryService>(),
                                                                        optionsMonitor,
                                                                        TimeProvider.System);

                await service.SynchronizeAccountImagesAsync(CancellationToken.None)
                             .ConfigureAwait(false);

                var observedImages = await dbContext.ObservedImages.Include(entity => entity.CurrentImageVersion.RegistryRepository)
                                                                   .ToListAsync(CancellationToken.None)
                                                                   .ConfigureAwait(false);
                var existingImage = observedImages.Single(entity => entity.CurrentImageVersion.RegistryRepository.Repository == existingLongRepository);
                var newImage = observedImages.Single(entity => entity.CurrentImageVersion.RegistryRepository.Repository == newLongRepository);

                Assert.HasCount(2, observedImages, "Both repositories must be kept, none may be skipped for its length");
                Assert.AreEqual(existingLongRepository[..199] + "…", existingImage.Name, "The name of an existing observed image must be cut to 200 characters ending in the marker");
                Assert.AreEqual(newLongRepository[..199] + "…", newImage.Name, "The name of a new observed image must be cut to 200 characters ending in the marker");
            }
        }
    }

    /// <summary>
    /// Verify Docker Hub account synchronization skips execution when no PAT is configured
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task DockerHubAccountImageDiscoveryServiceSynchronizeAccountImagesAsyncSkipsWithoutPatAsync()
    {
        using (var database = new SqliteTestDatabase())
        {
            var dbContext = database.CreateDbContext();

            await using (dbContext.ConfigureAwait(false))
            {
                var dockerHubClient = Substitute.For<IDockerHubClient>();
                var logger = new TestLogger<DockerHubAccountImageDiscoveryService>();
                var service = new DockerHubAccountImageDiscoveryService(dbContext,
                                                                        dockerHubClient,
                                                                        new ImageCatalogRepository(dbContext),
                                                                        logger,
                                                                        new TestOptionsMonitor<DockerUpdateGuardOptions>(new DockerUpdateGuardOptions()),
                                                                        TimeProvider.System);

                await service.SynchronizeAccountImagesAsync(CancellationToken.None)
                             .ConfigureAwait(false);

                var repositoriesTask = dockerHubClient.DidNotReceive()
                                                      .GetRepositoriesAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());

                await repositoriesTask.ConfigureAwait(false);
                Assert.Contains(entry => entry.EventId.Id == 2092, logger.Entries, "Synchronization must log when Docker Hub account discovery is skipped because no PAT is configured");
            }
        }
    }

    /// <summary>
    /// Verify Docker Hub account synchronization skips execution when no user name is configured
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task DockerHubAccountImageDiscoveryServiceSynchronizeAccountImagesAsyncSkipsWithoutUserNameAsync()
    {
        using (var database = new SqliteTestDatabase())
        {
            var dbContext = database.CreateDbContext();

            await using (dbContext.ConfigureAwait(false))
            {
                var dockerHubClient = Substitute.For<IDockerHubClient>();
                var logger = new TestLogger<DockerHubAccountImageDiscoveryService>();
                var options = new DockerUpdateGuardOptions
                              {
                                  DockerHub = new DockerHubOptions
                                              {
                                                  Pat = "configured-pat",
                                              },
                              };
                var service = new DockerHubAccountImageDiscoveryService(dbContext,
                                                                        dockerHubClient,
                                                                        new ImageCatalogRepository(dbContext),
                                                                        logger,
                                                                        new TestOptionsMonitor<DockerUpdateGuardOptions>(options),
                                                                        TimeProvider.System);

                await service.SynchronizeAccountImagesAsync(CancellationToken.None)
                             .ConfigureAwait(false);

                var repositoriesTask = dockerHubClient.DidNotReceive()
                                                      .GetRepositoriesAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());

                await repositoriesTask.ConfigureAwait(false);
                Assert.Contains(entry => entry.EventId.Id == 2097, logger.Entries, "Synchronization must log when Docker Hub account discovery is skipped because no user name is configured");
            }
        }
    }

    /// <summary>
    /// Verify a listed repository the user disabled stays disabled, without tag lookup, and is counted apart
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public Task DockerHubAccountImageDiscoveryServiceSynchronizeUserDisabledImageStaysDisabledAsync()
    {
        return AssertUserDecisionKeptAsync(ObservedImageStateReason.DisabledByUser);
    }

    /// <summary>
    /// Verify a listed repository the user ignored is not created again, without tag lookup, and is counted apart
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public Task DockerHubAccountImageDiscoveryServiceSynchronizeIgnoredRepositoryIsNotRecreatedAsync()
    {
        return AssertUserDecisionKeptAsync(ObservedImageStateReason.Ignored);
    }

    /// <summary>
    /// Verify a listed repository that was missing is enabled again at the time of the injected clock
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task DockerHubAccountImageDiscoveryServiceSynchronizeMissingImageIsEnabledAgainAsync()
    {
        using (var database = new SqliteTestDatabase())
        {
            await SeedDiscoveredAsync(database, "acme/api", ObservedImageStateReason.MissingFromAccount).ConfigureAwait(false);

            var logger = await SynchronizeAsync(database, CreateListingClient("acme/api")).ConfigureAwait(false);

            var (images, _) = await ReadStateAsync(database).ConfigureAwait(false);

            Assert.AreEqual(ObservedImageStateReason.None, images[0].StateReason, "The reason must be cleared");
            Assert.IsTrue(images[0].IsEnabled, "The image must be enabled");
            Assert.AreEqual(_now, images[0].StateChangedAtUtc, "The state change must carry the time of the injected clock");
            Assert.AreEqual(_now, images[0].UpdatedAtUtc, "The update must carry the time of the injected clock");
            AssertCompletion(logger, "1 repositories, 1 synchronized images, 0 disabled images, 0 skipped repositories, and 0 repositories skipped as disabled or ignored");
        }
    }

    /// <summary>
    /// Verify an unlisted enabled image becomes missing and every other unlisted one stays unchanged
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task DockerHubAccountImageDiscoveryServiceSynchronizeUnlistedImagesKeepUserStateAsync()
    {
        using (var database = new SqliteTestDatabase())
        {
            var enabled = await SeedDiscoveredAsync(database, "acme/enabled", ObservedImageStateReason.None).ConfigureAwait(false);
            var disabled = await SeedDiscoveredAsync(database, "acme/disabled", ObservedImageStateReason.DisabledByUser).ConfigureAwait(false);
            var ignored = await SeedDiscoveredAsync(database, "acme/ignored", ObservedImageStateReason.Ignored).ConfigureAwait(false);
            var missing = await SeedDiscoveredAsync(database, "acme/missing", ObservedImageStateReason.MissingFromAccount).ConfigureAwait(false);

            var logger = await SynchronizeAsync(database, CreateListingClient()).ConfigureAwait(false);

            var (images, _) = await ReadStateAsync(database).ConfigureAwait(false);

            var storedEnabled = images.Single(image => image.Id == enabled.Id);

            Assert.AreEqual(ObservedImageStateReason.MissingFromAccount, storedEnabled.StateReason, "The enabled image must be recorded as missing");
            Assert.IsFalse(storedEnabled.IsEnabled, "The missing image must not be enabled");
            Assert.AreEqual(_now, storedEnabled.UpdatedAtUtc, "The change must carry the time of the injected clock");
            AssertUnchanged(images.Single(image => image.Id == disabled.Id), disabled);
            AssertUnchanged(images.Single(image => image.Id == ignored.Id), ignored);
            AssertUnchanged(images.Single(image => image.Id == missing.Id), missing);
            AssertCompletion(logger, "0 repositories, 0 synchronized images, 1 disabled images, 0 skipped repositories, and 0 repositories skipped as disabled or ignored");
        }
    }

    /// <summary>
    /// Verify a state the user sets while the tag lookup runs is kept
    /// </summary>
    /// <param name="seededReason">State before the run</param>
    /// <param name="userReason">State set during the lookup</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow(ObservedImageStateReason.MissingFromAccount, ObservedImageStateReason.Ignored)]
    [DataRow(ObservedImageStateReason.None, ObservedImageStateReason.DisabledByUser)]
    public async Task DockerHubAccountImageDiscoveryServiceSynchronizeStateChangedDuringLookupIsKeptAsync(ObservedImageStateReason seededReason, ObservedImageStateReason userReason)
    {
        using (var database = new SqliteTestDatabase())
        {
            var seeded = await SeedDiscoveredAsync(database, "acme/api", seededReason).ConfigureAwait(false);
            var dockerHubClient = CreateListingClient("acme/api");

            dockerHubClient.GetTagsAsync("docker.io", "acme/api", cancellationToken: CancellationToken.None)
                           .Returns(async _ =>
                                    {
                                        var userContext = database.CreateDbContext();

                                        await using (userContext.ConfigureAwait(false))
                                        {
                                            var observedImage = await userContext.ObservedImages.SingleAsync(entity => entity.Id == seeded.Id, CancellationToken.None).ConfigureAwait(false);

                                            ObservedImageStates.Apply(observedImage, userReason).UpdatedAtUtc = _userChangeTime;

                                            await userContext.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
                                        }

                                        return CreateTagResult();
                                    });

            var logger = await SynchronizeAsync(database, dockerHubClient).ConfigureAwait(false);

            var (images, _) = await ReadStateAsync(database).ConfigureAwait(false);

            Assert.AreEqual(userReason, images[0].StateReason, "The state the user set must be kept");
            Assert.IsFalse(images[0].IsEnabled, "The image must stay not enabled");
            Assert.AreEqual(_userChangeTime, images[0].UpdatedAtUtc, "The run must not change the image");
            AssertCompletion(logger, "1 repositories, 0 synchronized images, 0 disabled images, 0 skipped repositories, and 1 repositories skipped as disabled or ignored");
        }
    }

    #endregion // Methods
}