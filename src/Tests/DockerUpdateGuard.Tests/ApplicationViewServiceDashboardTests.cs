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
/// Tests for the lists and counts of the dashboard of <see cref="ApplicationViewService"/>
/// </summary>
[TestClass]
public class ApplicationViewServiceDashboardTests
{
    #region Properties

    /// <summary>
    /// Test context providing information about and functionality for the current test run
    /// </summary>
    public TestContext TestContext { get; set; }

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Create the in-memory database options of a test
    /// </summary>
    /// <returns>Database context options</returns>
    private static DbContextOptions<DockerUpdateGuardDbContext> CreateOptions()
    {
        return new DbContextOptionsBuilder<DockerUpdateGuardDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString())
                                                                        .Options;
    }

    /// <summary>
    /// Create the view service over a database context
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <returns>Application view service</returns>
    private static ApplicationViewService CreateService(DockerUpdateGuardDbContext dbContext)
    {
        return new ApplicationViewService(dbContext,
                                          new ImageReferenceParser(),
                                          new TestOptionsMonitor<DockerUpdateGuardOptions>(new DockerUpdateGuardOptions()),
                                          new SharedBaseImageQueryService(dbContext));
    }

    /// <summary>
    /// Create an image version of the Docker Hub repository
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="repository">Repository path</param>
    /// <param name="tag">Image tag</param>
    /// <param name="digest">Image digest</param>
    /// <returns>Image version</returns>
    private static async Task<ImageVersion> AddImageVersionAsync(DockerUpdateGuardDbContext dbContext,
                                                                 string repository,
                                                                 string tag,
                                                                 string digest)
    {
        var imageCatalogRepository = new ImageCatalogRepository(dbContext);

        return await imageCatalogRepository.GetOrCreateImageVersionAsync("docker.io",
                                                                         repository,
                                                                         tag,
                                                                         digest,
                                                                         cancellationToken: CancellationToken.None)
                                           .ConfigureAwait(false);
    }

    /// <summary>
    /// Create a Docker instance
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="name">Instance name</param>
    /// <returns>Docker instance</returns>
    private static DockerInstance AddDockerInstance(DockerUpdateGuardDbContext dbContext, string name)
    {
        var dockerInstance = new DockerInstance
                             {
                                 Name = name,
                                 EndpointUri = $"https://{name.ToLowerInvariant()}.example.test",
                                 ConnectionKind = DockerConnectionKind.Https,
                             };

        dbContext.DockerInstances.Add(dockerInstance);

        return dockerInstance;
    }

    /// <summary>
    /// Create a running container snapshot with an update state
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="dockerInstance">Docker instance running the container</param>
    /// <param name="imageVersion">Image version the container runs</param>
    /// <param name="containerKey">Container identifier and name, separated by a slash</param>
    /// <param name="status">Update assessment status</param>
    /// <returns>Container snapshot</returns>
    private static ContainerSnapshot AddContainer(DockerUpdateGuardDbContext dbContext,
                                                  DockerInstance dockerInstance,
                                                  ImageVersion imageVersion,
                                                  string containerKey,
                                                  UpdateAssessmentStatus status)
    {
        var parts = containerKey.Split('/');
        var snapshot = new ContainerSnapshot
                       {
                           DockerInstance = dockerInstance,
                           ImageVersionId = imageVersion.Id,
                           ContainerId = parts[0],
                           Name = parts[1],
                           Status = ContainerRuntimeStatus.Running,
                           IsRunning = true,
                           UpdateAssessmentStatus = status,
                           AvailableUpdateVersionTag = status == UpdateAssessmentStatus.UpdateAvailable ? "2.0.0" : null,
                       };

        dbContext.ContainerSnapshots.Add(snapshot);

        return snapshot;
    }

    /// <summary>
    /// Create an active vulnerability finding
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="imageVersion">Affected image version</param>
    /// <param name="advisoryId">Advisory identifier</param>
    /// <param name="severity">Finding severity</param>
    /// <param name="cvssScore">Finding score</param>
    /// <returns>Vulnerability finding</returns>
    private static VulnerabilityFinding AddVulnerability(DockerUpdateGuardDbContext dbContext,
                                                         ImageVersion imageVersion,
                                                         string advisoryId,
                                                         VulnerabilitySeverity severity,
                                                         decimal? cvssScore)
    {
        var finding = new VulnerabilityFinding
                      {
                          ImageVersionId = imageVersion.Id,
                          AdvisoryId = advisoryId,
                          Title = $"Title of {advisoryId}",
                          Severity = severity,
                          CvssScore = cvssScore,
                          Source = VulnerabilitySource.Trivy,
                          IsActive = true,
                      };

        dbContext.VulnerabilityFindings.Add(finding);

        return finding;
    }

    /// <summary>
    /// Create an observed image of a repository
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="imageVersion">Current image version</param>
    /// <param name="name">Image name</param>
    /// <param name="source">Registration source</param>
    /// <returns>Observed image</returns>
    private static ObservedImage AddObservedImage(DockerUpdateGuardDbContext dbContext,
                                                  ImageVersion imageVersion,
                                                  string name,
                                                  RegistrationSource source)
    {
        var observedImage = new ObservedImage
                            {
                                Name = name,
                                CurrentImageVersionId = imageVersion.Id,
                                Source = source,
                            };

        dbContext.ObservedImages.Add(observedImage);

        return observedImage;
    }

    /// <summary>
    /// Create an active update finding of a type
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="scanRun">Scan run that recorded the finding</param>
    /// <param name="imageVersion">Subject image version</param>
    /// <param name="type">Finding type</param>
    /// <returns>Update finding</returns>
    private static UpdateFinding AddUpdateFinding(DockerUpdateGuardDbContext dbContext,
                                                  ScanRun scanRun,
                                                  ImageVersion imageVersion,
                                                  UpdateFindingType type)
    {
        var finding = new UpdateFinding
                      {
                          ScanRun = scanRun,
                          SubjectImageVersionId = imageVersion.Id,
                          Type = type,
                          Summary = $"Summary of {type}",
                          IsActive = true,
                      };

        dbContext.UpdateFindings.Add(finding);

        return finding;
    }

    /// <summary>
    /// Create an own image with an active base runtime alert recorded on the image itself
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="scanRun">Scan run that recorded the alert</param>
    /// <param name="name">Image name, also used as repository and alert summary</param>
    /// <returns>Observed image</returns>
    private static async Task<ObservedImage> AddOwnImageWithAlertAsync(DockerUpdateGuardDbContext dbContext, ScanRun scanRun, string name)
    {
        var imageVersion = await AddImageVersionAsync(dbContext, $"company/{name.ToLowerInvariant()}", "1.0.0", $"sha256:{name.ToLowerInvariant()}").ConfigureAwait(false);
        var observedImage = AddObservedImage(dbContext, imageVersion, name, RegistrationSource.Discovery);
        var alert = AddUpdateFinding(dbContext, scanRun, imageVersion, UpdateFindingType.DerivedBaseRuntimeUpdate);

        alert.ObservedImage = observedImage;
        alert.Summary = $"Alert of {name}";

        return observedImage;
    }

    /// <summary>
    /// Create a scan run that update findings can refer to
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <returns>Scan run</returns>
    private static ScanRun AddScanRun(DockerUpdateGuardDbContext dbContext)
    {
        var scanRun = new ScanRun
                      {
                          Type = ScanRunType.ObservedImage,
                          Status = ScanRunStatus.Succeeded,
                          TriggerSource = ScanTriggerSource.Manual,
                      };

        dbContext.ScanRuns.Add(scanRun);

        return scanRun;
    }

    /// <summary>
    /// Describe the listed update entries as instance, container name and container identifier
    /// </summary>
    /// <param name="dashboard">Dashboard view data</param>
    /// <returns>Descriptions in list order</returns>
    private static List<string> DescribeUpdates(DashboardViewData dashboard)
    {
        return [.. dashboard.Updates.Select(entity => $"{entity.DockerInstanceName}/{entity.ContainerName}/{entity.ContainerId}")];
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify the updates list holds the first five running containers with an available update in the stated order
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task ApplicationViewServiceDashboardUpdatesListsUpdateAvailableContainersInOrderAsync()
    {
        var dbContext = new DockerUpdateGuardDbContext(CreateOptions());

        await using (dbContext.ConfigureAwait(false))
        {
            var plainImage = await AddImageVersionAsync(dbContext, "company/api", "1.0.0", "sha256:plain").ConfigureAwait(false);
            var aliasImage = await AddImageVersionAsync(dbContext, "networlddev/f1-telemetry", "latest", "sha256:new").ConfigureAwait(false);
            var alpha = AddDockerInstance(dbContext, "alpha");
            var zeta = AddDockerInstance(dbContext, "Zeta");
            var scanRun = AddScanRun(dbContext);

            AddContainer(dbContext, zeta, plainImage, "c-api-z/Api", UpdateAssessmentStatus.UpdateAvailable);
            AddContainer(dbContext, alpha, plainImage, "Z-1/db", UpdateAssessmentStatus.UpdateAvailable);
            AddContainer(dbContext, alpha, plainImage, "a-1/db", UpdateAssessmentStatus.UpdateAvailable);
            AddContainer(dbContext, alpha, plainImage, "c-zoo/zookeeper", UpdateAssessmentStatus.UpdateAvailable);
            AddContainer(dbContext, alpha, plainImage, "c-api-a/api", UpdateAssessmentStatus.UpdateAvailable);
            AddContainer(dbContext, alpha, plainImage, "c-worker/worker", UpdateAssessmentStatus.UpdateAvailable);

            var aliasContainer = AddContainer(dbContext, alpha, aliasImage, "c-cache/cache", UpdateAssessmentStatus.UpdateAvailable);

            aliasContainer.AvailableUpdateVersionTag = "2.5.0";

            var updateFinding = AddUpdateFinding(dbContext, scanRun, aliasImage, UpdateFindingType.RuntimeImageUpdate);

            updateFinding.ContainerSnapshot = aliasContainer;
            updateFinding.TagCandidates.Add(new TagCandidate
                                            {
                                                Tag = "latest",
                                                Digest = "sha256:new",
                                                Rank = 1,
                                                IsRecommended = true,
                                            });
            updateFinding.TagCandidates.Add(new TagCandidate
                                            {
                                                Tag = "2.4.1",
                                                Digest = "sha256:new",
                                                Rank = 2,
                                                PublishedAtUtc = new DateTimeOffset(2025, 06, 02, 12, 00, 00, TimeSpan.Zero),
                                            });
            updateFinding.TagCandidates.Add(new TagCandidate
                                            {
                                                Tag = "2021.11.28",
                                                Digest = "sha256:new",
                                                Rank = 3,
                                                PublishedAtUtc = new DateTimeOffset(2021, 11, 28, 12, 00, 00, TimeSpan.Zero),
                                            });

            await dbContext.SaveChangesAsync(TestContext.CancellationToken).ConfigureAwait(false);

            var dashboard = await CreateService(dbContext).GetDashboardAsync(TestContext.CancellationToken).ConfigureAwait(false);

            Assert.AreEqual(7,
                            dashboard.UpdateCount,
                            "The count must hold every running container with an available update");
            Assert.AreSequenceEqual(["alpha/api/c-api-a", "Zeta/Api/c-api-z", "alpha/cache/c-cache", "alpha/db/Z-1", "alpha/db/a-1"],
                                    DescribeUpdates(dashboard),
                                    "The list must hold the first five containers by name and instance ignoring letter case, then by ordinal container id");

            var aliasEntry = dashboard.Updates.Single(entity => entity.ContainerId == "c-cache");

            Assert.AreEqual("latest", aliasEntry.CurrentTag, "The current tag must be the tag of the running image version");
            Assert.AreEqual("2.4.1", aliasEntry.ResolvedVersionTag, "The alias must resolve to the version of its tag candidates");
            Assert.AreEqual("2.5.0", aliasEntry.AvailableUpdateVersionTag, "The available tag must be the stored update version");
            Assert.AreEqual(alpha.Id, aliasEntry.DockerInstanceId, "The entry must carry the Docker instance identifier for the detail link");

            var plainEntry = dashboard.Updates.Single(entity => entity.ContainerId == "c-api-a");

            Assert.AreEqual("1.0.0", plainEntry.CurrentTag, "The current tag of a plain version must be its tag");
            Assert.AreEqual("2.0.0", plainEntry.AvailableUpdateVersionTag, "The available tag must be the stored update version");
        }
    }

    /// <summary>
    /// Verify only the state Update available counts and that update findings do not
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [TestCategory("AC9")]
    public async Task ApplicationViewServiceDashboardUpdatesIgnoresOtherUpdateStatesAsync()
    {
        var dbContext = new DockerUpdateGuardDbContext(CreateOptions());

        await using (dbContext.ConfigureAwait(false))
        {
            var imageVersion = await AddImageVersionAsync(dbContext, "company/api", "1.0.0", "sha256:api").ConfigureAwait(false);
            var observedVersion = await AddImageVersionAsync(dbContext, "company/observed", "1.0.0", "sha256:observed").ConfigureAwait(false);
            var dockerInstance = AddDockerInstance(dbContext, "alpha");
            var scanRun = AddScanRun(dbContext);
            var observedImage = AddObservedImage(dbContext, observedVersion, "Observed", RegistrationSource.Manual);
            var statuses = Enum.GetValues<UpdateAssessmentStatus>()
                               .Where(status => status != UpdateAssessmentStatus.UpdateAvailable)
                               .ToList();

            foreach (var status in statuses)
            {
                var container = AddContainer(dbContext, dockerInstance, imageVersion, $"c-{status}/{status}", status);

                AddUpdateFinding(dbContext, scanRun, imageVersion, UpdateFindingType.RuntimeImageUpdate).ContainerSnapshot = container;
            }

            AddContainer(dbContext, dockerInstance, imageVersion, "c-available/available", UpdateAssessmentStatus.UpdateAvailable);
            AddUpdateFinding(dbContext, scanRun, observedVersion, UpdateFindingType.TagRecommendation).ObservedImage = observedImage;

            await dbContext.SaveChangesAsync(TestContext.CancellationToken).ConfigureAwait(false);

            var dashboard = await CreateService(dbContext).GetDashboardAsync(TestContext.CancellationToken).ConfigureAwait(false);

            Assert.AreEqual(1,
                            dashboard.UpdateCount,
                            "Only the running container with the state Update available must count, never an update finding or another state");
            Assert.AreSequenceEqual(["alpha/available/c-available"],
                                    DescribeUpdates(dashboard),
                                    "Only the container with the state Update available must be listed");
        }
    }

    /// <summary>
    /// Verify the vulnerabilities list holds four advisories of running containers in the stated order and counts all of them
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [TestCategory("AC9")]
    public async Task ApplicationViewServiceDashboardVulnerabilitiesListsRunningAdvisoriesInOrderAsync()
    {
        var dbContext = new DockerUpdateGuardDbContext(CreateOptions());

        await using (dbContext.ConfigureAwait(false))
        {
            var single = await AddImageVersionAsync(dbContext, "company/single", "1.0.0", "sha256:single").ConfigureAwait(false);
            var shared = await AddImageVersionAsync(dbContext, "company/double", "1.0.0", "sha256:double").ConfigureAwait(false);
            var retired = await AddImageVersionAsync(dbContext, "company/single", "0.9.0", "sha256:retired").ConfigureAwait(false);
            var dockerInstance = AddDockerInstance(dbContext, "alpha");

            AddContainer(dbContext, dockerInstance, single, "c1/one", UpdateAssessmentStatus.UpToDate);
            AddContainer(dbContext, dockerInstance, shared, "c2/two", UpdateAssessmentStatus.UpToDate);
            AddContainer(dbContext, dockerInstance, shared, "c3/three", UpdateAssessmentStatus.UpToDate);
            AddVulnerability(dbContext, single, "CVE-1", VulnerabilitySeverity.Critical, 3.0m);
            AddVulnerability(dbContext, shared, "CVE-2", VulnerabilitySeverity.High, 9.0m);
            AddVulnerability(dbContext, single, "CVE-3", VulnerabilitySeverity.High, 9.0m);
            AddVulnerability(dbContext, single, "cve-4", VulnerabilitySeverity.High, 7.0m);
            AddVulnerability(dbContext, single, "CVE-5", VulnerabilitySeverity.High, 7.0m);
            AddVulnerability(dbContext, shared, "CVE-6", VulnerabilitySeverity.Medium, 9.9m);
            AddVulnerability(dbContext, retired, "CVE-7", VulnerabilitySeverity.Critical, 10.0m);

            await dbContext.SaveChangesAsync(TestContext.CancellationToken).ConfigureAwait(false);

            var dashboard = await CreateService(dbContext).GetDashboardAsync(TestContext.CancellationToken).ConfigureAwait(false);

            Assert.AreEqual(6,
                            dashboard.VulnerabilityCount,
                            "The count must hold every advisory of a running container and no advisory of a retired image version only");
            Assert.AreSequenceEqual(["CVE-1", "CVE-2", "CVE-3", "cve-4"],
                                    dashboard.Vulnerabilities.Select(entity => entity.AdvisoryId).ToList(),
                                    "The list must hold four advisories by severity, score, container count and advisory identifier ignoring letter case");
            Assert.AreSequenceEqual([1, 2, 1, 1],
                                    dashboard.Vulnerabilities.Select(entity => entity.AffectedContainerCount).ToList(),
                                    "Each entry must carry the number of running containers it affects");
            Assert.AreSequenceEqual(["Critical", "High", "High", "High"],
                                    dashboard.Vulnerabilities.Select(entity => entity.Severity).ToList(),
                                    "Each entry must carry its severity");
            Assert.AreEqual(3.0m, dashboard.Vulnerabilities[0].CvssScore, "Each entry must carry its score");
            Assert.AreEqual(1, dashboard.VulnerabilityAdvisorySeveritySummary.CriticalCount, "The severity summary must count the critical advisory of a running container");
            Assert.AreEqual(4, dashboard.VulnerabilityAdvisorySeveritySummary.HighCount, "The severity summary must count the advisories, not their findings");
            Assert.AreEqual(1, dashboard.VulnerabilityAdvisorySeveritySummary.MediumCount, "The severity summary must count the medium advisory");
            Assert.AreEqual(6, dashboard.VulnerabilityAdvisorySeveritySummary.TotalCount, "The severity summary must cover exactly the counted advisories");
        }
    }

    /// <summary>
    /// Verify severity, score, packages and fixed versions of an advisory come from all its active findings
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task ApplicationViewServiceDashboardVulnerabilitiesTakeValuesFromAllActiveFindingsAsync()
    {
        var dbContext = new DockerUpdateGuardDbContext(CreateOptions());

        await using (dbContext.ConfigureAwait(false))
        {
            var current = await AddImageVersionAsync(dbContext, "company/api", "2.0.0", "sha256:current").ConfigureAwait(false);
            var retired = await AddImageVersionAsync(dbContext, "company/api", "1.0.0", "sha256:retired").ConfigureAwait(false);
            var dockerInstance = AddDockerInstance(dbContext, "alpha");

            AddContainer(dbContext, dockerInstance, current, "c1/api", UpdateAssessmentStatus.UpToDate);

            var runningFinding = AddVulnerability(dbContext, current, "CVE-2026-1000", VulnerabilitySeverity.Medium, 5.0m);
            var retiredFinding = AddVulnerability(dbContext, retired, "CVE-2026-1000", VulnerabilitySeverity.High, 8.0m);
            var inactiveFinding = AddVulnerability(dbContext, current, "CVE-2026-1000", VulnerabilitySeverity.Critical, 9.9m);

            runningFinding.AffectedPackage = "libA";
            runningFinding.FixedVersion = "1.0";
            retiredFinding.AffectedPackage = "libB";
            retiredFinding.FixedVersion = "2.0";
            inactiveFinding.AffectedPackage = "libInactive";
            inactiveFinding.FixedVersion = "9.9";
            inactiveFinding.IsActive = false;
            AddVulnerability(dbContext, retired, "CVE-2026-2000", VulnerabilitySeverity.Critical, 10.0m);

            await dbContext.SaveChangesAsync(TestContext.CancellationToken).ConfigureAwait(false);

            var dashboard = await CreateService(dbContext).GetDashboardAsync(TestContext.CancellationToken).ConfigureAwait(false);

            Assert.HasCount(1, dashboard.Vulnerabilities, "Only the advisory of a running container must be listed");

            var entry = dashboard.Vulnerabilities[0];

            Assert.AreEqual(1, dashboard.VulnerabilityCount, "An advisory only on a retired image version must not count");
            Assert.AreEqual("CVE-2026-1000", entry.AdvisoryId, "The listed advisory must be the one running containers are affected by");
            Assert.AreEqual("High", entry.Severity, "The severity must be the highest of the active findings, also those of retired image versions");
            Assert.AreEqual(8.0m, entry.CvssScore, "The score must be the highest of the active findings, also those of retired image versions");
            Assert.AreSequenceEqual(["libA", "libB"],
                                    entry.AffectedPackages.ToList(),
                                    "The packages must come from all active findings and never from an inactive one");
            Assert.AreSequenceEqual(["1.0", "2.0"],
                                    entry.FixedVersions.ToList(),
                                    "The fixed versions must come from all active findings and never from an inactive one");
            Assert.AreEqual(1, entry.AffectedContainerCount, "Only running containers must count as affected");
            Assert.AreEqual(1, dashboard.VulnerabilityAdvisorySeveritySummary.HighCount, "The severity bar must use the same severity as the entry");
            Assert.AreEqual(0, dashboard.VulnerabilityAdvisorySeveritySummary.CriticalCount, "The critical advisory of a retired image version must not reach the bar");
        }
    }

    /// <summary>
    /// Verify an advisory found in three letter-case spellings on three image versions is listed once with all values merged
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task ApplicationViewServiceDashboardVulnerabilitiesMergeAdvisorySpellingsAcrossImageVersionsAsync()
    {
        var dbContext = new DockerUpdateGuardDbContext(CreateOptions());

        await using (dbContext.ConfigureAwait(false))
        {
            var versionA = await AddImageVersionAsync(dbContext, "company/a", "1.0.0", "sha256:a").ConfigureAwait(false);
            var versionB = await AddImageVersionAsync(dbContext, "company/b", "1.0.0", "sha256:b").ConfigureAwait(false);
            var versionC = await AddImageVersionAsync(dbContext, "company/c", "1.0.0", "sha256:c").ConfigureAwait(false);
            var dockerInstance = AddDockerInstance(dbContext, "alpha");

            AddContainer(dbContext, dockerInstance, versionA, "c1/a", UpdateAssessmentStatus.UpToDate);
            AddContainer(dbContext, dockerInstance, versionB, "c2/b", UpdateAssessmentStatus.UpToDate);
            AddContainer(dbContext, dockerInstance, versionB, "c3/b", UpdateAssessmentStatus.UpToDate);

            var findingA = AddVulnerability(dbContext, versionA, "CVE-1", VulnerabilitySeverity.Medium, 5.0m);
            var findingB = AddVulnerability(dbContext, versionB, "cve-1", VulnerabilitySeverity.High, 7.5m);
            var findingC = AddVulnerability(dbContext, versionC, "Cve-1", VulnerabilitySeverity.Low, 9.0m);

            findingA.AffectedPackage = "libA";
            findingA.FixedVersion = "1.0";
            findingB.AffectedPackage = "libB";
            findingB.FixedVersion = "2.0";
            findingC.AffectedPackage = "libC";

            await dbContext.SaveChangesAsync(TestContext.CancellationToken).ConfigureAwait(false);

            var dashboard = await CreateService(dbContext).GetDashboardAsync(TestContext.CancellationToken).ConfigureAwait(false);

            Assert.HasCount(1, dashboard.Vulnerabilities, "The three spellings must appear as one advisory");

            var entry = dashboard.Vulnerabilities[0];

            Assert.AreEqual(1, dashboard.VulnerabilityCount, "The three spellings must count once");
            Assert.AreEqual("cve-1", entry.AdvisoryId, "The spelling must be the one of the highest-severity finding");
            Assert.AreEqual("High", entry.Severity, "The severity must be the highest of all three findings");
            Assert.AreEqual(9.0m, entry.CvssScore, "The score must be the highest of all three findings, also of the image version without a container");
            Assert.AreSequenceEqual(["libA", "libB", "libC"],
                                    entry.AffectedPackages.ToList(),
                                    "The packages must be the union of all three findings");
            Assert.AreSequenceEqual(["1.0", "2.0"],
                                    entry.FixedVersions.ToList(),
                                    "The fixed versions must be the union of all three findings without the missing one");
            Assert.AreEqual(3, entry.AffectedContainerCount, "The containers must be the sum of the running image versions");
            Assert.AreEqual(1, dashboard.VulnerabilityAdvisorySeveritySummary.HighCount, "The severity summary must count the advisory once under its highest severity");
            Assert.AreEqual(1, dashboard.VulnerabilityAdvisorySeveritySummary.TotalCount, "The severity summary must hold the advisory once");
        }
    }

    /// <summary>
    /// Verify an advisory without a score and an unknown severity sort last and the unknown severity counts as other
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task ApplicationViewServiceDashboardVulnerabilitiesSortUnscoredAndUnknownSeverityLastAsync()
    {
        var dbContext = new DockerUpdateGuardDbContext(CreateOptions());

        await using (dbContext.ConfigureAwait(false))
        {
            var imageVersion = await AddImageVersionAsync(dbContext, "company/api", "1.0.0", "sha256:api").ConfigureAwait(false);
            var dockerInstance = AddDockerInstance(dbContext, "alpha");

            AddContainer(dbContext, dockerInstance, imageVersion, "c1/api", UpdateAssessmentStatus.UpToDate);
            AddVulnerability(dbContext, imageVersion, "CVE-UNKNOWN", VulnerabilitySeverity.NotSet, 10.0m);
            AddVulnerability(dbContext, imageVersion, "CVE-LOW", VulnerabilitySeverity.Low, 1.0m);
            AddVulnerability(dbContext, imageVersion, "CVE-UNSCORED", VulnerabilitySeverity.High, null);
            AddVulnerability(dbContext, imageVersion, "CVE-SCORED", VulnerabilitySeverity.High, 0.5m);

            await dbContext.SaveChangesAsync(TestContext.CancellationToken).ConfigureAwait(false);

            var dashboard = await CreateService(dbContext).GetDashboardAsync(TestContext.CancellationToken).ConfigureAwait(false);

            Assert.AreSequenceEqual(["CVE-SCORED", "CVE-UNSCORED", "CVE-LOW", "CVE-UNKNOWN"],
                                    dashboard.Vulnerabilities.Select(entity => entity.AdvisoryId).ToList(),
                                    "An advisory without a score must sort after a scored one of the same severity and an unknown severity must sort last");
            Assert.IsNull(dashboard.Vulnerabilities[1].CvssScore, "An advisory without a score must keep it empty");
            Assert.AreEqual(1,
                            dashboard.VulnerabilityAdvisorySeveritySummary.OtherCount,
                            "An advisory of unknown severity must count as other in the severity summary");
        }
    }

    /// <summary>
    /// Verify the runtime warnings hold own images with an alert by name, also an alert derived from a running container
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task ApplicationViewServiceDashboardRuntimeWarningsListsOwnImagesWithAlertAsync()
    {
        var dbContext = new DockerUpdateGuardDbContext(CreateOptions());

        await using (dbContext.ConfigureAwait(false))
        {
            var scanRun = AddScanRun(dbContext);
            var names = new[] { "foxtrot", "alpha", "Echo", "Golf", "Bravo", "delta" };
            var ownImages = new List<ObservedImage>();

            foreach (var name in names)
            {
                ownImages.Add(await AddOwnImageWithAlertAsync(dbContext, scanRun, name).ConfigureAwait(false));
            }

            var runtimeImage = await AddImageVersionAsync(dbContext, "company/charlie", "1.0.0", "sha256:charlie").ConfigureAwait(false);
            var runtimeVersion = await AddImageVersionAsync(dbContext, "company/charlie", "1.1.0", "sha256:charlie-running").ConfigureAwait(false);
            var charlie = AddObservedImage(dbContext, runtimeImage, "charlie", RegistrationSource.Discovery);
            var dockerInstance = AddDockerInstance(dbContext, "alpha");
            var container = AddContainer(dbContext, dockerInstance, runtimeVersion, "c1/charlie", UpdateAssessmentStatus.UpToDate);
            var runtimeAlert = AddUpdateFinding(dbContext, scanRun, runtimeVersion, UpdateFindingType.DerivedBaseRuntimeUpdate);

            runtimeAlert.ContainerSnapshot = container;
            runtimeAlert.Summary = "Alert of charlie";

            var quietVersion = await AddImageVersionAsync(dbContext, "company/zulu", "1.0.0", "sha256:zulu").ConfigureAwait(false);
            var manualVersion = await AddImageVersionAsync(dbContext, "company/manual", "1.0.0", "sha256:manual").ConfigureAwait(false);
            var manualImage = AddObservedImage(dbContext, manualVersion, "aaa-manual", RegistrationSource.Manual);

            AddObservedImage(dbContext, quietVersion, "zulu", RegistrationSource.Discovery);
            AddUpdateFinding(dbContext, scanRun, manualVersion, UpdateFindingType.DerivedBaseRuntimeUpdate).ObservedImage = manualImage;

            await dbContext.SaveChangesAsync(TestContext.CancellationToken).ConfigureAwait(false);

            var dashboard = await CreateService(dbContext).GetDashboardAsync(TestContext.CancellationToken).ConfigureAwait(false);

            Assert.AreEqual(7,
                            dashboard.RuntimeWarningCount,
                            "The count must hold every own image with an alert, also one derived from a running container, and no manual image");
            Assert.AreSequenceEqual(["alpha", "Bravo", "charlie", "delta", "Echo"],
                                    dashboard.RuntimeWarnings.Select(entity => entity.Name).ToList(),
                                    "The list must hold the first five own images by name ignoring letter case");
            Assert.AreEqual("Alert of charlie",
                            dashboard.RuntimeWarnings.Single(entity => entity.Name == "charlie").BaseRuntimeAlertSummary,
                            "The summary of an alert derived from a running container must be shown");
            Assert.AreEqual(ownImages.Single(entity => entity.Name == "alpha").Id,
                            dashboard.RuntimeWarnings[0].Id,
                            "The entry must carry the image identifier for the detail link");
            Assert.AreEqual("Alert of alpha",
                            dashboard.RuntimeWarnings[0].BaseRuntimeAlertSummary,
                            "The summary of the image's own alert must be shown");
            Assert.AreEqual(charlie.Id,
                            dashboard.RuntimeWarnings.Single(entity => entity.Name == "charlie").Id,
                            "The entry of the derived alert must carry the identifier of the own image");
        }
    }

    /// <summary>
    /// Verify each count equals the set it counts and each list is cut to its limit
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task ApplicationViewServiceDashboardCountsEqualListedSetsAsync()
    {
        var dbContext = new DockerUpdateGuardDbContext(CreateOptions());

        await using (dbContext.ConfigureAwait(false))
        {
            var imageA = await AddImageVersionAsync(dbContext, "company/a", "1.0.0", "sha256:a").ConfigureAwait(false);
            var imageB = await AddImageVersionAsync(dbContext, "company/b", "1.0.0", "sha256:b").ConfigureAwait(false);
            var dockerInstance = AddDockerInstance(dbContext, "alpha");
            var scanRun = AddScanRun(dbContext);

            for (var index = 1; index <= 6; index++)
            {
                AddContainer(dbContext, dockerInstance, imageA, $"c{index}/container-{index}", UpdateAssessmentStatus.UpdateAvailable);
            }

            AddContainer(dbContext, dockerInstance, imageB, "cb/container-b", UpdateAssessmentStatus.UpToDate);
            AddVulnerability(dbContext, imageA, "CVE-1", VulnerabilitySeverity.Critical, 9.0m);
            AddVulnerability(dbContext, imageB, "CVE-1", VulnerabilitySeverity.Critical, 9.0m);
            AddVulnerability(dbContext, imageA, "CVE-2", VulnerabilitySeverity.High, 8.0m);
            AddVulnerability(dbContext, imageA, "CVE-3", VulnerabilitySeverity.High, 7.0m);
            AddVulnerability(dbContext, imageA, "CVE-4", VulnerabilitySeverity.Medium, 5.0m);
            AddVulnerability(dbContext, imageA, "CVE-5", VulnerabilitySeverity.Low, 2.0m);

            foreach (var name in new[] { "one", "two", "three", "four", "five", "six" })
            {
                await AddOwnImageWithAlertAsync(dbContext, scanRun, name).ConfigureAwait(false);
            }

            await dbContext.SaveChangesAsync(TestContext.CancellationToken).ConfigureAwait(false);

            var dashboard = await CreateService(dbContext).GetDashboardAsync(TestContext.CancellationToken).ConfigureAwait(false);

            Assert.AreEqual(6, dashboard.UpdateCount, "The update count must be the number of containers with an available update");
            Assert.HasCount(5, dashboard.Updates, "The update list must stop at five entries");
            Assert.AreEqual(5, dashboard.VulnerabilityCount, "The vulnerability count must count an advisory once, however many findings it has");
            Assert.HasCount(4, dashboard.Vulnerabilities, "The vulnerability list must stop at four entries");
            Assert.AreEqual(5,
                            dashboard.VulnerabilityAdvisorySeveritySummary.TotalCount,
                            "The severity summary must cover the same advisories as the count");
            Assert.AreEqual(6, dashboard.RuntimeWarningCount, "The runtime warning count must be the number of own images with an alert");
            Assert.HasCount(5, dashboard.RuntimeWarnings, "The runtime warning list must stop at five entries");
            Assert.AreEqual(1,
                            dashboard.UpdateCount - dashboard.Updates.Count,
                            "The remainder of the update list must be the count minus the shown entries");
            Assert.AreEqual(1,
                            dashboard.VulnerabilityCount - dashboard.Vulnerabilities.Count,
                            "The remainder of the vulnerability list must be the count minus the shown entries");
            Assert.AreEqual(1,
                            dashboard.RuntimeWarningCount - dashboard.RuntimeWarnings.Count,
                            "The remainder of the runtime warning list must be the count minus the shown entries");
        }
    }

    /// <summary>
    /// Verify the dashboard builds its lists without asking for a resource sample set, and that the seam sees such a request
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task ApplicationViewServiceDashboardRequestsNoResourceSampleSetsAsync()
    {
        var dbContext = new SetRecordingDbContext(CreateOptions());

        await using (dbContext.ConfigureAwait(false))
        {
            var imageVersion = await AddImageVersionAsync(dbContext, "company/api", "1.0.0", "sha256:api").ConfigureAwait(false);
            var dockerInstance = AddDockerInstance(dbContext, "alpha");

            AddContainer(dbContext, dockerInstance, imageVersion, "c1/api", UpdateAssessmentStatus.UpdateAvailable);
            AddVulnerability(dbContext, imageVersion, "CVE-1", VulnerabilitySeverity.High, 7.0m);

            await dbContext.SaveChangesAsync(TestContext.CancellationToken).ConfigureAwait(false);

            dbContext.ResetRequestedEntityTypes();

            var service = CreateService(dbContext);
            var dashboard = await service.GetDashboardAsync(TestContext.CancellationToken).ConfigureAwait(false);
            var requestedByDashboard = dbContext.RequestedEntityTypes;

            Assert.HasCount(1, dashboard.Updates, "The lists must be built while the resource bound is checked");
            Assert.Contains(typeof(ContainerSnapshot),
                            requestedByDashboard,
                            "The recording must see the container snapshots the dashboard reads");
            Assert.DoesNotContain(typeof(RuntimeContainerResourceSample),
                                  requestedByDashboard,
                                  "The dashboard must not read the resource samples of containers");
            Assert.DoesNotContain(typeof(DockerInstanceResourceSample),
                                  requestedByDashboard,
                                  "The dashboard must not read the resource samples of Docker instances");

            dbContext.ResetRequestedEntityTypes();

            await service.GetRuntimeContainersAsync(TestContext.CancellationToken).ConfigureAwait(false);

            Assert.Contains(typeof(RuntimeContainerResourceSample),
                            dbContext.RequestedEntityTypes,
                            "The recording must see the resource samples the Runtime Containers page reads");
        }
    }

    /// <summary>
    /// Verify the image counts and the runtime warnings leave out images that are not enabled
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task ApplicationViewServiceDashboardExcludesImagesThatAreNotEnabledAsync()
    {
        var dbContext = new DockerUpdateGuardDbContext(CreateOptions());

        await using (dbContext.ConfigureAwait(false))
        {
            var scanRun = AddScanRun(dbContext);

            foreach (var stateReason in Enum.GetValues<ObservedImageStateReason>())
            {
                var manualVersion = await AddImageVersionAsync(dbContext, $"company/manual-{stateReason}", "1.0.0", $"sha256:manual-{stateReason}").ConfigureAwait(false);
                var manualImage = AddObservedImage(dbContext, manualVersion, $"manual-{stateReason}", RegistrationSource.Manual);
                var ownImage = await AddOwnImageWithAlertAsync(dbContext, scanRun, $"own-{stateReason}").ConfigureAwait(false);

                ObservedImageStates.Apply(manualImage, stateReason);
                ObservedImageStates.Apply(ownImage, stateReason);
            }

            await dbContext.SaveChangesAsync(TestContext.CancellationToken).ConfigureAwait(false);

            var dashboard = await CreateService(dbContext).GetDashboardAsync(TestContext.CancellationToken).ConfigureAwait(false);

            Assert.AreEqual(1, dashboard.ObservedImageCount, "Only the enabled manual image may be counted");
            Assert.AreEqual(1, dashboard.MyImageCount, "Only the enabled own image may be counted");
            Assert.AreEqual(1, dashboard.RuntimeWarningCount, "Only the enabled own image may warn");
            Assert.AreSequenceEqual(["own-None"], dashboard.RuntimeWarnings.Select(entity => entity.Name).ToList(), "Only the enabled own image may be listed");
        }
    }

    #endregion // Methods
}