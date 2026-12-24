using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the runtime scans of pinned containers
/// </summary>
[TestClass]
public class RuntimeContainerScanOrchestratorPinTests
{
    #region Constants

    /// <summary>
    /// Identifier of the database container
    /// </summary>
    private const string Database = "c-1";

    /// <summary>
    /// Message of a failing registry
    /// </summary>
    private const string RegistryFailure = "The registry is temporarily unavailable";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Context for the tests
    /// </summary>
    public TestContext TestContext { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Verify pinning the running tag ends the update finding and leaves no available version
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task RuntimeContainerScanOrchestratorPinnedRunningTagCreatesNoFindingAsync()
    {
        using (var harness = new PinScanHarness())
        {
            var container = PinScanHarness.CreateContainer(Database, "db");

            await harness.ScanAsync(TestContext.CancellationToken, container);
            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.4", "sha256:run", TestContext.CancellationToken);

            await harness.ScanAsync(TestContext.CancellationToken, container);

            var snapshot = await harness.ReadSnapshotAsync(Database, TestContext.CancellationToken);
            var findings = await harness.ReadFindingsAsync(Database, TestContext.CancellationToken);

            Assert.AreEqual(UpdateAssessmentStatus.UpToDate, snapshot.UpdateAssessmentStatus, "Running the pinned tag is up to date");
            Assert.AreEqual("Pinned: Running the pinned tag '16.4'", snapshot.UpdateAssessmentMessage, "The message must say the pinned tag runs");
            Assert.IsNull(snapshot.AvailableUpdateVersionTag, "No update version exists while the pinned tag runs");
            Assert.IsEmpty(findings, "The earlier update finding must end");
        }
    }

    /// <summary>
    /// Verify pinning a moved tag again ends the review with the next scan
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task RuntimeContainerScanOrchestratorMovedPinConfirmedEndsReviewAsync()
    {
        using (var harness = new PinScanHarness())
        {
            var container = PinScanHarness.CreateContainer(Database, "db");

            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.3", "sha256:old", TestContext.CancellationToken);
            await harness.ScanAsync(TestContext.CancellationToken, container);

            var moved = await harness.ReadSnapshotAsync(Database, TestContext.CancellationToken);
            var movedFindings = await harness.ReadFindingsAsync(Database, TestContext.CancellationToken);

            await harness.ChangePinsAsync("16.3", "sha256:163", TestContext.CancellationToken);
            await harness.ScanAsync(TestContext.CancellationToken, container);

            var confirmed = await harness.ReadSnapshotAsync(Database, TestContext.CancellationToken);
            var confirmedFindings = await harness.ReadFindingsAsync(Database, TestContext.CancellationToken);

            Assert.AreEqual(UpdateAssessmentStatus.ManualReviewRequired, moved.UpdateAssessmentStatus, "A moved tag needs a review");
            Assert.AreEqual(UpdateFindingType.TagRecommendation, movedFindings.Single().Type, "A review is a tag recommendation");
            Assert.AreEqual(UpdateAssessmentStatus.UpdateAvailable, confirmed.UpdateAssessmentStatus, "Pinning again confirms the new digest");
            Assert.AreEqual(UpdateFindingType.RuntimeImageUpdate, confirmedFindings.Single().Type, "A confirmed pin is a runtime image update");
        }
    }

    /// <summary>
    /// Verify a deleted pinned tag asks for a review and keeps the pin, also while its pinned digest runs
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [TestCategory("AC7")]
    public async Task RuntimeContainerScanOrchestratorMissingPinnedTagKeepsPinAsync()
    {
        using (var harness = new PinScanHarness())
        {
            harness.TagResults.Remove($"{PinScanHarness.Postgres}:16.3");

            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.3", "sha256:run", TestContext.CancellationToken);

            await harness.ScanAsync(TestContext.CancellationToken, PinScanHarness.CreateContainer(Database, "db"));

            var snapshot = await harness.ReadSnapshotAsync(Database, TestContext.CancellationToken);
            var finding = (await harness.ReadFindingsAsync(Database, TestContext.CancellationToken)).Single();
            var pin = (await harness.ReadPinsAsync(TestContext.CancellationToken)).Single();

            Assert.AreEqual(UpdateAssessmentStatus.ManualReviewRequired, snapshot.UpdateAssessmentStatus, "A deleted tag needs a review");
            Assert.AreEqual(UpdateFindingType.TagRecommendation, finding.Type, "A review is a tag recommendation");
            Assert.IsNull(finding.RecommendedImageVersionId, "A deleted tag cannot be recommended");
            Assert.AreEqual("16.3", pin.Tag, "The scan must keep the pinned tag");
            Assert.AreEqual("sha256:run", pin.Digest, "The scan must keep the pinned digest");
            Assert.AreEqual(PinTestData.PinnedAtUtc, pin.SelectedAtUtc, "The scan must keep the pin date");
        }
    }

    /// <summary>
    /// Verify a failed lookup of the pinned tag fails the snapshot and keeps the earlier findings
    /// </summary>
    /// <param name="status">Status of the lookup</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow(ExternalOperationStatus.Failed)]
    [DataRow(ExternalOperationStatus.Unsupported)]
    [DataRow(ExternalOperationStatus.NotConfigured)]
    [DataRow(ExternalOperationStatus.Unknown)]
    public async Task RuntimeContainerScanOrchestratorPinnedTagLookupFailureKeepsFindingsActiveAsync(ExternalOperationStatus status)
    {
        using (var harness = new PinScanHarness())
        {
            var container = PinScanHarness.CreateContainer(Database, "db");

            await harness.ScanAsync(TestContext.CancellationToken, container);

            var earlierFinding = (await harness.ReadFindingsAsync(Database, TestContext.CancellationToken)).Single();

            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.3", "sha256:163", TestContext.CancellationToken);
            harness.TagResults[$"{PinScanHarness.Postgres}:16.3"] = PinScanHarness.CreateFailure<DockerHub.DockerHubTagData>(status, RegistryFailure);

            await harness.ScanAsync(TestContext.CancellationToken, container);

            var snapshot = await harness.ReadSnapshotAsync(Database, TestContext.CancellationToken);
            var finding = (await harness.ReadFindingsAsync(Database, TestContext.CancellationToken)).Single();
            var scanRun = await harness.ReadScanRunAsync(TestContext.CancellationToken);

            Assert.AreEqual(UpdateAssessmentStatus.Failed, snapshot.UpdateAssessmentStatus, "A failed lookup fails the snapshot");
            Assert.AreEqual($"Pinned: {RegistryFailure}", snapshot.UpdateAssessmentMessage, "The message must name the pinned lookup");
            Assert.AreEqual(earlierFinding.Id, finding.Id, "The earlier finding must stay active");
            Assert.AreEqual(snapshot.Id, finding.ContainerSnapshotId, "The kept finding must move to the new snapshot");
            Assert.AreEqual(ScanRunStatus.Partial, scanRun.Status, "A failed lookup makes the run partial");
            Assert.Contains($"Pinned: {RegistryFailure}", scanRun.ErrorMessage!, "The run must carry the message");
        }
    }

    /// <summary>
    /// Verify a tag listing that does not succeed keeps today's outcome and looks no pinned tag up
    /// </summary>
    /// <param name="status">Status of the listing</param>
    /// <param name="expected">Expected assessment status</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow(ExternalOperationStatus.Failed, UpdateAssessmentStatus.Failed)]
    [DataRow(ExternalOperationStatus.NotFound, UpdateAssessmentStatus.NoTagData)]
    [DataRow(ExternalOperationStatus.Unsupported, UpdateAssessmentStatus.Unsupported)]
    public async Task RuntimeContainerScanOrchestratorPinnedListingFailureKeepsTodaysOutcomeAsync(ExternalOperationStatus status, UpdateAssessmentStatus expected)
    {
        using (var harness = new PinScanHarness())
        {
            harness.Listings[PinScanHarness.Postgres] = PinScanHarness.CreateFailure<IReadOnlyList<DockerHub.DockerHubTagData>>(status, RegistryFailure);

            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.3", "sha256:163", TestContext.CancellationToken);
            await harness.SeedPinAsync("cache-1", PinScanHarness.Redis, "6.0", "sha256:redis60", TestContext.CancellationToken);

            await harness.ScanAsync(TestContext.CancellationToken,
                                    PinScanHarness.CreateContainer(Database, "db"),
                                    CreateCache("cache-1"));

            var snapshot = await harness.ReadSnapshotAsync(Database, TestContext.CancellationToken);
            var cache = await harness.ReadSnapshotAsync("cache-1", TestContext.CancellationToken);

            Assert.AreEqual(expected, snapshot.UpdateAssessmentStatus, "The listing's outcome must stay as without a pin");
            Assert.AreEqual(RegistryFailure, snapshot.UpdateAssessmentMessage, "The listing's message must carry no prefix");
            Assert.DoesNotContain($"{PinScanHarness.Postgres}:16.3|linux|arm64", harness.Lookups, "No pinned lookup follows a failed listing");
            Assert.StartsWith("Pinned: ", cache.UpdateAssessmentMessage!, "A repository that lists its tags still applies its pin");
        }
    }

    /// <summary>
    /// Verify the candidates of a pinned finding store their own reasons, the pinned target first and alone recommended
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task RuntimeContainerScanOrchestratorPinnedFindingStoresReasonPerCandidateAsync()
    {
        using (var harness = new PinScanHarness())
        {
            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.3", "sha256:163", TestContext.CancellationToken);

            await harness.ScanAsync(TestContext.CancellationToken, PinScanHarness.CreateContainer(Database, "db"));

            var finding = (await harness.ReadFindingsAsync(Database, TestContext.CancellationToken)).Single();
            var candidates = finding.TagCandidates.OrderBy(candidate => candidate.Rank).ToList();

            Assert.AreEqual(UpdateFindingType.RuntimeImageUpdate, finding.Type, "A pinned update is a runtime image update");
            Assert.AreSequenceEqual(["16.3", "16.5"],
                                    [.. candidates.Select(candidate => candidate.Tag)],
                                    "The pinned target must come first");
            Assert.AreSequenceEqual([true, false],
                                    [.. candidates.Select(candidate => candidate.IsRecommended)],
                                    "Only the pinned target is recommended");
            Assert.AreSequenceEqual(["Pinned tag '16.3' is the update target", "Newer tag '16.5' is available"],
                                    [.. candidates.Select(candidate => candidate.Reason)],
                                    "Every candidate must store its own reason");
        }
    }

    /// <summary>
    /// Verify a pinned target without any digest is the recommendation but no candidate
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task RuntimeContainerScanOrchestratorPinnedTargetWithoutDigestStoresNoCandidateAsync()
    {
        using (var harness = new PinScanHarness())
        {
            harness.SetTag(PinScanHarness.Postgres, "16.3", null);

            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.3", string.Empty, TestContext.CancellationToken);

            await harness.ScanAsync(TestContext.CancellationToken, PinScanHarness.CreateContainer(Database, "db"));

            var finding = (await harness.ReadFindingsAsync(Database, TestContext.CancellationToken)).Single();

            Assert.AreEqual("16.3", finding.RecommendedImageVersion?.Tag, "The pinned tag stays the recommendation");
            Assert.AreSequenceEqual(["16.5"],
                                    [.. finding.TagCandidates.Select(candidate => candidate.Tag)],
                                    "A target without a digest is no candidate");
        }
    }

    /// <summary>
    /// Verify the available update version is the resolved version of the pinned tag, or the pinned tag itself
    /// </summary>
    /// <param name="pinnedTag">Pinned tag</param>
    /// <param name="registryDigest">Registry digest of the pinned tag</param>
    /// <param name="storedDigest">Pinned digest</param>
    /// <param name="expected">Expected available version</param>
    /// <param name="expectedStatus">Expected status</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    [DataRow("16.3.1", "sha256:s", "sha256:s", "16.3.1", UpdateAssessmentStatus.UpdateAvailable)]
    [DataRow("16.3.1", "sha256:s", "sha256:old", "16.3.1", UpdateAssessmentStatus.ManualReviewRequired)]
    [DataRow("stable", "sha256:170", "sha256:170", "17.0.0", UpdateAssessmentStatus.UpdateAvailable)]
    [DataRow("stable", "sha256:170", "sha256:old", "17.0.0", UpdateAssessmentStatus.ManualReviewRequired)]
    [DataRow("16.3", "sha256:163", "sha256:163", "16.3", UpdateAssessmentStatus.UpdateAvailable)]
    [DataRow("16.3", "sha256:163", "sha256:old", "16.3", UpdateAssessmentStatus.ManualReviewRequired)]
    public async Task RuntimeContainerScanOrchestratorPinnedAvailableVersionIsResolvedOrPinnedTagAsync(string pinnedTag,
                                                                                                       string registryDigest,
                                                                                                       string storedDigest,
                                                                                                       string expected,
                                                                                                       UpdateAssessmentStatus expectedStatus)
    {
        using (var harness = new PinScanHarness())
        {
            harness.Listings[PinScanHarness.Postgres] = ExternalOperationResult.Succeeded<IReadOnlyList<DockerHub.DockerHubTagData>>([
                                                                                                                                         PinTestData.CreateTag("16.4", "sha256:run"),
                                                                                                                                         PinTestData.CreateTag("17.0.0", "sha256:170", 3),
                                                                                                                                     ]);
            harness.SetTag(PinScanHarness.Postgres, pinnedTag, registryDigest);

            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, pinnedTag, storedDigest, TestContext.CancellationToken);

            await harness.ScanAsync(TestContext.CancellationToken, PinScanHarness.CreateContainer(Database, "db"));

            var snapshot = await harness.ReadSnapshotAsync(Database, TestContext.CancellationToken);

            Assert.AreEqual(expectedStatus, snapshot.UpdateAssessmentStatus, "The arrangement must yield the pin rule");
            Assert.AreEqual(expected, snapshot.AvailableUpdateVersionTag, "The pinned tag's version must be shown");
        }
    }

    /// <summary>
    /// Verify the assessment message of every pin rule starts with the prefix
    /// </summary>
    /// <param name="pinnedTag">Pinned tag</param>
    /// <param name="storedDigest">Pinned digest</param>
    /// <param name="lookupStatus">Status of the pinned lookup</param>
    /// <param name="expected">Expected message</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    [DataRow("16.4", "sha256:run", ExternalOperationStatus.Succeeded, "Pinned: Running the pinned tag '16.4'")]
    [DataRow("16.3", "sha256:163", ExternalOperationStatus.Succeeded, "Pinned: Pinned tag '16.3' is the update target Pinned by the user on 2026-03-04. This is a downgrade from '16.4'")]
    [DataRow("16.3", "sha256:old", ExternalOperationStatus.Succeeded, "Pinned: Pinned tag '16.3' now points to a different digest The pinned digest was 'sha256:old', the registry now reports 'sha256:163'. Pin the tag again to confirm the new digest")]
    [DataRow("16.3", "sha256:163", ExternalOperationStatus.NotFound, "Pinned: Pinned tag '16.3' is no longer available in the registry Clear or change the pin")]
    [DataRow("16.3", "sha256:163", ExternalOperationStatus.Failed, "Pinned: " + RegistryFailure)]
    public async Task RuntimeContainerScanOrchestratorPinnedMessageStartsWithPrefixAsync(string pinnedTag,
                                                                                         string storedDigest,
                                                                                         ExternalOperationStatus lookupStatus,
                                                                                         string expected)
    {
        using (var harness = new PinScanHarness())
        {
            harness.TagResults[$"{PinScanHarness.Postgres}:{pinnedTag}"] = lookupStatus == ExternalOperationStatus.Succeeded
                                                                               ? harness.TagResults[$"{PinScanHarness.Postgres}:{pinnedTag}"]
                                                                               : PinScanHarness.CreateFailure<DockerHub.DockerHubTagData>(lookupStatus, RegistryFailure);

            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, pinnedTag, storedDigest, TestContext.CancellationToken);

            await harness.ScanAsync(TestContext.CancellationToken, PinScanHarness.CreateContainer(Database, "db"));

            var snapshot = await harness.ReadSnapshotAsync(Database, TestContext.CancellationToken);

            Assert.AreEqual(expected, snapshot.UpdateAssessmentMessage, "The message must carry the prefix and the rule's texts");
        }
    }

    /// <summary>
    /// Verify a pin of another repository is ignored and kept
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task RuntimeContainerScanOrchestratorPinForOtherRepositoryIsIgnoredAsync()
    {
        using (var harness = new PinScanHarness())
        {
            await harness.SeedPinAsync(Database, PinScanHarness.Redis, "6.0", "sha256:redis60", TestContext.CancellationToken);
            await harness.SeedPinAsync("cache-1", PinScanHarness.Redis, "6.0", "sha256:redis60", TestContext.CancellationToken);

            await harness.ScanAsync(TestContext.CancellationToken,
                                    PinScanHarness.CreateContainer(Database, "db"),
                                    CreateCache("cache-1"));

            var snapshot = await harness.ReadSnapshotAsync(Database, TestContext.CancellationToken);
            var finding = (await harness.ReadFindingsAsync(Database, TestContext.CancellationToken)).Single();
            var cache = await harness.ReadSnapshotAsync("cache-1", TestContext.CancellationToken);
            var pins = await harness.ReadPinsAsync(TestContext.CancellationToken);

            Assert.AreEqual(UpdateAssessmentStatus.UpdateAvailable, snapshot.UpdateAssessmentStatus, "The normal evaluation must apply");
            Assert.AreEqual("16.5", finding.RecommendedImageVersion?.Tag, "The normal recommendation must stay");
            Assert.DoesNotContain("Pinned", snapshot.UpdateAssessmentMessage!, "A pin of another repository does not apply");
            Assert.DoesNotContain($"{PinScanHarness.Postgres}:6.0|linux|arm64", harness.Lookups, "A foreign pin causes no lookup");
            Assert.StartsWith("Pinned: ", cache.UpdateAssessmentMessage!, "The pin applies to a container of its repository");
            Assert.HasCount(2, pins, "The pin of another repository must be kept");
        }
    }

    /// <summary>
    /// Verify clearing a pin restores the normal evaluation with the next scan
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task RuntimeContainerScanOrchestratorClearedPinRestoresNormalEvaluationAsync()
    {
        using (var harness = new PinScanHarness())
        {
            var container = PinScanHarness.CreateContainer(Database, "db");

            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.3", "sha256:163", TestContext.CancellationToken);
            await harness.ScanAsync(TestContext.CancellationToken, container);

            var pinned = await harness.ReadSnapshotAsync(Database, TestContext.CancellationToken);

            await harness.ClearPinAsync(Database, TestContext.CancellationToken);
            await harness.ScanAsync(TestContext.CancellationToken, container);

            var snapshot = await harness.ReadSnapshotAsync(Database, TestContext.CancellationToken);
            var finding = (await harness.ReadFindingsAsync(Database, TestContext.CancellationToken)).Single();

            Assert.StartsWith("Pinned: ", pinned.UpdateAssessmentMessage!, "The arrangement needs a pinned scan");
            Assert.DoesNotContain("Pinned", snapshot.UpdateAssessmentMessage!, "A cleared pin no longer applies");
            Assert.AreEqual("16.5", finding.RecommendedImageVersion?.Tag, "The normal recommendation must return");
        }
    }

    /// <summary>
    /// Verify a cleared pin is not restored by later scans or replacements although an older container still holds one
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task RuntimeContainerScanOrchestratorClearedPinStaysClearedAcrossReplacementAsync()
    {
        using (var harness = new PinScanHarness())
        {
            var older = PinScanHarness.CreateContainer("c-older", "db");
            var current = PinScanHarness.CreateContainer(Database, "db");

            await harness.SeedPinAsync("c-older", PinScanHarness.Postgres, "16.2", "sha256:162", TestContext.CancellationToken);
            await harness.ScanAsync(TestContext.CancellationToken, older);
            await harness.ScanAsync(TestContext.CancellationToken, older, current);
            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.3", "sha256:163", TestContext.CancellationToken);
            await harness.ScanAsync(TestContext.CancellationToken, current);

            var pinned = await harness.ReadSnapshotAsync(Database, TestContext.CancellationToken);

            await harness.ClearPinAsync(Database, TestContext.CancellationToken);
            await harness.ScanAsync(TestContext.CancellationToken, current);
            await harness.ScanAsync(TestContext.CancellationToken, PinScanHarness.CreateContainer("c-2", "db"));

            var replacement = await harness.ReadSnapshotAsync("c-2", TestContext.CancellationToken);
            var pins = await harness.ReadPinsAsync(TestContext.CancellationToken);

            Assert.StartsWith("Pinned: ", pinned.UpdateAssessmentMessage!, "The arrangement needs a pinned scan");
            Assert.DoesNotContain("Pinned", replacement.UpdateAssessmentMessage!, "A cleared pin must stay cleared");
            Assert.AreEqual("c-older", pins.Single().ContainerId, "The older pin must not move");
        }
    }

    /// <summary>
    /// Verify the pins of an instance are read with one query
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task RuntimeContainerScanOrchestratorPinsAreReadWithOneQueryAsync()
    {
        using (var harness = new PinScanHarness())
        {
            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.3", "sha256:163", TestContext.CancellationToken);
            await harness.SeedPinAsync("cache-1", PinScanHarness.Redis, "6.0", "sha256:redis60", TestContext.CancellationToken);

            await harness.ScanAsync(TestContext.CancellationToken,
                                    PinScanHarness.CreateContainer(Database, "db"),
                                    PinScanHarness.CreateContainer("c-2", "db-b"),
                                    CreateCache("cache-1"));

            Assert.AreEqual(1, harness.Interceptor.ReadCount, "One query must load the pins of the whole instance");
        }
    }

    /// <summary>
    /// Verify every pinned container sends one additional lookup for its platform
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task RuntimeContainerScanOrchestratorPinnedContainerLooksUpPinnedTagAsync()
    {
        using (var harness = new PinScanHarness())
        {
            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.3", "sha256:163", TestContext.CancellationToken);
            await harness.SeedPinAsync("c-2", PinScanHarness.Postgres, "16.2", "sha256:162", TestContext.CancellationToken);

            await harness.ScanAsync(TestContext.CancellationToken,
                                    PinScanHarness.CreateContainer(Database, "db"),
                                    PinScanHarness.CreateContainer("c-2", "db-b"));

            Assert.AreSequenceEqual([
                                        $"{PinScanHarness.Postgres}:16.2|linux|arm64",
                                        $"{PinScanHarness.Postgres}:16.3|linux|arm64",
                                        $"{PinScanHarness.Postgres}:16.4|linux|arm64",
                                        $"{PinScanHarness.Postgres}:16.4|linux|arm64",
                                    ],
                                    [.. harness.Lookups.Order(StringComparer.Ordinal)],
                                    "Each pinned container adds one lookup of its pinned tag for its platform");
        }
    }

    /// <summary>
    /// Verify a pin on the running tag reuses the lookup of the running tag
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task RuntimeContainerScanOrchestratorPinOnRunningTagSendsNoExtraLookupAsync()
    {
        using (var harness = new PinScanHarness())
        {
            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.4", "sha256:run", TestContext.CancellationToken);

            await harness.ScanAsync(TestContext.CancellationToken, PinScanHarness.CreateContainer(Database, "db"));

            var snapshot = await harness.ReadSnapshotAsync(Database, TestContext.CancellationToken);

            Assert.StartsWith("Pinned: ", snapshot.UpdateAssessmentMessage!, "The pin must apply");
            Assert.HasCount(1, harness.Lookups, "The running tag's lookup must be reused");
        }
    }

    /// <summary>
    /// Verify the pin applies when the lookup of the running tag does not succeed
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task RuntimeContainerScanOrchestratorPinnedContainerWithoutRunningTagDataAppliesPinAsync()
    {
        using (var harness = new PinScanHarness())
        {
            harness.TagResults.Remove($"{PinScanHarness.Postgres}:16.4");

            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.3", "sha256:163", TestContext.CancellationToken);

            await harness.ScanAsync(TestContext.CancellationToken, PinScanHarness.CreateContainer(Database, "db"));

            var snapshot = await harness.ReadSnapshotAsync(Database, TestContext.CancellationToken);

            Assert.AreEqual(UpdateAssessmentStatus.UpdateAvailable, snapshot.UpdateAssessmentStatus, "The pinned tag stays the target without the running tag's data");
            Assert.AreEqual("16.3", snapshot.AvailableUpdateVersionTag, "The pinned tag is the available version");
        }
    }

    /// <summary>
    /// Verify the pinned tag is looked up without a platform when the running image cannot be inspected
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task RuntimeContainerScanOrchestratorPinnedLookupWithoutInspectDataSendsNoPlatformAsync()
    {
        using (var harness = new PinScanHarness())
        {
            harness.Inspection = ExternalOperationResult.NotFound<Docker.DockerImageInspectData>("No such image");

            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.3", "sha256:163", TestContext.CancellationToken);

            await harness.ScanAsync(TestContext.CancellationToken, PinScanHarness.CreateContainer(Database, "db"));

            Assert.Contains($"{PinScanHarness.Postgres}:16.3||", harness.Lookups, "Without inspect data the pinned lookup names no platform");
        }
    }

    /// <summary>
    /// Verify a failed pinned lookup without a message names the image that could not be evaluated
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task RuntimeContainerScanOrchestratorPinnedTagLookupFailureWithoutMessageNamesImageAsync()
    {
        using (var harness = new PinScanHarness())
        {
            harness.TagResults[$"{PinScanHarness.Postgres}:16.3"] = ExternalOperationResult.Failed<DockerHub.DockerHubTagData>(null!);

            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.3", "sha256:163", TestContext.CancellationToken);

            await harness.ScanAsync(TestContext.CancellationToken, PinScanHarness.CreateContainer(Database, "db"));

            var snapshot = await harness.ReadSnapshotAsync(Database, TestContext.CancellationToken);

            Assert.AreEqual($"Pinned: Unable to evaluate runtime image 'docker.io/{PinScanHarness.Postgres}:16.4@sha256:run'",
                            snapshot.UpdateAssessmentMessage,
                            "A failure without a message still says which image could not be evaluated");
        }
    }

    /// <summary>
    /// Verify the first scan of a replacement moves the predecessor's pin and evaluates with it
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC16")]
    public async Task RuntimeContainerScanOrchestratorReplacementTakesPredecessorsPinAsync()
    {
        using (var harness = new PinScanHarness())
        {
            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.3", "sha256:163", TestContext.CancellationToken);
            await harness.ScanAsync(TestContext.CancellationToken, PinScanHarness.CreateContainer(Database, "db"));

            await harness.ScanAsync(TestContext.CancellationToken, PinScanHarness.CreateContainer("c-2", "db"));

            var pin = (await harness.ReadPinsAsync(TestContext.CancellationToken)).Single();
            var snapshot = await harness.ReadSnapshotAsync("c-2", TestContext.CancellationToken);

            Assert.AreEqual("c-2", pin.ContainerId, "The pin must move to the replacement");
            Assert.AreEqual("16.3", pin.Tag, "The tag must move unchanged");
            Assert.AreEqual("sha256:163", pin.Digest, "The digest must move unchanged");
            Assert.AreEqual(PinTestData.PinnedAtUtc, pin.SelectedAtUtc, "The date must move unchanged");
            Assert.StartsWith("Pinned: Pinned tag '16.3'", snapshot.UpdateAssessmentMessage!, "The first scan must use the moved pin");
        }
    }

    /// <summary>
    /// Verify a pin does not move without the conditions of a replacement, while another replacement's pin does
    /// </summary>
    /// <param name="earlierScans">Database containers of the earlier scans, scans separated by a bar</param>
    /// <param name="lastScan">Database containers of the last scan</param>
    /// <param name="newContainerId">Container that must stay unpinned</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC16")]
    [DataRow("c-old|c-old,c-new", "c-new", "c-new")]
    [DataRow("c-old|c-old,c-mid|c-mid", "c-new", "c-new")]
    [DataRow("c-old", "c-old,c-new", "c-new")]
    [DataRow("c-old", "c-renamed", "c-renamed")]
    public async Task RuntimeContainerScanOrchestratorPinDoesNotMoveAsync(string earlierScans, string lastScan, string newContainerId)
    {
        using (var harness = new PinScanHarness())
        {
            await harness.SeedPinAsync("c-old", PinScanHarness.Postgres, "16.3", "sha256:163", TestContext.CancellationToken);
            await harness.SeedPinAsync("cache-old", PinScanHarness.Redis, "6.0", "sha256:redis60", TestContext.CancellationToken);

            foreach (var scan in earlierScans.Split('|'))
            {
                await harness.ScanAsync(TestContext.CancellationToken, CreateContainers(scan, "cache-old"));
            }

            await harness.ScanAsync(TestContext.CancellationToken, CreateContainers(lastScan, "cache-new"));

            var pins = await harness.ReadPinsAsync(TestContext.CancellationToken);
            var snapshot = await harness.ReadSnapshotAsync(newContainerId, TestContext.CancellationToken);

            Assert.AreSequenceEqual(["c-old", "cache-new"],
                                    [.. pins.Select(pin => pin.ContainerId)],
                                    "Only the pin of the real replacement may move");
            Assert.DoesNotContain("Pinned", snapshot.UpdateAssessmentMessage!, "The new container must not be pinned");
        }
    }

    /// <summary>
    /// Verify a selection stored before the upgrade is evaluated as a pin
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC17")]
    public async Task RuntimeContainerScanOrchestratorSelectionFromEarlierVersionIsEvaluatedAsPinAsync()
    {
        using (var harness = new PinScanHarness())
        {
            var container = PinScanHarness.CreateContainer(Database, "db");

            await harness.ScanAsync(TestContext.CancellationToken, container);
            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.3", "sha256:163", TestContext.CancellationToken);

            await harness.ScanAsync(TestContext.CancellationToken, container);

            var snapshot = await harness.ReadSnapshotAsync(Database, TestContext.CancellationToken);

            Assert.AreEqual(UpdateAssessmentStatus.UpdateAvailable, snapshot.UpdateAssessmentStatus, "The stored selection must apply");
            Assert.StartsWith("Pinned: Pinned tag '16.3' is the update target", snapshot.UpdateAssessmentMessage!, "The selection is a pin");
        }
    }

    /// <summary>
    /// Verify a pin changed or cleared during a scan neither fails the scan nor is overwritten or restored
    /// </summary>
    /// <param name="cleared">Is the pin cleared, otherwise changed?</param>
    /// <param name="expectedTags">Expected stored tags, comma separated</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC18")]
    [DataRow(true, "")]
    [DataRow(false, "16.2")]
    public async Task RuntimeContainerScanOrchestratorPinChangedDuringScanStaysAsMadeAsync(bool cleared, string expectedTags)
    {
        using (var harness = new PinScanHarness())
        {
            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.3", "sha256:163", TestContext.CancellationToken);
            harness.LookupActions[$"{PinScanHarness.Postgres}:16.3"] = () => cleared
                                                                                 ? harness.ClearPinAsync(Database, TestContext.CancellationToken)
                                                                                 : harness.ChangePinsAsync("16.2", "sha256:162", TestContext.CancellationToken);

            await harness.ScanAsync(TestContext.CancellationToken, PinScanHarness.CreateContainer(Database, "db"));

            var pins = await harness.ReadPinsAsync(TestContext.CancellationToken);
            var snapshot = await harness.ReadSnapshotAsync(Database, TestContext.CancellationToken);
            var scanRun = await harness.ReadScanRunAsync(TestContext.CancellationToken);

            Assert.AreEqual(ScanRunStatus.Succeeded, scanRun.Status, "The user's change must not fail the scan");
            Assert.StartsWith("Pinned: Pinned tag '16.3'", snapshot.UpdateAssessmentMessage!, "The scan must store what it evaluated");
            Assert.AreEqual(expectedTags, string.Join(',', pins.Select(pin => pin.Tag)), "The user's change must stay as made");
        }
    }

    /// <summary>
    /// Verify a pin cleared just before its move is saved does not fail the scan
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC18")]
    public async Task RuntimeContainerScanOrchestratorPinClearedDuringMoveKeepsScanAsync()
    {
        using (var harness = new PinScanHarness())
        {
            await harness.SeedPinAsync(Database, PinScanHarness.Postgres, "16.3", "sha256:163", TestContext.CancellationToken);
            await harness.ScanAsync(TestContext.CancellationToken, PinScanHarness.CreateContainer(Database, "db"));
            harness.Interceptor.ArmDeleteBeforeUpdate();

            await harness.ScanAsync(TestContext.CancellationToken, PinScanHarness.CreateContainer("c-2", "db"));

            var pins = await harness.ReadPinsAsync(TestContext.CancellationToken);
            var snapshot = await harness.ReadSnapshotAsync("c-2", TestContext.CancellationToken);
            var scanRun = await harness.ReadScanRunAsync(TestContext.CancellationToken);

            Assert.IsTrue(harness.Interceptor.DeletedBeforeUpdate, "The scan must have tried to move the pin");
            Assert.IsEmpty(pins, "The cleared pin must not be restored");
            Assert.AreEqual(ScanRunStatus.Succeeded, scanRun.Status, "A pin cleared meanwhile must not fail the scan");
            Assert.DoesNotContain("Pinned", snapshot.UpdateAssessmentMessage!, "The scan goes on without the pin");
        }
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Create a cache container running redis 7.0
    /// </summary>
    /// <param name="containerId">Container identifier</param>
    /// <returns>Container descriptor</returns>
    private static Docker.RuntimeContainerDescriptor CreateCache(string containerId)
    {
        return PinScanHarness.CreateContainer(containerId,
                                              "cache",
                                              PinScanHarness.Redis,
                                              "7.0",
                                              "sha256:redis");
    }

    /// <summary>
    /// Create the database containers of one scan and a cache container; the identifier 'c-renamed' carries another name
    /// </summary>
    /// <param name="containerIds">Database container identifiers, comma separated</param>
    /// <param name="cacheId">Identifier of the cache container</param>
    /// <returns>Containers</returns>
    private static Docker.RuntimeContainerDescriptor[] CreateContainers(string containerIds, string cacheId)
    {
        return [
                   .. containerIds.Split(',').Select(id => PinScanHarness.CreateContainer(id, id == "c-renamed" ? "db2" : "db")),
                   CreateCache(cacheId),
               ];
    }

    #endregion // Static methods
}