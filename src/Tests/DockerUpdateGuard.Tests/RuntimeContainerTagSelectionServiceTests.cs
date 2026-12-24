using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Data.Repositories;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="RuntimeContainerTagSelectionService"/>; one context lives over several calls, as in a circuit
/// </summary>
[TestClass]
public class RuntimeContainerTagSelectionServiceTests
{
    #region Fields

    /// <summary>
    /// Time of the clock of the service
    /// </summary>
    private static readonly DateTimeOffset _now = new(2030, 01, 01, 00, 00, 00, TimeSpan.Zero);

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Test context
    /// </summary>
    public TestContext TestContext { get; set; } = null!;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Verify saving stores the trimmed tag and digest with the time of the clock
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC12")]
    public async Task RuntimeContainerTagSelectionServiceSaveStoresTrimmedPinAndTimeAsync()
    {
        var store = new PinViewStore();

        await store.SeedAsync(TestContext.CancellationToken,
                              new PinViewSeed
                              {
                                  PinTag = null
                              }).ConfigureAwait(false);

        var dbContext = store.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            await CreateService(dbContext).SaveSelectionAsync(store.DockerInstanceId, "container-a", " 16.4 ", " sha256:run ", TestContext.CancellationToken)
                                          .ConfigureAwait(false);

            var pin = await dbContext.RuntimeContainerTagSelections.AsNoTracking()
                                                                   .SingleAsync(TestContext.CancellationToken)
                                                                   .ConfigureAwait(false);

            Assert.AreEqual("16.4", pin.Tag, "The tag must be stored trimmed");
            Assert.AreEqual("sha256:run", pin.Digest, "The digest must be stored trimmed");
            Assert.AreEqual(_now, pin.SelectedAtUtc, "The pin time must come from the injected clock");
        }
    }

    /// <summary>
    /// Verify pinning the first tag again stores it although another context changed the pin in between
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC12")]
    public async Task RuntimeContainerTagSelectionServiceSaveReadsPinFreshAsync()
    {
        var store = new PinViewStore();

        await store.SeedAsync(TestContext.CancellationToken,
                              new PinViewSeed
                              {
                                  PinTag = null
                              }).ConfigureAwait(false);

        var dbContext = store.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var service = CreateService(dbContext);

            await service.SaveSelectionAsync(store.DockerInstanceId, "container-a", "16.3", "sha256:163", TestContext.CancellationToken).ConfigureAwait(false);
            await ChangePinTagAsync(store, "16.2").ConfigureAwait(false);
            await service.SaveSelectionAsync(store.DockerInstanceId, "container-a", "16.3", "sha256:163", TestContext.CancellationToken).ConfigureAwait(false);

            var pins = await store.ReadPinsAsync(TestContext.CancellationToken).ConfigureAwait(false);

            Assert.AreSequenceEqual(["container-a=16.3"], pins, "The pinned tag must be the one saved last");
        }
    }

    /// <summary>
    /// Verify a failed save is not repeated by the next save for another container
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC13")]
    public async Task RuntimeContainerTagSelectionServiceFailedSaveIsNotWrittenLaterAsync()
    {
        var store = new PinViewStore();
        var interceptor = new TagSelectionWriteFailingInterceptor();

        await store.SeedAsync(TestContext.CancellationToken,
                              new PinViewSeed
                              {
                                  PinTag = null
                              },
                              new PinViewSeed
                              {
                                  ContainerId = "container-b",
                                  PinTag = null
                              })
                   .ConfigureAwait(false);

        var dbContext = store.CreateDbContext(interceptor);

        await using (dbContext.ConfigureAwait(false))
        {
            var service = CreateService(dbContext);

            interceptor.IsArmed = true;

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.SaveSelectionAsync(store.DockerInstanceId, "container-a", "16.3", "sha256:163", TestContext.CancellationToken))
                        .ConfigureAwait(false);
            await service.SaveSelectionAsync(store.DockerInstanceId, "container-b", "16.3", "sha256:163", TestContext.CancellationToken).ConfigureAwait(false);

            var pins = await store.ReadPinsAsync(TestContext.CancellationToken).ConfigureAwait(false);

            Assert.AreSequenceEqual(["container-b=16.3"], pins, "Only the successful save may be stored");
        }
    }

    /// <summary>
    /// Verify a failed clear is not repeated by the next save for another container
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC13")]
    public async Task RuntimeContainerTagSelectionServiceFailedClearIsNotWrittenLaterAsync()
    {
        var store = new PinViewStore();
        var interceptor = new TagSelectionWriteFailingInterceptor();

        await store.SeedAsync(TestContext.CancellationToken,
                              new PinViewSeed(),
                              new PinViewSeed
                              {
                                  ContainerId = "container-b",
                                  PinTag = null
                              })
                   .ConfigureAwait(false);

        var dbContext = store.CreateDbContext(interceptor);

        await using (dbContext.ConfigureAwait(false))
        {
            var service = CreateService(dbContext);

            interceptor.IsArmed = true;

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.ClearSelectionAsync(store.DockerInstanceId, "container-a", TestContext.CancellationToken))
                        .ConfigureAwait(false);
            await service.SaveSelectionAsync(store.DockerInstanceId, "container-b", "16.3", "sha256:163", TestContext.CancellationToken).ConfigureAwait(false);

            var pins = await store.ReadPinsAsync(TestContext.CancellationToken).ConfigureAwait(false);

            Assert.AreSequenceEqual(["container-a=16.3", "container-b=16.3"], pins, "The pin whose clearing failed must stay");
        }
    }

    /// <summary>
    /// Verify clearing after a failed first save leaves the container without a pin
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC13")]
    public async Task RuntimeContainerTagSelectionServiceClearAfterFailedSaveLeavesNoPinAsync()
    {
        var store = new PinViewStore();
        var interceptor = new TagSelectionWriteFailingInterceptor();

        await store.SeedAsync(TestContext.CancellationToken,
                              new PinViewSeed
                              {
                                  PinTag = null
                              }).ConfigureAwait(false);

        var dbContext = store.CreateDbContext(interceptor);

        await using (dbContext.ConfigureAwait(false))
        {
            var service = CreateService(dbContext);

            interceptor.IsArmed = true;

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.SaveSelectionAsync(store.DockerInstanceId, "container-a", "16.3", "sha256:163", TestContext.CancellationToken))
                        .ConfigureAwait(false);
            await service.ClearSelectionAsync(store.DockerInstanceId, "container-a", TestContext.CancellationToken).ConfigureAwait(false);

            var pins = await store.ReadPinsAsync(TestContext.CancellationToken).ConfigureAwait(false);

            Assert.IsEmpty(pins, "Neither the failed save nor the clear may leave a pin");
        }
    }

    /// <summary>
    /// Verify clearing removes the pin of the container and no other
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC12")]
    public async Task RuntimeContainerTagSelectionServiceClearRemovesPinOfContainerAsync()
    {
        var store = new PinViewStore();

        await store.SeedAsync(TestContext.CancellationToken,
                              new PinViewSeed(),
                              new PinViewSeed
                              {
                                  ContainerId = "container-b"
                              })
                   .ConfigureAwait(false);

        var dbContext = store.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            await CreateService(dbContext).ClearSelectionAsync(store.DockerInstanceId, "container-a", TestContext.CancellationToken)
                                          .ConfigureAwait(false);

            var pins = await store.ReadPinsAsync(TestContext.CancellationToken).ConfigureAwait(false);

            Assert.AreSequenceEqual(["container-b=16.3"], pins, "Only the cleared container may lose its pin");
        }
    }

    /// <summary>
    /// Verify pinning a container without a snapshot fails and stores nothing
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC13")]
    public async Task RuntimeContainerTagSelectionServiceSaveUnknownContainerStoresNothingAsync()
    {
        var store = new PinViewStore();

        await store.SeedAsync(TestContext.CancellationToken,
                              new PinViewSeed
                              {
                                  PinTag = null
                              }).ConfigureAwait(false);

        var dbContext = store.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var service = CreateService(dbContext);

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.SaveSelectionAsync(store.DockerInstanceId, "unknown", "16.3", "sha256:163", TestContext.CancellationToken))
                        .ConfigureAwait(false);

            var pins = await store.ReadPinsAsync(TestContext.CancellationToken).ConfigureAwait(false);

            Assert.IsEmpty(pins, "No pin may be stored for a container that was never scanned");
        }
    }

    /// <summary>
    /// Verify pinning without a digest stores the tag on a relational database and reads back without a digest
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task RuntimeContainerTagSelectionServiceSaveWithoutDigestStoresPinAsync()
    {
        using (var database = new SqliteTestDatabase())
        {
            var dockerInstanceId = await SeedScannedContainerAsync(database, "container-a").ConfigureAwait(false);
            var dbContext = database.CreateSortableTimestampDbContext();

            await using (dbContext.ConfigureAwait(false))
            {
                await CreateService(dbContext).SaveSelectionAsync(dockerInstanceId, "container-a", "16.3", null, TestContext.CancellationToken)
                                              .ConfigureAwait(false);
            }

            var readContext = database.CreateSortableTimestampDbContext();

            await using (readContext.ConfigureAwait(false))
            {
                var pin = await readContext.RuntimeContainerTagSelections.AsNoTracking()
                                                                         .SingleAsync(TestContext.CancellationToken)
                                                                         .ConfigureAwait(false);

                Assert.AreEqual("16.3", pin.Tag, "The tag must be stored although the digest is unknown");
                Assert.IsNull(pin.Digest, "A pin without a digest must read back without one");
            }
        }
    }

    /// <summary>
    /// Verify the effective target of a confirmed pin is the recommended tag and digest
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC15")]
    public async Task RuntimeContainerTagSelectionServiceEffectiveTargetIsPinnedTagAndDigestAsync()
    {
        var target = await ReadTargetAsync(new PinViewSeed()).ConfigureAwait(false);

        Assert.IsNotNull(target, "A confirmed pin in P2 must have a target");
        Assert.AreEqual("16.3", target.Tag, "The target tag must be the recommended one");
        Assert.AreEqual("sha256:163", target.Digest, "The target digest must be the recommended one");
    }

    /// <summary>
    /// Verify there is no effective target outside P2
    /// </summary>
    /// <param name="scenario">Why there is no target</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC15")]
    [DataRow("P1")]
    [DataRow("P3")]
    [DataRow("P4")]
    [DataRow("P5")]
    [DataRow("other repository")]
    [DataRow("saved after the scan started")]
    [DataRow("evaluated without a pin")]
    [DataRow("no pin")]
    public async Task RuntimeContainerTagSelectionServiceEffectiveTargetIsNullOutsideP2Async(string scenario)
    {
        var target = await ReadTargetAsync(CreateSeedOutsideP2(scenario)).ConfigureAwait(false);

        Assert.IsNull(target, $"There must be no effective target: {scenario}");
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Create the service with a clock in 2030
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <returns>Service</returns>
    private static RuntimeContainerTagSelectionService CreateService(DockerUpdateGuardDbContext dbContext)
    {
        var clock = Substitute.For<TimeProvider>();

        clock.GetUtcNow().Returns(_now);

        return new RuntimeContainerTagSelectionService(dbContext, clock);
    }

    /// <summary>
    /// Create the stored state of a scenario without an effective target; each keeps a finding that recommends one
    /// </summary>
    /// <param name="scenario">Scenario</param>
    /// <returns>Seed</returns>
    private static PinViewSeed CreateSeedOutsideP2(string scenario)
    {
        return scenario switch
               {
                   "P1" => new PinViewSeed
                           {
                               Status = UpdateAssessmentStatus.UpToDate
                           },
                   "P3" => new PinViewSeed
                           {
                               Status = UpdateAssessmentStatus.ManualReviewRequired
                           },
                   "P4" => new PinViewSeed
                           {
                               Status = UpdateAssessmentStatus.ManualReviewRequired,
                               AvailableVersion = null
                           },
                   "P5" => new PinViewSeed
                           {
                               Status = UpdateAssessmentStatus.Failed
                           },
                   "other repository" => new PinViewSeed
                                         {
                                             PinRepository = "library/redis"
                                         },
                   "saved after the scan started" => new PinViewSeed
                                                     {
                                                         PinnedAfterScanStart = TimeSpan.FromHours(1)
                                                     },
                   "evaluated without a pin" => new PinViewSeed
                                                {
                                                    Message = "A newer tag is available"
                                                },
                   _ => new PinViewSeed
                        {
                            PinTag = null
                        },
               };
    }

    /// <summary>
    /// Store a Docker instance with the snapshot of one scanned container
    /// </summary>
    /// <param name="database">Database</param>
    /// <param name="containerId">Container identifier</param>
    /// <returns>Docker instance identifier</returns>
    private static async Task<Guid> SeedScannedContainerAsync(SqliteTestDatabase database, string containerId)
    {
        var dbContext = database.CreateSortableTimestampDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var dockerInstance = new DockerInstance
                                 {
                                     Name = "Production",
                                     EndpointUri = "https://docker.example.test",
                                     ConnectionKind = DockerConnectionKind.Https,
                                 };
            var imageVersion = await new ImageCatalogRepository(dbContext).GetOrCreateImageVersionAsync("docker.io",
                                                                                                        "library/postgres",
                                                                                                        "16.4",
                                                                                                        "sha256:run",
                                                                                                        cancellationToken: CancellationToken.None)
                                                                          .ConfigureAwait(false);

            dbContext.ContainerSnapshots.Add(new ContainerSnapshot
                                             {
                                                 DockerInstance = dockerInstance,
                                                 ImageVersionId = imageVersion.Id,
                                                 ContainerId = containerId,
                                                 Name = containerId,
                                                 Status = ContainerRuntimeStatus.Running,
                                                 IsRunning = true,
                                             });

            await dbContext.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);

            return dockerInstance.Id;
        }
    }

    /// <summary>
    /// Set the tag of the only pin through another context
    /// </summary>
    /// <param name="store">Database</param>
    /// <param name="tag">New tag</param>
    /// <returns>Task</returns>
    private static async Task ChangePinTagAsync(PinViewStore store, string tag)
    {
        var dbContext = store.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var pin = await dbContext.RuntimeContainerTagSelections.SingleAsync(CancellationToken.None).ConfigureAwait(false);

            pin.Tag = tag;

            await dbContext.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Store a container and read its effective update target
    /// </summary>
    /// <param name="seed">Stored state</param>
    /// <returns>Target</returns>
    private async Task<ContainerUpdateTargetData?> ReadTargetAsync(PinViewSeed seed)
    {
        var store = new PinViewStore();

        await store.SeedAsync(TestContext.CancellationToken, seed).ConfigureAwait(false);

        var dbContext = store.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            return await CreateService(dbContext).GetEffectiveTargetAsync(store.DockerInstanceId, seed.ContainerId, TestContext.CancellationToken)
                                                 .ConfigureAwait(false);
        }
    }

    #endregion // Static methods
}