using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="ObservedImageManagementService"/>
/// </summary>
[TestClass]
public class ObservedImageManagementServiceTests
{
    #region Constants

    /// <summary>
    /// Message of an action on an unknown image
    /// </summary>
    private const string UnknownImageMessage = "The observed image does not exist";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Timestamp of the seeded state
    /// </summary>
    private static readonly DateTimeOffset _before = new(2026, 1, 10, 8, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Time of the injected clock
    /// </summary>
    private static readonly DateTimeOffset _now = new(2026, 2, 20, 9, 30, 0, TimeSpan.Zero);

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Context for the tests
    /// </summary>
    public TestContext TestContext { get; set; }

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Create the service with a clock at the test time
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="orchestrator">Image scan orchestrator</param>
    /// <returns>Service</returns>
    private static ObservedImageManagementService CreateService(DockerUpdateGuardDbContext dbContext, IImageScanOrchestrator orchestrator)
    {
        var timeProvider = Substitute.For<TimeProvider>();

        timeProvider.GetUtcNow().Returns(_now);

        return new ObservedImageManagementService(dbContext, orchestrator, timeProvider);
    }

    /// <summary>
    /// Store an observed image in a state, with one active and one resolved update finding and a scan run
    /// </summary>
    /// <param name="database">Database</param>
    /// <param name="source">Registration source</param>
    /// <param name="stateReason">State reason</param>
    /// <returns>Identifier of the image</returns>
    private static async Task<Guid> SeedImageAsync(SqliteTestDatabase database, RegistrationSource source, ObservedImageStateReason stateReason)
    {
        var dbContext = database.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var imageVersion = new ImageVersion
                               {
                                   RegistryRepository = new RegistryRepository
                                                        {
                                                            Registry = "docker.io",
                                                            Repository = "company/api",
                                                        },
                                   Tag = "1.0.0",
                                   Digest = "sha256:api",
                               };
            var observedImage = ObservedImageStates.Apply(new ObservedImage
                                                          {
                                                              Name = "web",
                                                              CurrentImageVersion = imageVersion,
                                                              Source = source,
                                                              StateChangedAtUtc = _before,
                                                              UpdatedAtUtc = _before,
                                                          },
                                                          stateReason);
            var scanRun = new ScanRun
                          {
                              Type = ScanRunType.ObservedImage,
                              Status = ScanRunStatus.Succeeded,
                              ObservedImage = observedImage,
                          };

            dbContext.UpdateFindings.AddRange(CreateFinding(scanRun, observedImage, imageVersion, true),
                                              CreateFinding(scanRun, observedImage, imageVersion, false));

            await dbContext.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);

            return observedImage.Id;
        }
    }

    /// <summary>
    /// Create an update finding of the image
    /// </summary>
    /// <param name="scanRun">Scan run</param>
    /// <param name="observedImage">Observed image</param>
    /// <param name="imageVersion">Image version</param>
    /// <param name="isActive">Whether the finding is active</param>
    /// <returns>Finding</returns>
    private static UpdateFinding CreateFinding(ScanRun scanRun, ObservedImage observedImage, ImageVersion imageVersion, bool isActive)
    {
        return new UpdateFinding
               {
                   ScanRun = scanRun,
                   ObservedImage = observedImage,
                   SubjectImageVersion = imageVersion,
                   Type = UpdateFindingType.TagRecommendation,
                   Summary = isActive ? "active" : "resolved",
                   IsActive = isActive,
                   ResolvedAtUtc = isActive ? null : _before,
               };
    }

    /// <summary>
    /// Read the stored image
    /// </summary>
    /// <param name="database">Database</param>
    /// <param name="observedImageId">Image identifier</param>
    /// <returns>Stored image, or null when it was removed</returns>
    private static async Task<ObservedImage?> ReadImageAsync(SqliteTestDatabase database, Guid observedImageId)
    {
        var dbContext = database.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            return await dbContext.ObservedImages.AsNoTracking()
                                                 .SingleOrDefaultAsync(entity => entity.Id == observedImageId, CancellationToken.None)
                                                 .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Run one action on a seeded image
    /// </summary>
    /// <param name="database">Database</param>
    /// <param name="orchestrator">Image scan orchestrator</param>
    /// <param name="action">Action of the service</param>
    /// <returns>Task</returns>
    private static async Task ActAsync(SqliteTestDatabase database, IImageScanOrchestrator orchestrator, Func<ObservedImageManagementService, Task> action)
    {
        var dbContext = database.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            await action(CreateService(dbContext, orchestrator)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Assert the stored image keeps the seeded state and timestamps
    /// </summary>
    /// <param name="database">Database</param>
    /// <param name="observedImageId">Image identifier</param>
    /// <param name="stateReason">Seeded reason</param>
    /// <returns>Task</returns>
    private static async Task AssertUnchangedAsync(SqliteTestDatabase database, Guid observedImageId, ObservedImageStateReason stateReason)
    {
        var stored = await ReadImageAsync(database, observedImageId).ConfigureAwait(false);

        Assert.IsNotNull(stored, "The image must be kept");
        Assert.AreEqual(stateReason, stored.StateReason, "The reason must be unchanged");
        Assert.AreEqual(stateReason == ObservedImageStateReason.None, stored.IsEnabled, "The flag must be unchanged");
        Assert.AreEqual(_before, stored.StateChangedAtUtc, "The state change time must be unchanged");
        Assert.AreEqual(_before, stored.UpdatedAtUtc, "The update time must be unchanged");
    }

    /// <summary>
    /// Assert the image is stored in a state changed at the test time
    /// </summary>
    /// <param name="database">Database</param>
    /// <param name="observedImageId">Image identifier</param>
    /// <param name="stateReason">Expected reason</param>
    /// <returns>Task</returns>
    private static async Task AssertChangedAsync(SqliteTestDatabase database, Guid observedImageId, ObservedImageStateReason stateReason)
    {
        var stored = await ReadImageAsync(database, observedImageId).ConfigureAwait(false);

        Assert.IsNotNull(stored, "The image must be kept");
        Assert.AreEqual(stateReason, stored.StateReason, "The new reason must be saved");
        Assert.AreEqual(stateReason == ObservedImageStateReason.None, stored.IsEnabled, "The flag must follow the reason");
        Assert.AreEqual(_now, stored.StateChangedAtUtc, "The time of the injected clock must be saved");
    }

    /// <summary>
    /// Create an orchestrator that records the stored state at the time of the scan
    /// </summary>
    /// <param name="database">Database</param>
    /// <param name="observedImageId">Image identifier</param>
    /// <param name="statesAtScan">Receives the stored enabled flag of every scan</param>
    /// <returns>Orchestrator</returns>
    private static IImageScanOrchestrator CreateRecordingOrchestrator(SqliteTestDatabase database, Guid observedImageId, List<bool> statesAtScan)
    {
        var orchestrator = Substitute.For<IImageScanOrchestrator>();

        orchestrator.ScanAsync(observedImageId, ScanTriggerSource.Manual, Arg.Any<CancellationToken>())
                    .Returns(async _ =>
                             {
                                 var stored = await ReadImageAsync(database, observedImageId).ConfigureAwait(false);

                                 statesAtScan.Add(stored?.IsEnabled == true);
                             });

        return orchestrator;
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify disabling an enabled or missing image records that the user disabled it
    /// </summary>
    /// <param name="previousReason">Reason before</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow(ObservedImageStateReason.None)]
    [DataRow(ObservedImageStateReason.MissingFromAccount)]
    public async Task ObservedImageManagementServiceDisableSetsDisabledByUserAsync(ObservedImageStateReason previousReason)
    {
        using (var database = new SqliteTestDatabase())
        {
            var id = await SeedImageAsync(database, RegistrationSource.Discovery, previousReason).ConfigureAwait(false);

            await ActAsync(database, Substitute.For<IImageScanOrchestrator>(), service => service.DisableAsync(id, TestContext.CancellationToken)).ConfigureAwait(false);

            await AssertChangedAsync(database, id, ObservedImageStateReason.DisabledByUser).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify disabling a disabled or ignored image does nothing
    /// </summary>
    /// <param name="previousReason">Reason before</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow(ObservedImageStateReason.DisabledByUser)]
    [DataRow(ObservedImageStateReason.Ignored)]
    public async Task ObservedImageManagementServiceDisableInactiveImageChangesNothingAsync(ObservedImageStateReason previousReason)
    {
        using (var database = new SqliteTestDatabase())
        {
            var id = await SeedImageAsync(database, RegistrationSource.Discovery, previousReason).ConfigureAwait(false);

            await ActAsync(database, Substitute.For<IImageScanOrchestrator>(), service => service.DisableAsync(id, TestContext.CancellationToken)).ConfigureAwait(false);

            await AssertUnchangedAsync(database, id, previousReason).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify enabling a disabled or missing image saves it as enabled and then runs one manual scan
    /// </summary>
    /// <param name="previousReason">Reason before</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow(ObservedImageStateReason.DisabledByUser)]
    [DataRow(ObservedImageStateReason.MissingFromAccount)]
    public async Task ObservedImageManagementServiceEnableStartsManualScanAsync(ObservedImageStateReason previousReason)
    {
        using (var database = new SqliteTestDatabase())
        {
            var id = await SeedImageAsync(database, RegistrationSource.Discovery, previousReason).ConfigureAwait(false);
            var statesAtScan = new List<bool>();
            var orchestrator = CreateRecordingOrchestrator(database, id, statesAtScan);

            await ActAsync(database, orchestrator, service => service.EnableAsync(id, TestContext.CancellationToken)).ConfigureAwait(false);

            await AssertChangedAsync(database, id, ObservedImageStateReason.None).ConfigureAwait(false);
            Assert.AreSequenceEqual([true], statesAtScan, "Exactly one manual scan must run, after the enabled state is saved");
        }
    }

    /// <summary>
    /// Verify enabling an enabled image does nothing
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task ObservedImageManagementServiceEnableEnabledImageStartsNoScanAsync()
    {
        using (var database = new SqliteTestDatabase())
        {
            var id = await SeedImageAsync(database, RegistrationSource.Manual, ObservedImageStateReason.None).ConfigureAwait(false);
            var orchestrator = Substitute.For<IImageScanOrchestrator>();

            await ActAsync(database, orchestrator, service => service.EnableAsync(id, TestContext.CancellationToken)).ConfigureAwait(false);

            await AssertUnchangedAsync(database, id, ObservedImageStateReason.None).ConfigureAwait(false);
            Assert.IsEmpty(orchestrator.ReceivedCalls(), "An enabled image must not be scanned");
        }
    }

    /// <summary>
    /// Verify enabling an ignored image fails with a fixed message and leaves it ignored
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task ObservedImageManagementServiceEnableIgnoredImageFailsAsync()
    {
        using (var database = new SqliteTestDatabase())
        {
            var id = await SeedImageAsync(database, RegistrationSource.Discovery, ObservedImageStateReason.Ignored).ConfigureAwait(false);
            var orchestrator = Substitute.For<IImageScanOrchestrator>();

            var exception = await Assert.ThrowsExactlyAsync<ReportableException>(() => ActAsync(database, orchestrator, service => service.EnableAsync(id, TestContext.CancellationToken)),
                                                                                 "An ignored image must not be enabled")
                                        .ConfigureAwait(false);

            Assert.AreEqual("The image is ignored; restore it on the My Images page", exception.Message, "The message must tell where to restore");
            await AssertUnchangedAsync(database, id, ObservedImageStateReason.Ignored).ConfigureAwait(false);
            Assert.IsEmpty(orchestrator.ReceivedCalls(), "An ignored image must not be scanned");
        }
    }

    /// <summary>
    /// Verify deleting a manual image deactivates its active findings and removes the row in one save, keeping the scan run without the reference
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task ObservedImageManagementServiceDeleteManualImageRemovesRowAndDeactivatesFindingsAsync()
    {
        using (var database = new SqliteTestDatabase())
        {
            var id = await SeedImageAsync(database, RegistrationSource.Manual, ObservedImageStateReason.DisabledByUser).ConfigureAwait(false);
            var saveCount = 0;
            var dbContext = database.CreateDbContext();

            await using (dbContext.ConfigureAwait(false))
            {
                dbContext.SavingChanges += (_, _) => saveCount++;

                await CreateService(dbContext, Substitute.For<IImageScanOrchestrator>()).DeleteAsync(id, TestContext.CancellationToken)
                                                                                        .ConfigureAwait(false);
            }

            var verification = database.CreateDbContext();

            await using (verification.ConfigureAwait(false))
            {
                var findings = await verification.UpdateFindings.AsNoTracking().ToListAsync(TestContext.CancellationToken).ConfigureAwait(false);
                var active = findings.Single(entity => entity.Summary == "active");
                var resolved = findings.Single(entity => entity.Summary == "resolved");
                var scanRun = await verification.ScanRuns.AsNoTracking().SingleAsync(TestContext.CancellationToken).ConfigureAwait(false);

                Assert.IsNull(await ReadImageAsync(database, id).ConfigureAwait(false), "The row of a manual image must be removed");
                Assert.AreEqual(1, saveCount, "The findings and the row must change in one save");
                Assert.IsFalse(active.IsActive, "The active finding must be deactivated");
                Assert.AreEqual(_now, active.ResolvedAtUtc, "The deactivated finding must carry the resolution time");
                Assert.AreEqual(_before, resolved.ResolvedAtUtc, "An already resolved finding must keep its time");
                Assert.IsNull(scanRun.ObservedImageId, "The scan run must stay without the reference");
            }
        }
    }

    /// <summary>
    /// Verify deleting an unknown image does nothing
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task ObservedImageManagementServiceDeleteUnknownImageIsNoOpAsync()
    {
        using (var database = new SqliteTestDatabase())
        {
            var id = await SeedImageAsync(database, RegistrationSource.Manual, ObservedImageStateReason.None).ConfigureAwait(false);

            await ActAsync(database, Substitute.For<IImageScanOrchestrator>(), service => service.DeleteAsync(Guid.NewGuid(), TestContext.CancellationToken)).ConfigureAwait(false);

            await AssertUnchangedAsync(database, id, ObservedImageStateReason.None).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify deleting a discovered image ignores it and keeps the row and its history
    /// </summary>
    /// <param name="previousReason">Reason before</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow(ObservedImageStateReason.None)]
    [DataRow(ObservedImageStateReason.DisabledByUser)]
    [DataRow(ObservedImageStateReason.MissingFromAccount)]
    public async Task ObservedImageManagementServiceDeleteDiscoveredImageMarksIgnoredAsync(ObservedImageStateReason previousReason)
    {
        using (var database = new SqliteTestDatabase())
        {
            var id = await SeedImageAsync(database, RegistrationSource.Discovery, previousReason).ConfigureAwait(false);

            await ActAsync(database, Substitute.For<IImageScanOrchestrator>(), service => service.DeleteAsync(id, TestContext.CancellationToken)).ConfigureAwait(false);

            await AssertChangedAsync(database, id, ObservedImageStateReason.Ignored).ConfigureAwait(false);

            var verification = database.CreateDbContext();

            await using (verification.ConfigureAwait(false))
            {
                var activeCount = await verification.UpdateFindings.CountAsync(entity => entity.ObservedImageId == id && entity.IsActive, TestContext.CancellationToken).ConfigureAwait(false);
                var scanRunCount = await verification.ScanRuns.CountAsync(entity => entity.ObservedImageId == id, TestContext.CancellationToken).ConfigureAwait(false);

                Assert.AreEqual(1, activeCount, "The findings of an ignored image must be kept");
                Assert.AreEqual(1, scanRunCount, "The scan history of an ignored image must be kept");
            }
        }
    }

    /// <summary>
    /// Verify deleting an ignored image does nothing
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task ObservedImageManagementServiceDeleteIgnoredImageChangesNothingAsync()
    {
        using (var database = new SqliteTestDatabase())
        {
            var id = await SeedImageAsync(database, RegistrationSource.Discovery, ObservedImageStateReason.Ignored).ConfigureAwait(false);

            await ActAsync(database, Substitute.For<IImageScanOrchestrator>(), service => service.DeleteAsync(id, TestContext.CancellationToken)).ConfigureAwait(false);

            await AssertUnchangedAsync(database, id, ObservedImageStateReason.Ignored).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify restoring an ignored image saves it as enabled and then runs one manual scan
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task ObservedImageManagementServiceRestoreIgnoredImageStartsManualScanAsync()
    {
        using (var database = new SqliteTestDatabase())
        {
            var id = await SeedImageAsync(database, RegistrationSource.Discovery, ObservedImageStateReason.Ignored).ConfigureAwait(false);
            var statesAtScan = new List<bool>();
            var orchestrator = CreateRecordingOrchestrator(database, id, statesAtScan);

            await ActAsync(database, orchestrator, service => service.RestoreAsync(id, TestContext.CancellationToken)).ConfigureAwait(false);

            await AssertChangedAsync(database, id, ObservedImageStateReason.None).ConfigureAwait(false);
            Assert.AreSequenceEqual([true], statesAtScan, "Exactly one manual scan must run, after the enabled state is saved");
        }
    }

    /// <summary>
    /// Verify restoring an image that is not ignored does nothing
    /// </summary>
    /// <param name="previousReason">Reason before</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow(ObservedImageStateReason.None)]
    [DataRow(ObservedImageStateReason.DisabledByUser)]
    [DataRow(ObservedImageStateReason.MissingFromAccount)]
    public async Task ObservedImageManagementServiceRestoreDisabledImageChangesNothingAsync(ObservedImageStateReason previousReason)
    {
        using (var database = new SqliteTestDatabase())
        {
            var id = await SeedImageAsync(database, RegistrationSource.Discovery, previousReason).ConfigureAwait(false);
            var orchestrator = Substitute.For<IImageScanOrchestrator>();

            await ActAsync(database, orchestrator, service => service.RestoreAsync(id, TestContext.CancellationToken)).ConfigureAwait(false);

            await AssertUnchangedAsync(database, id, previousReason).ConfigureAwait(false);
            Assert.IsEmpty(orchestrator.ReceivedCalls(), "No scan may run");
        }
    }

    /// <summary>
    /// Verify disabling, enabling and restoring an unknown image fail with a fixed message
    /// </summary>
    /// <param name="actionName">Name of the service method</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow(nameof(IObservedImageManagementService.DisableAsync))]
    [DataRow(nameof(IObservedImageManagementService.EnableAsync))]
    [DataRow(nameof(IObservedImageManagementService.RestoreAsync))]
    public async Task ObservedImageManagementServiceUnknownImageFailsAsync(string actionName)
    {
        using (var database = new SqliteTestDatabase())
        {
            var actions = new Dictionary<string, Func<ObservedImageManagementService, Task>>
                          {
                              [nameof(IObservedImageManagementService.DisableAsync)] = service => service.DisableAsync(Guid.NewGuid(), TestContext.CancellationToken),
                              [nameof(IObservedImageManagementService.EnableAsync)] = service => service.EnableAsync(Guid.NewGuid(), TestContext.CancellationToken),
                              [nameof(IObservedImageManagementService.RestoreAsync)] = service => service.RestoreAsync(Guid.NewGuid(), TestContext.CancellationToken),
                          };

            var exception = await Assert.ThrowsExactlyAsync<ReportableException>(() => ActAsync(database, Substitute.For<IImageScanOrchestrator>(), actions[actionName]),
                                                                                 "An unknown identifier must fail")
                                        .ConfigureAwait(false);

            Assert.AreEqual(UnknownImageMessage, exception.Message, "The message must be the fixed one");
        }
    }

    #endregion // Methods
}