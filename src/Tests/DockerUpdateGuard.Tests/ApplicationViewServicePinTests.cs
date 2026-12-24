using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Data.Queries;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Enums;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests of the pin in the view data of <see cref="ApplicationViewService"/>
/// </summary>
[TestClass]
public class ApplicationViewServicePinTests
{
    #region Properties

    /// <summary>
    /// Test context
    /// </summary>
    public TestContext TestContext { get; set; } = null!;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Verify the candidate of a pin reads as pinned only with the pinned digest, or with the tag when the pin has none
    /// </summary>
    /// <param name="pinDigest">Digest stored with the pin</param>
    /// <param name="candidateDigest">Digest of the candidate</param>
    /// <param name="isSelected">Whether the candidate is the pinned one</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [TestCategory("AC12")]
    [DataRow("sha256:163", "sha256:new", false)]
    [DataRow("", "sha256:new", true)]
    public async Task ApplicationViewServiceMovedPinCandidateIsNotSelected(string? pinDigest, string candidateDigest, bool isSelected)
    {
        var detail = await ReadDetailAsync(new PinViewSeed
                                           {
                                               Status = UpdateAssessmentStatus.ManualReviewRequired,
                                               PinDigest = pinDigest,
                                               TargetDigest = candidateDigest,
                                           }).ConfigureAwait(false);

        Assert.AreEqual(ContainerPinState.TagMoved, detail.PinState, "A review with a recommendation is a moved tag");
        Assert.AreEqual(isSelected, detail.AvailableTagCandidates.Single(candidate => candidate.Tag == "16.3").IsSelected, "Only the pinned tag and digest may read as pinned");
    }

    /// <summary>
    /// Verify the detail holds the state of the pin, its repository and its reference
    /// </summary>
    /// <param name="scenario">Stored state</param>
    /// <param name="expected">Expected state</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC11")]
    [DataRow("none", ContainerPinState.None)]
    [DataRow("applies", ContainerPinState.Applies)]
    [DataRow("moved", ContainerPinState.TagMoved)]
    [DataRow("missing", ContainerPinState.TagMissing)]
    [DataRow("not checked", ContainerPinState.NotChecked)]
    [DataRow("other repository", ContainerPinState.OtherRepository)]
    public async Task ApplicationViewServiceDetailHoldsPinState(string scenario, ContainerPinState expected)
    {
        var detail = await ReadDetailAsync(CreateStateSeed(scenario)).ConfigureAwait(false);

        Assert.AreEqual(expected, detail.PinState, $"The pin state must follow the stored snapshot: {scenario}");
    }

    /// <summary>
    /// Verify a pin of another repository is still shown with that repository
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC11")]
    public async Task ApplicationViewServiceDetailShowsPinOfOtherRepository()
    {
        var detail = await ReadDetailAsync(CreateStateSeed("other repository")).ConfigureAwait(false);

        Assert.Contains("library/redis", detail.PinnedRepository ?? string.Empty, "The repository of the pin must be named");
        Assert.Contains("library/redis:16.3", detail.ManualSelectionImage ?? string.Empty, "The pinned reference must be of the pin's repository");
    }

    /// <summary>
    /// Verify an older pinned target stays listed after a scan evaluated with the pin
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC12")]
    public async Task ApplicationViewServiceDetailListsOlderPinnedTarget()
    {
        var detail = await ReadDetailAsync(new PinViewSeed()).ConfigureAwait(false);

        Assert.Contains(candidate => candidate.Tag == "16.3", detail.AvailableTagCandidates, "The older pinned target must be listed");
    }

    /// <summary>
    /// Verify an older pinned target stays listed after a failed scan that kept the earlier finding
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC12")]
    public async Task ApplicationViewServiceFailedScanKeepsOlderPinnedTargetListed()
    {
        var detail = await ReadDetailAsync(new PinViewSeed
                                           {
                                               Status = UpdateAssessmentStatus.Failed,
                                               Message = "The registry is unavailable",
                                           }).ConfigureAwait(false);

        Assert.Contains(candidate => candidate.Tag == "16.3", detail.AvailableTagCandidates, "The pinned target must stay listed");
    }

    /// <summary>
    /// Verify an older candidate is hidden after a failed scan of a container without a pin
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC12")]
    public async Task ApplicationViewServiceFailedScanWithoutPinHidesOlderCandidate()
    {
        var detail = await ReadDetailAsync(new PinViewSeed
                                           {
                                               Status = UpdateAssessmentStatus.Failed,
                                               Message = "The registry is unavailable",
                                               PinTag = null
                                           }).ConfigureAwait(false);

        Assert.DoesNotContain(candidate => candidate.Tag == "16.3", detail.AvailableTagCandidates, "Without a pin an older tag is no available candidate");
    }

    /// <summary>
    /// Verify a candidate reads as pinned right after saving, before a scan has checked the pin
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC12")]
    public async Task ApplicationViewServiceCandidateReadsPinnedDirectlyAfterSaving()
    {
        var detail = await ReadDetailAsync(new PinViewSeed
                                           {
                                               Message = "A newer tag is available",
                                               PinnedAfterScanStart = TimeSpan.FromHours(1),
                                           }).ConfigureAwait(false);

        Assert.AreEqual(ContainerPinState.NotChecked, detail.PinState, "A pin saved after the scan is not checked yet");
        Assert.IsTrue(detail.AvailableTagCandidates.Single(candidate => candidate.Tag == "16.3").IsSelected, "The saved candidate must read as pinned at once");
    }

    /// <summary>
    /// Verify the running tag can be pinned unless exactly it is pinned or its digest is unknown
    /// </summary>
    /// <param name="pinTag">Pinned tag</param>
    /// <param name="pinDigest">Pinned digest</param>
    /// <param name="pinRepository">Repository of the pin</param>
    /// <param name="runningDigest">Digest of the running image</param>
    /// <param name="expected">Whether the running tag can be pinned</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC12")]
    [DataRow("16.3", "sha256:163", "library/postgres", "sha256:run", true)]
    [DataRow("16.4", "sha256:old", "library/postgres", "sha256:run", true)]
    [DataRow("16.4", "sha256:run", "library/redis", "sha256:run", true)]
    [DataRow("16.4", "sha256:run", "library/postgres", "sha256:run", false)]
    [DataRow("16.3", "sha256:163", "library/postgres", null, false)]
    public async Task ApplicationViewServiceDetailOffersPinCurrentTag(string pinTag,
                                                                      string pinDigest,
                                                                      string pinRepository,
                                                                      string? runningDigest,
                                                                      bool expected)
    {
        var detail = await ReadDetailAsync(new PinViewSeed
                                           {
                                               PinTag = pinTag,
                                               PinDigest = pinDigest,
                                               PinRepository = pinRepository,
                                               RunningDigest = runningDigest,
                                           }).ConfigureAwait(false);

        Assert.AreEqual(expected, detail.CanPinCurrentTag, "The button to pin the running tag must follow the pin and the digest");
        Assert.AreEqual(runningDigest, detail.CurrentDigest, "The running digest must be passed to the page");
    }

    /// <summary>
    /// Verify the list marks exactly the containers whose pin belongs to the current image
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC14")]
    public async Task ApplicationViewServiceListMarksPinsOfCurrentRepositoryOnly()
    {
        string[] scenarios = ["applies", "moved", "missing", "not checked", "none", "other repository"];
        var store = new PinViewStore();

        await store.SeedAsync(TestContext.CancellationToken, [.. scenarios.Select(scenario => CreateStateSeed(scenario, scenario))])
                   .ConfigureAwait(false);

        var dbContext = store.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var containers = await CreateService(dbContext).GetRuntimeContainersAsync(TestContext.CancellationToken)
                                                           .ConfigureAwait(false);
            var marked = containers.Where(container => container.IsPinned)
                                   .Select(container => container.ContainerId)
                                   .Order(StringComparer.Ordinal)
                                   .ToList();

            Assert.AreSequenceEqual(["applies", "missing", "moved", "not checked"], marked, "Only pins of the current repository are marked");
        }
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Create the stored state of a pin scenario
    /// </summary>
    /// <param name="scenario">Scenario</param>
    /// <param name="containerId">Container identifier</param>
    /// <returns>Seed</returns>
    private static PinViewSeed CreateStateSeed(string scenario, string containerId = "container-a")
    {
        return scenario switch
               {
                   "none" => new PinViewSeed
                             {
                                 ContainerId = containerId,
                                 PinTag = null
                             },
                   "moved" => new PinViewSeed
                              {
                                  ContainerId = containerId,
                                  Status = UpdateAssessmentStatus.ManualReviewRequired
                              },
                   "missing" => new PinViewSeed
                                {
                                    ContainerId = containerId,
                                    Status = UpdateAssessmentStatus.ManualReviewRequired,
                                    AvailableVersion = null
                                },
                   "not checked" => new PinViewSeed
                                    {
                                        ContainerId = containerId,
                                        PinnedAfterScanStart = TimeSpan.FromHours(1)
                                    },
                   "other repository" => new PinViewSeed
                                         {
                                             ContainerId = containerId,
                                             PinRepository = "library/redis"
                                         },
                   _ => new PinViewSeed
                        {
                            ContainerId = containerId
                        },
               };
    }

    /// <summary>
    /// Create the view service
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <returns>Service</returns>
    private static ApplicationViewService CreateService(DockerUpdateGuardDbContext dbContext)
    {
        return new ApplicationViewService(dbContext,
                                          new ImageReferenceParser(),
                                          new TestOptionsMonitor<DockerUpdateGuardOptions>(new DockerUpdateGuardOptions()),
                                          new SharedBaseImageQueryService(dbContext));
    }

    /// <summary>
    /// Store a container and read its detail
    /// </summary>
    /// <param name="seed">Stored state</param>
    /// <returns>Detail</returns>
    private async Task<RuntimeContainerDetailViewData> ReadDetailAsync(PinViewSeed seed)
    {
        var store = new PinViewStore();

        await store.SeedAsync(TestContext.CancellationToken, seed).ConfigureAwait(false);

        var dbContext = store.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var detail = await CreateService(dbContext).GetRuntimeContainerDetailAsync(store.DockerInstanceId, seed.ContainerId, TestContext.CancellationToken)
                                                       .ConfigureAwait(false);

            Assert.IsNotNull(detail, "The seeded container must have a detail");

            return detail;
        }
    }

    #endregion // Static methods
}