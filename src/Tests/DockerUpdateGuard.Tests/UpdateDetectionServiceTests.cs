using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.DockerHub;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Images.Enums;
using DockerUpdateGuard.Tests.Data;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="UpdateDetectionService"/>
/// </summary>
[TestClass]
public class UpdateDetectionServiceTests
{
    #region Constants

    /// <summary>
    /// Digest of the running image in the version line tests
    /// </summary>
    private const string RunningDigest = "sha256:cur";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Instant the clock of the tests answers
    /// </summary>
    private static readonly DateTimeOffset _fixedNow = new(2030, 01, 01, 00, 00, 00, TimeSpan.Zero);

    /// <summary>
    /// Publication time of the current tag in the version line tests
    /// </summary>
    private static readonly DateTimeOffset _lineBaseTime = new(2026, 12, 01, 12, 00, 00, TimeSpan.Zero);

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify digest changes on the current tag produce an update
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceDigestChangeReturnsCurrentTagUpdate()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "library/nginx",
                                              Tag = "latest",
                                              Digest = "sha256:old",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "latest",
                                                  Digest = "sha256:new",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 01, 12, 00, 00, TimeSpan.Zero),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "A changed digest on the current tag must be treated as an available update");
        Assert.AreEqual("latest",
                        evaluation.RecommendedTag,
                        "Digest-only updates must keep the current tag as the recommendation");
        Assert.AreEqual("sha256:new",
                        evaluation.RecommendedDigest,
                        "Digest-only updates must recommend the latest registry digest");
        Assert.AreEqual("Update available",
                        evaluation.Summary,
                        "Digest-only updates must use a concise user-facing summary");
        Assert.AreEqual("A newer image is available for tag 'latest'",
                        evaluation.Details,
                        "Digest-only updates must not expose raw digests in the details");
        Assert.HasCount(1,
                        evaluation.Candidates,
                        "Digest-only updates must include the latest current-tag candidate");
    }

    /// <summary>
    /// Verify digest changes keep the current alias tag while exposing the matching version tag
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceDigestChangeReturnsAliasAndResolvedVersionCandidates()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "networlddev/f1-telemetry",
                                              Tag = "latest",
                                              Digest = "sha256:old",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "latest",
                                                  Digest = "sha256:new",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 02, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.4.1",
                                                  Digest = "sha256:new",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 02, 12, 00, 00, TimeSpan.Zero),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "A digest change on latest must still be reported as an available update");
        Assert.AreEqual("latest",
                        evaluation.RecommendedTag,
                        "The current alias tag must remain the recommendation for digest-only updates");
        Assert.AreSequenceEqual(["latest", "2.4.1"],
                                [.. evaluation.Candidates.Select(candidate => candidate.Tag)],
                                "Digest-only updates must keep the current alias tag and expose the matching semantic version tag");
    }

    /// <summary>
    /// Verify semantic version candidates choose the highest successor
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceSemverSuccessorReturnsHighestCandidate()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "library/nginx",
                                              Tag = "1.25.0",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "1.26.0",
                                                  Digest = "sha256:1260",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 01, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "1.27.1",
                                                  Digest = "sha256:1271",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 02, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "1.27.0",
                                                  Digest = "sha256:1270",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 05, 31, 12, 00, 00, TimeSpan.Zero),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "A newer semantic version must be reported as an available update");
        Assert.AreEqual("1.27.1",
                        evaluation.RecommendedTag,
                        "The highest semantic version successor must be recommended");
        Assert.AreEqual("sha256:1271",
                        evaluation.RecommendedDigest,
                        "The recommended digest must come from the selected semantic successor");
        Assert.AreEqual("1.27.1",
                        evaluation.Candidates[0].Tag,
                        "Candidates must be ordered by the newest semantic version first");
    }

    /// <summary>
    /// Verify a pre-release current tag prefers the general-availability release over a later-published pre-release
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServicePreReleaseCurrentTagPrefersReleaseOverLaterPreRelease()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "library/nginx",
                                              Tag = "1.2.3-rc1",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "1.2.3-rc5",
                                                  Digest = "sha256:rc5",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 10, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "1.2.3",
                                                  Digest = "sha256:ga",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 01, 12, 00, 00, TimeSpan.Zero),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "A pre-release current tag must report the general-availability release as an available update");
        Assert.AreEqual("1.2.3",
                        evaluation.RecommendedTag,
                        "The general-availability release must outrank a later-published pre-release of the same version");
        Assert.AreEqual("sha256:ga",
                        evaluation.RecommendedDigest,
                        "The recommended digest must come from the general-availability release");
        Assert.AreEqual("1.2.3",
                        evaluation.Candidates[0].Tag,
                        "Candidates must be ordered by version-tag precedence, not publication date");
    }

    /// <summary>
    /// Verify year-based CU tags only advance within the current year line
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceYearCuTagOnlyUsesSameYearSuccessors()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "mcr.microsoft.com",
                                              Repository = "mssql/server",
                                              Tag = "2019-CU32-GDR1-ubuntu-20.04",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "2019-CU33-GDR1-ubuntu-20.04",
                                                  Digest = "sha256:2019-cu33",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 03, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "2022-CU14-ubuntu-22.04",
                                                  Digest = "sha256:2022-cu14",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 04, 12, 00, 00, TimeSpan.Zero),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "Year-based CU tags must still produce an update when a newer tag exists in the same year line");
        Assert.AreEqual("2019-CU33-GDR1-ubuntu-20.04",
                        evaluation.RecommendedTag,
                        "Year-based CU tags must ignore higher tags from a different year line");
        Assert.AreSequenceEqual(["2019-CU33-GDR1-ubuntu-20.04"],
                                [.. evaluation.Candidates.Select(candidate => candidate.Tag)],
                                "Only candidates from the same year line must be considered for year-based CU tags");
    }

    /// <summary>
    /// Verify generic year-prefixed tags are treated as part of the same year line
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceYearPrefixedTagUsesSameYearSuccessors()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "mcr.microsoft.com",
                                              Repository = "example/app",
                                              Tag = "2019-release9",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "2019-release10",
                                                  Digest = "sha256:2019-10",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 03, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "2022-release1",
                                                  Digest = "sha256:2022-1",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 04, 12, 00, 00, TimeSpan.Zero),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "Year-prefixed tags must produce an update when a newer tag exists in the same year line");
        Assert.AreEqual("2019-release10",
                        evaluation.RecommendedTag,
                        "Year-prefixed tags must ignore tags from newer year lines");
    }

    /// <summary>
    /// Verify MCR channel tags only advance within the same variant family
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceMcrChannelTagUsesSameVariantFamilySuccessors()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "mcr.microsoft.com",
                                              Repository = "dotnet/runtime",
                                              Tag = "10.0-alpine",
                                              Digest = "sha256:current",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "10.0-alpine",
                                                  Digest = "sha256:current",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 01, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "10.0.7-alpine3.23",
                                                  Digest = "sha256:current",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 02, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "10.0.8-alpine3.24",
                                                  Digest = "sha256:update",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 03, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "10.0.8-jammy",
                                                  Digest = "sha256:other",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 04, 12, 00, 00, TimeSpan.Zero),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "MCR channel tags must report an available update when a newer exact tag exists in the same variant family");
        Assert.AreEqual("10.0.8-alpine3.24",
                        evaluation.RecommendedTag,
                        "MCR channel tags must recommend the newer exact tag from the same variant family");
        Assert.AreSequenceEqual(["10.0.8-alpine3.24", "10.0.7-alpine3.23"],
                                [.. evaluation.Candidates.Select(candidate => candidate.Tag)],
                                "MCR channel tag candidates must stay in the same variant family and include the resolved current exact tag");
    }

    /// <summary>
    /// Verify non-semantic current tags produce manual review candidates
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceNonSemverTagReturnsNeedsReview()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "company/app",
                                              Tag = "stable",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "stable",
                                                  Digest = "sha256:stable",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 05, 30, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "canary",
                                                  Digest = "sha256:canary",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 01, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "preview",
                                                  Digest = "sha256:preview",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 02, 12, 00, 00, TimeSpan.Zero),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.NeedsReview,
                        evaluation.Status,
                        "Non-semantic tags must produce a review result when alternative tags exist");
        Assert.IsNull(evaluation.RecommendedTag, "Non-semantic tags must not auto-select a recommendation");
        Assert.AreSequenceEqual(["preview", "canary"],
                                [.. evaluation.Candidates.Select(candidate => candidate.Tag)],
                                "Manual review candidates must exclude the current tag and keep the newest alternatives");
    }

    /// <summary>
    /// Verify current latest digests stay up to date even when higher semantic tags exist
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceLatestAliasWithCurrentLatestDigestReturnsUpToDate()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "company/app",
                                              Tag = "latest",
                                              Digest = "sha256:241",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "latest",
                                                  Digest = "sha256:241",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 02, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.4.1",
                                                  Digest = "sha256:241",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 02, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.5.0",
                                                  Digest = "sha256:250",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 03, 12, 00, 00, TimeSpan.Zero),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpToDate,
                        evaluation.Status,
                        "A current latest digest must stay up to date even when higher semantic tags exist");
        Assert.AreEqual("The running image already matches the current 'latest' tag",
                        evaluation.Summary,
                        "The summary must explain that the running latest digest is already current");
        Assert.IsEmpty(evaluation.Candidates,
                       "No candidate list should be produced when the running latest digest already matches the registry latest digest");
    }

    /// <summary>
    /// Verify stale calendar tags do not matter when the running image already matches the current latest digest
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceLatestAliasIgnoresOlderPublishedCalendarTagAsync()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "linuxserver/heimdall",
                                              Tag = "latest",
                                              Digest = "sha256:241",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "latest",
                                                  Digest = "sha256:241",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 02, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.4.1",
                                                  Digest = "sha256:241",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 02, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "2021.11.28",
                                                  Digest = "sha256:old-calendar",
                                                  PublishedAtUtc = new DateTimeOffset(2021, 11, 28, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.5.0",
                                                  Digest = "sha256:250",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 03, 12, 00, 00, TimeSpan.Zero),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpToDate,
                        evaluation.Status,
                        "A current latest digest must stay up to date regardless of stale calendar tags");
        Assert.AreEqual("The running image already matches the current 'latest' tag",
                        evaluation.Summary,
                        "The summary must explain that the running latest digest is already current");
    }

    /// <summary>
    /// Verify latest aliases with a matching semantic digest stay up to date when no newer version exists
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceLatestAliasWithMatchingSemanticDigestAndNoSuccessorReturnsUpToDate()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "company/app",
                                              Tag = "latest",
                                              Digest = "sha256:241",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "latest",
                                                  Digest = "sha256:241",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 02, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.4.1",
                                                  Digest = "sha256:241",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 02, 12, 00, 00, TimeSpan.Zero),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpToDate,
                        evaluation.Status,
                        "A latest alias must stay up to date when its digest resolves to the newest semantic version");
        Assert.AreEqual("The running image already matches the current 'latest' tag",
                        evaluation.Summary,
                        "The summary must explain that the running latest digest is already current");
    }

    /// <summary>
    /// Verify latest aliases without semantic matches stay up to date when the registry digest is unchanged
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceLatestAliasWithoutSemanticMatchAndUnchangedDigestReturnsUpToDate()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "company/app",
                                              Tag = "latest",
                                              Digest = "sha256:stable",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "latest",
                                                  Digest = "sha256:stable",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 02, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "preview",
                                                  Digest = "sha256:preview",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 03, 12, 00, 00, TimeSpan.Zero),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpToDate,
                        evaluation.Status,
                        "A latest alias must not fall back to manual review when the registry latest digest matches the running digest");
        Assert.AreEqual("The running image already matches the current 'latest' tag",
                        evaluation.Summary,
                        "The summary must explain that the running latest digest is already current");
    }

    /// <summary>
    /// Verify semantic version candidates are capped at fifty entries
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceSemverCandidatesAreLimitedToFiftyEntries()
    {
        var service = CreateService();
        var availableTags = Enumerable.Range(1, 60)
                                      .Select(index => new DockerHubTagData
                                                       {
                                                           Tag = $"1.0.{index}",
                                                           Digest = $"sha256:{index}",
                                                           PublishedAtUtc = new DateTimeOffset(2025, 06, 01, 12, 00, 00, TimeSpan.Zero).AddMinutes(index),
                                                       })
                                      .ToList();

        availableTags.Add(new DockerHubTagData
                          {
                              Tag = "1.0.0",
                              Digest = "sha256:current",
                              PublishedAtUtc = new DateTimeOffset(2025, 05, 31, 12, 00, 00, TimeSpan.Zero),
                          });

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "library/nginx",
                                              Tag = "1.0.0",
                                              Digest = "sha256:current",
                                          },
                                          availableTags);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "A larger successor set must still produce an update result");
        Assert.HasCount(50,
                        evaluation.Candidates,
                        "Semantic successor candidates must be capped at fifty entries");
        Assert.AreEqual("1.0.60",
                        evaluation.Candidates[0].Tag,
                        "The highest semantic successor must remain first in the capped candidate set");
    }

    /// <summary>
    /// Verify year-based tags stay up to date when an alias tag of the same year shares the running digest
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceYearAliasTagWithRunningDigestReturnsUpToDate()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "mcr.microsoft.com",
                                              Repository = "mssql/server",
                                              Tag = "2019-CU32-GDR10-ubuntu-20.04",
                                              Digest = "sha256:2019-cu32-gdr10",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "2019-CU32-GDR10-ubuntu-20.04",
                                                  Digest = "sha256:2019-cu32-gdr10",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 01, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "2019-latest",
                                                  Digest = "sha256:2019-cu32-gdr10",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 02, 12, 00, 00, TimeSpan.Zero),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpToDate,
                        evaluation.Status,
                        "An alias tag that resolves to the running digest must not be reported as an update");
        Assert.AreEqual("No newer year-based version was found",
                        evaluation.Summary,
                        "The summary must state that no newer year-based version exists");
        Assert.IsEmpty(evaluation.Candidates,
                       "No candidates must be produced when the alias tag carries the running digest");
    }

    /// <summary>
    /// Verify year-based alias tags are not recommended as successors of a concrete servicing tag
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceYearAliasTagIsNotRecommendedAsSuccessor()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "mcr.microsoft.com",
                                              Repository = "mssql/server",
                                              Tag = "2019-CU32-GDR10-ubuntu-20.04",
                                              Digest = "sha256:2019-cu32-gdr10",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "2019-CU32-GDR10-ubuntu-20.04",
                                                  Digest = "sha256:2019-cu32-gdr10",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 01, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "2019-latest",
                                                  Digest = "sha256:2019-cu33",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 05, 12, 00, 00, TimeSpan.Zero),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "2019-CU33-ubuntu-20.04",
                                                  Digest = "sha256:2019-cu33",
                                                  PublishedAtUtc = new DateTimeOffset(2025, 06, 05, 12, 00, 00, TimeSpan.Zero),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "A newer servicing tag of the same year line must still produce an update");
        Assert.AreEqual("2019-CU33-ubuntu-20.04",
                        evaluation.RecommendedTag,
                        "The concrete servicing tag must be recommended instead of the year alias tag");
        Assert.AreSequenceEqual(["2019-CU33-ubuntu-20.04"],
                                [.. evaluation.Candidates.Select(candidate => candidate.Tag)],
                                "Alias tags of a different variant family must not become update candidates");
    }

    /// <summary>
    /// Verify successors of the current major line win over a higher major version
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceSemverPrefersCurrentMajorLineSuccessor()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "grafana/mimir",
                                              Tag = "2.7.10",
                                              Digest = "sha256:2710",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.7.10",
                                                  Digest = "sha256:2710",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-720),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.16.1",
                                                  Digest = "sha256:2161",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-90),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.1.4",
                                                  Digest = "sha256:314",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-60),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "A newer version inside the current major line must produce an update");
        Assert.AreEqual("2.16.1",
                        evaluation.RecommendedTag,
                        "Updates must stay inside the current major line while newer versions exist there");
        Assert.AreSequenceEqual(["2.16.1", "3.1.4"],
                                [.. evaluation.Candidates.Select(candidate => candidate.Tag)],
                                "Higher major versions must remain selectable behind the recommended in-line successor");
    }

    /// <summary>
    /// Verify a freshly published major version line is not recommended yet
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceSemverDefersRecentMajorUpgrade()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "grafana/mimir",
                                              Tag = "2.16.1",
                                              Digest = "sha256:2161",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.16.1",
                                                  Digest = "sha256:2161",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-20),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.0.0",
                                                  Digest = "sha256:300",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-10),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.0.1",
                                                  Digest = "sha256:301",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-2),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpToDate,
                        evaluation.Status,
                        "A major version line that is younger than the configured waiting period must not be recommended");
        Assert.AreEqual("No newer version was found in the 2.x version line",
                        evaluation.Summary,
                        "The summary must state that the current major line has no newer version");
        Assert.AreEqual("Tag '3.0.1' introduces a new major version and is not recommended yet",
                        evaluation.Details,
                        "The details must name the major version that is held back");
    }

    /// <summary>
    /// Verify a major version line with too few releases is not recommended yet
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceSemverDefersMajorUpgradeWithSingleRelease()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "grafana/mimir",
                                              Tag = "2.16.1",
                                              Digest = "sha256:2161",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.16.1",
                                                  Digest = "sha256:2161",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-400),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.0.0",
                                                  Digest = "sha256:300",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-300),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpToDate,
                        evaluation.Status,
                        "A major version line with a single release must not be recommended");
        Assert.AreEqual("Tag '3.0.0' introduces a new major version and is not recommended yet",
                        evaluation.Details,
                        "The details must name the major version that is held back");
    }

    /// <summary>
    /// Verify a major upgrade is deferred while the current major line still receives releases
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceSemverDefersMajorUpgradeWhileCurrentLineIsActive()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "grafana/mimir",
                                              Tag = "2.16.1",
                                              Digest = "sha256:2162",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.16.2",
                                                  Digest = "sha256:2162",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-3),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.0.0",
                                                  Digest = "sha256:300",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-300),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.1.4",
                                                  Digest = "sha256:314",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-200),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpToDate,
                        evaluation.Status,
                        "A major upgrade must wait while the current major line still receives releases");
        Assert.AreEqual("Tag '3.1.4' introduces a new major version and is not recommended yet",
                        evaluation.Details,
                        "The details must name the major version that is held back");
    }

    /// <summary>
    /// Verify an established major version line is recommended once the current line is dormant
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceSemverRecommendsEstablishedMajorUpgrade()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "grafana/mimir",
                                              Tag = "2.16.1",
                                              Digest = "sha256:2161",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.16.1",
                                                  Digest = "sha256:2161",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-400),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.0.0",
                                                  Digest = "sha256:300",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-300),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.1.4",
                                                  Digest = "sha256:314",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-200),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "An established major version line must be recommended when the current line is dormant");
        Assert.AreEqual("3.1.4",
                        evaluation.RecommendedTag,
                        "The newest version of the next major line must be recommended");
        Assert.AreEqual("No newer version is available in the 2.x version line",
                        evaluation.Details,
                        "The details must explain why the update crosses a major version boundary");
    }

    /// <summary>
    /// Verify a next major release exactly as old as the waiting period is recommended
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void UpdateDetectionServiceSemverMajorUpgradeExactlyAtMinimumAgeIsRecommended()
    {
        var service = CreateService();

        var evaluation = EvaluateMajorUpgrade(service,
                                              [
                                                  CreateTagData("1.4.0", "sha256:140", CreateRelativeTimestamp(-30)),
                                                  CreateTagData("2.0.0", "sha256:200", CreateRelativeTimestamp(-30)),
                                                  CreateTagData("2.0.1", "sha256:201", CreateRelativeTimestamp(-10)),
                                                  CreateTagData("2.0.2", "sha256:202", CreateRelativeTimestamp(-5)),
                                              ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "A first major release exactly at the minimum age must count as old enough");
        Assert.AreEqual("2.0.2",
                        evaluation.RecommendedTag,
                        "The newest version of the next major line must be recommended");
    }

    /// <summary>
    /// Verify a next major release one second younger than the waiting period is deferred
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void UpdateDetectionServiceSemverMajorUpgradeOneSecondBelowMinimumAgeIsDeferred()
    {
        var service = CreateService();

        var evaluation = EvaluateMajorUpgrade(service,
                                              [
                                                  CreateTagData("1.4.0", "sha256:140", CreateRelativeTimestamp(-200)),
                                                  CreateTagData("2.0.0", "sha256:200", CreateRelativeTimestamp(-30).AddSeconds(1)),
                                                  CreateTagData("2.0.1", "sha256:201", CreateRelativeTimestamp(-10)),
                                              ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpToDate,
                        evaluation.Status,
                        "A first major release one second younger than the minimum age must be deferred");
        Assert.AreEqual("Tag '2.0.1' introduces a new major version and is not recommended yet",
                        evaluation.Details,
                        "The details must name the major version that is held back");
    }

    /// <summary>
    /// Verify a deferred major upgrade is recommended once the clock passes the waiting period
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void UpdateDetectionServiceSemverDeferredMajorUpgradeIsRecommendedAfterClockAdvances()
    {
        var tags = new List<DockerHubTagData>
                   {
                       CreateTagData("1.4.0", "sha256:140", CreateRelativeTimestamp(-200)),
                       CreateTagData("2.0.0", "sha256:200", CreateRelativeTimestamp(-20)),
                       CreateTagData("2.0.1", "sha256:201", CreateRelativeTimestamp(-10))
                   };
        var earlyService = CreateService(new ScanningOptions(), CreateClock(_fixedNow));
        var lateService = CreateService(new ScanningOptions(), CreateClock(_fixedNow.AddDays(11)));

        var earlyEvaluation = EvaluateMajorUpgrade(earlyService, tags);
        var lateEvaluation = EvaluateMajorUpgrade(lateService, tags);

        Assert.AreEqual(UpdateEvaluationStatus.UpToDate,
                        earlyEvaluation.Status,
                        "The major upgrade must be deferred while the clock is inside the waiting period");
        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        lateEvaluation.Status,
                        "The major upgrade must be recommended once the clock is past the waiting period");
        Assert.AreEqual("2.0.1",
                        lateEvaluation.RecommendedTag,
                        "The newest version of the next major line must be recommended");
    }

    /// <summary>
    /// Verify the major upgrade waiting periods can be switched off
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceSemverRecommendsMajorUpgradeWithoutWaitingPeriod()
    {
        var service = CreateService(new ScanningOptions
                                    {
                                        MajorUpgradeMinimumAgeDays = 0,
                                        MajorUpgradeMinimumReleaseCount = 0,
                                    });

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "grafana/mimir",
                                              Tag = "2.16.1",
                                              Digest = "sha256:2161",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.16.1",
                                                  Digest = "sha256:2161",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-20),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.0.0",
                                                  Digest = "sha256:300",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-2),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "Disabled waiting periods must report the major upgrade immediately");
        Assert.AreEqual("3.0.0",
                        evaluation.RecommendedTag,
                        "The newest version of the next major line must be recommended when no waiting period applies");
    }

    /// <summary>
    /// Verify the next major line is preferred over an even higher major line
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceSemverRecommendsNextMajorLineFirst()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "grafana/mimir",
                                              Tag = "2.16.1",
                                              Digest = "sha256:2161",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.16.1",
                                                  Digest = "sha256:2161",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-400),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.0.0",
                                                  Digest = "sha256:300",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-300),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.1.4",
                                                  Digest = "sha256:314",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-200),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "4.0.0",
                                                  Digest = "sha256:400",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-100),
                                              },
                                          ]);

        Assert.AreEqual("3.1.4",
                        evaluation.RecommendedTag,
                        "A major upgrade must advance to the next major line instead of the highest one");
        Assert.AreSequenceEqual(["3.1.4", "3.0.0", "4.0.0"],
                                [.. evaluation.Candidates.Select(candidate => candidate.Tag)],
                                "Higher major lines must remain selectable behind the recommended next major line");
    }

    /// <summary>
    /// Verify a major upgrade is deferred while the current major line is still served next to the new line
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceSemverDefersMajorUpgradeForParallelMaintainedLine()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "grafana/mimir",
                                              Tag = "2.17.11",
                                              Digest = "sha256:21711",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.17.10",
                                                  Digest = "sha256:21710",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-98),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.17.11",
                                                  Digest = "sha256:21711",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-74),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.0.0",
                                                  Digest = "sha256:300",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-270),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.1.0",
                                                  Digest = "sha256:310",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-56),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.1.4",
                                                  Digest = "sha256:314",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-6),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpToDate,
                        evaluation.Status,
                        "A major line that is served next to the current major line must not be recommended");
        Assert.AreEqual("Tag '3.1.4' introduces a new major version and is not recommended yet",
                        evaluation.Details,
                        "The details must name the major version that is held back");
    }

    /// <summary>
    /// Verify a major upgrade is deferred when the start of the new major line is outside the scanned tags
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceSemverDefersMajorUpgradeWithTruncatedMajorLineHistory()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "docker.io",
                                              Repository = "grafana/mimir",
                                              Tag = "2.17.11",
                                              Digest = "sha256:21711",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.17.11",
                                                  Digest = "sha256:21711",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-74),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.0.7",
                                                  Digest = "sha256:307",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-41),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.1.0",
                                                  Digest = "sha256:310",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-56),
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.1.4",
                                                  Digest = "sha256:314",
                                                  PublishedAtUtc = CreateRelativeTimestamp(-6),
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpToDate,
                        evaluation.Status,
                        "A major line whose start is unknown must not be recommended");
        Assert.AreEqual("Tag '3.1.4' introduces a new major version and is not recommended yet",
                        evaluation.Details,
                        "The details must name the major version that is held back");
    }

    /// <summary>
    /// Verify a major upgrade is deferred when the tags carry no publication timestamps
    /// </summary>
    [TestMethod]
    public void UpdateDetectionServiceSemverDefersMajorUpgradeWithoutPublicationTimestamps()
    {
        var service = CreateService();

        var evaluation = service.Evaluate(new ImageReference
                                          {
                                              Registry = "ghcr.io",
                                              Repository = "grafana/mimir",
                                              Tag = "2.17.11",
                                              Digest = "sha256:21711",
                                          },
                                          [
                                              new DockerHubTagData
                                              {
                                                  Tag = "2.17.11",
                                                  Digest = "sha256:21711",
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.0.0",
                                                  Digest = "sha256:300",
                                              },
                                              new DockerHubTagData
                                              {
                                                  Tag = "3.1.4",
                                                  Digest = "sha256:314",
                                              },
                                          ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpToDate,
                        evaluation.Status,
                        "A major upgrade must not be recommended when the release dates are unknown");
        Assert.AreEqual("Tag '3.1.4' introduces a new major version and is not recommended yet",
                        evaluation.Details,
                        "The details must name the major version that is held back");
    }

    /// <summary>
    /// Verify a calendar tag is advanced to a calendar tag of a later year
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void UpdateDetectionServiceCalendarTagRecommendsLaterYearSuccessor()
    {
        var evaluation = EvaluateCalendarTag("2024-12-15",
                                             "sha256:a",
                                             [
                                                 CreateTagData("2024-12-15", "sha256:a", new DateTimeOffset(2024, 12, 15, 12, 00, 00, TimeSpan.Zero)),
                                                 CreateTagData("2025-01-05", "sha256:b", new DateTimeOffset(2025, 01, 05, 12, 00, 00, TimeSpan.Zero)),
                                             ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "A calendar tag must see a calendar tag of a later year as an available update");
        Assert.AreEqual("2025-01-05",
                        evaluation.RecommendedTag,
                        "The later-year calendar tag must be the recommendation");
        Assert.AreEqual("Newer tag '2025-01-05' is available",
                        evaluation.Summary,
                        "The summary must name the later-year calendar tag");
    }

    /// <summary>
    /// Verify calendar candidates of several years are ordered highest first
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void UpdateDetectionServiceCalendarTagOrdersCandidatesAcrossYears()
    {
        var evaluation = EvaluateCalendarTag("2024-11-01",
                                             null,
                                             [
                                                 CreateTagData("2024-12-15", "sha256:b", new DateTimeOffset(2024, 12, 15, 12, 00, 00, TimeSpan.Zero)),
                                                 CreateTagData("2025-01-05", "sha256:c", new DateTimeOffset(2025, 01, 05, 12, 00, 00, TimeSpan.Zero)),
                                                 CreateTagData("2025-02-10", "sha256:d", new DateTimeOffset(2025, 02, 10, 12, 00, 00, TimeSpan.Zero)),
                                             ]);

        Assert.AreEqual("2025-02-10",
                        evaluation.RecommendedTag,
                        "The highest calendar tag across years must be recommended");
        Assert.AreSequenceEqual(["2025-02-10", "2025-01-05", "2024-12-15"],
                                [.. evaluation.Candidates.Select(candidate => candidate.Tag)],
                                "Calendar candidates must be ordered highest first across years");
    }

    /// <summary>
    /// Verify a product-year tag ignores a tag of a later year
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void UpdateDetectionServiceProductYearTagIgnoresLaterYearSuccessor()
    {
        var evaluation = EvaluateCalendarTag("2019-CU32-ubuntu-20.04",
                                             "sha256:a",
                                             [
                                                 CreateTagData("2019-CU32-ubuntu-20.04", "sha256:a", new DateTimeOffset(2025, 06, 01, 12, 00, 00, TimeSpan.Zero)),
                                                 CreateTagData("2022-CU1-ubuntu-20.04", "sha256:b", new DateTimeOffset(2025, 06, 04, 12, 00, 00, TimeSpan.Zero)),
                                             ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpToDate,
                        evaluation.Status,
                        "A product-year tag must never see a later-year tag as an update");
        Assert.AreEqual("No newer year-based version was found",
                        evaluation.Summary,
                        "The summary must report that no newer year-based version exists");
    }

    /// <summary>
    /// Verify a calendar tag ignores a later-year tag with a lettered suffix
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void UpdateDetectionServiceCalendarTagIgnoresLaterYearProductTag()
    {
        var evaluation = EvaluateCalendarTag("2024-12-15",
                                             "sha256:a",
                                             [
                                                 CreateTagData("2024-12-15", "sha256:a", new DateTimeOffset(2024, 12, 15, 12, 00, 00, TimeSpan.Zero)),
                                                 CreateTagData("2025-CU1", "sha256:b", new DateTimeOffset(2025, 06, 04, 12, 00, 00, TimeSpan.Zero)),
                                             ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpToDate,
                        evaluation.Status,
                        "A later-year tag with a lettered suffix must not be an update for a calendar tag");
        Assert.AreEqual("No newer year-based version was found",
                        evaluation.Summary,
                        "The summary must report that no newer year-based version exists");
    }

    /// <summary>
    /// Verify a product-year tag ignores a later-year calendar tag
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void UpdateDetectionServiceProductYearTagIgnoresLaterYearCalendarTag()
    {
        var evaluation = EvaluateCalendarTag("2019-CU32",
                                             "sha256:a",
                                             [
                                                 CreateTagData("2019-CU32", "sha256:a", new DateTimeOffset(2025, 06, 01, 12, 00, 00, TimeSpan.Zero)),
                                                 CreateTagData("2025-01-05", "sha256:b", new DateTimeOffset(2025, 06, 04, 12, 00, 00, TimeSpan.Zero)),
                                             ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpToDate,
                        evaluation.Status,
                        "A later-year calendar tag must not be an update for a product-year tag");
        Assert.AreEqual("No newer year-based version was found",
                        evaluation.Summary,
                        "The summary must report that no newer year-based version exists");
    }

    /// <summary>
    /// Verify a version line tag without a newer line is up to date with publication times
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void UpdateDetectionServiceVersionLineTagWithoutNewerLineReturnsUpToDate()
    {
        var evaluation = EvaluateVersionLine(CreateService(), "19.0-trixie", CreateIssueSampleTags(true));

        AssertUpToDateWithoutRecommendation(evaluation, "No newer version was found in the 19.x version line", null);
    }

    /// <summary>
    /// Verify a version line tag without a newer line is up to date without publication times
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void UpdateDetectionServiceVersionLineTagWithoutTimesAndNewerLineReturnsUpToDate()
    {
        var evaluation = EvaluateVersionLine(CreateService(), "19.0-trixie", CreateIssueSampleTags(false));

        AssertUpToDateWithoutRecommendation(evaluation, "No newer version was found in the 19.x version line", null);
    }

    /// <summary>
    /// Verify the highest newer minor of the same major and family is recommended
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void UpdateDetectionServiceVersionLineTagWithNewerMinorRecommendsHighestMinor()
    {
        var evaluation = EvaluateVersionLine(CreateService(),
                                             "19.0-trixie",
                                             [
                                                 CreateLineTag("19.0-trixie", RunningDigest, 0),
                                                 CreateLineTag("19-trixie", RunningDigest, 0),
                                                 CreateLineTag("19.1-trixie", "sha256:191", 1),
                                                 CreateLineTag("19.2-trixie", "sha256:192", 2),
                                             ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "A newer minor of the same major and family must be an available update");
        Assert.AreEqual("19.2-trixie",
                        evaluation.RecommendedTag,
                        "The highest in-line tag must be recommended");
        Assert.AreEqual("sha256:192",
                        evaluation.RecommendedDigest,
                        "The digest of the recommended tag must be reported");
        Assert.AreEqual("Newer tag '19.2-trixie' is available",
                        evaluation.Summary,
                        "The summary must name the recommended tag");
        Assert.IsNull(evaluation.Details,
                      "An in-line recommendation must not carry details");
        Assert.AreSequenceEqual(["19.2-trixie", "19.1-trixie"],
                                [.. evaluation.Candidates.Select(candidate => candidate.Tag)],
                                "The in-line successors must be listed highest first");
    }

    /// <summary>
    /// Verify in-line successors are listed before higher majors
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void UpdateDetectionServiceVersionLineTagWithNewerMinorAndMajorListsMinorFirst()
    {
        var evaluation = EvaluateVersionLine(CreateService(),
                                             "19.0-trixie",
                                             [
                                                 CreateLineTag("19.0-trixie", RunningDigest, 0),
                                                 CreateLineTag("20.0-trixie", "sha256:200", 3),
                                                 CreateLineTag("19.1-trixie", "sha256:191", 1),
                                                 CreateLineTag("21.0-trixie", "sha256:210", 2),
                                             ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "A newer minor must be an available update even when higher majors exist");
        Assert.AreEqual("19.1-trixie",
                        evaluation.RecommendedTag,
                        "The in-line successor must be recommended, never the higher major");
        Assert.IsNull(evaluation.Details,
                      "An in-line recommendation must not carry details");
        Assert.AreSequenceEqual(["19.1-trixie", "21.0-trixie", "20.0-trixie"],
                                [.. evaluation.Candidates.Select(candidate => candidate.Tag)],
                                "The in-line successors must come first, then the higher majors highest first");
    }

    /// <summary>
    /// Verify among the tags of the highest line the current tag's own suffix comes first
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void UpdateDetectionServiceVersionLineTagPrefersOwnSuffixWithinLine()
    {
        var evaluation = EvaluateVersionLine(CreateService(),
                                             "19.0-alpine",
                                             [
                                                 CreateLineTag("19.0-alpine", RunningDigest, 0),
                                                 CreateLineTag("19.0-alpine3.25", RunningDigest, 0),
                                                 CreateLineTag("19.1-alpine3.25", "sha256:191a325", 2),
                                                 CreateLineTag("19.1-alpine", "sha256:191a", 1),
                                                 CreateLineTag("19.2-trixie", "sha256:192", 3),
                                             ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "A newer minor of the same family must be an available update");
        Assert.AreEqual("19.1-alpine",
                        evaluation.RecommendedTag,
                        "The tag with the current tag's own suffix must win over a more specific variant of the same line");
        Assert.AreSequenceEqual(["19.1-alpine", "19.1-alpine3.25"],
                                [.. evaluation.Candidates.Select(candidate => candidate.Tag)],
                                "Tags of the highest line must list the own suffix first and never another family");
    }

    /// <summary>
    /// Verify the lines are compared when the patch tag of the running digest is not among the tags read
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void UpdateDetectionServiceVersionLineTagWithPatchTagOutsideListingComparesLines()
    {
        var evaluation = EvaluateVersionLine(CreateService(),
                                             "1.27-alpine",
                                             [
                                                 CreateLineTag("1.27-alpine", RunningDigest, 0),
                                                 CreateLineTag("1.28-alpine", "sha256:128", 1),
                                             ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "A newer line must be an available update when no patch tag of the running line was read");
        Assert.AreEqual("1.28-alpine",
                        evaluation.RecommendedTag,
                        "The newer line of the same family must be recommended");
        Assert.AreEqual("sha256:128",
                        evaluation.RecommendedDigest,
                        "The digest of the recommended line tag must be reported");
    }

    /// <summary>
    /// Verify a higher major alone is deferred and named in the details
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void UpdateDetectionServiceVersionLineTagWithOnlyHigherMajorNamesDeferredMajor()
    {
        var evaluation = EvaluateVersionLine(CreateService(), "19.0-trixie", CreateHigherMajorTags(true));

        AssertUpToDateWithoutRecommendation(evaluation,
                                            "No newer version was found in the 19.x version line",
                                            "Tag '20.1-trixie' introduces a new major version and is not recommended yet");
    }

    /// <summary>
    /// Verify a higher major is never recommended even when the major upgrade policy is switched off
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void UpdateDetectionServiceVersionLineTagIgnoresDisabledMajorUpgradePolicy()
    {
        var service = CreateService(new ScanningOptions
                                    {
                                        MajorUpgradeMinimumAgeDays = 0,
                                        MajorUpgradeMinimumReleaseCount = 0,
                                    });

        var evaluation = EvaluateVersionLine(service, "19.0-trixie", CreateHigherMajorTags(true));

        AssertUpToDateWithoutRecommendation(evaluation,
                                            "No newer version was found in the 19.x version line",
                                            "Tag '20.1-trixie' introduces a new major version and is not recommended yet");
    }

    /// <summary>
    /// Verify a higher major alone is deferred without publication times
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void UpdateDetectionServiceVersionLineTagWithoutTimesAndOnlyHigherMajorNamesDeferredMajor()
    {
        var evaluation = EvaluateVersionLine(CreateService(), "19.0-trixie", CreateHigherMajorTags(false));

        AssertUpToDateWithoutRecommendation(evaluation,
                                            "No newer version was found in the 19.x version line",
                                            "Tag '20.1-trixie' introduces a new major version and is not recommended yet");
    }

    /// <summary>
    /// Verify other variant families, pre-releases and other tag forms are never candidates
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void UpdateDetectionServiceVersionLineTagIgnoresOtherFamiliesAndPreReleases()
    {
        var evaluation = EvaluateVersionLine(CreateService(),
                                             "19.0-trixie",
                                             [
                                                 CreateLineTag("19.0-trixie", RunningDigest, 0),
                                                 CreateLineTag("19.1-alpine", "sha256:191a", 1),
                                                 CreateLineTag("19.1-bookworm", "sha256:191b", 1),
                                                 CreateLineTag("19.1", "sha256:191", 1),
                                                 CreateLineTag("19.1-rc1-trixie", "sha256:191rc", 1),
                                                 CreateLineTag("19-trixie", "sha256:19", 1),
                                                 CreateLineTag("20-trixie", "sha256:20", 1),
                                                 CreateLineTag("19rc2-trixie", "sha256:19rc2", 1),
                                                 CreateLineTag("19.1.0-trixie", "sha256:1910", 1),
                                             ]);

        AssertUpToDateWithoutRecommendation(evaluation, "No newer version was found in the 19.x version line", null);
    }

    /// <summary>
    /// Verify tags of the current line are never candidates
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void UpdateDetectionServiceVersionLineTagIgnoresTagsOfCurrentLine()
    {
        var evaluation = EvaluateVersionLine(CreateService(),
                                             "19.0-alpine",
                                             [
                                                 CreateLineTag("19.0-alpine", RunningDigest, 1),
                                                 CreateLineTag("19.0-alpine3.25", RunningDigest, 1),
                                                 CreateLineTag("19.0-alpine3.24", "sha256:alpine324", 2),
                                             ]);

        AssertUpToDateWithoutRecommendation(evaluation, "No newer version was found in the 19.x version line", null);
    }

    /// <summary>
    /// Verify a candidate published at or before the current tag is never a candidate
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void UpdateDetectionServiceVersionLineTagIgnoresCandidatePublishedBeforeCurrentTag()
    {
        var evaluation = EvaluateVersionLine(CreateService(),
                                             "19.0-trixie",
                                             [
                                                 CreateLineTag("19.0-trixie", RunningDigest, 10),
                                                 CreateLineTag("19.1-trixie", "sha256:191", 5),
                                                 CreateLineTag("19.2-trixie", "sha256:192", 10),
                                                 CreateLineTag("20.0-trixie", "sha256:200", 4),
                                             ]);

        AssertUpToDateWithoutRecommendation(evaluation, "No newer version was found in the 19.x version line", null);
    }

    /// <summary>
    /// Verify a candidate without a publication time is never a candidate when the current tag has one
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void UpdateDetectionServiceVersionLineTagIgnoresCandidateWithoutTime()
    {
        var evaluation = EvaluateVersionLine(CreateService(),
                                             "19.0-trixie",
                                             [
                                                 CreateLineTag("19.0-trixie", RunningDigest, 0),
                                                 CreateLineTag("19.1-trixie", "sha256:191", null),
                                                 CreateLineTag("20.0-trixie", "sha256:200", null),
                                             ]);

        AssertUpToDateWithoutRecommendation(evaluation, "No newer version was found in the 19.x version line", null);
    }

    /// <summary>
    /// Verify a tag carrying the running digest is never a candidate
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void UpdateDetectionServiceVersionLineTagIgnoresCandidateWithRunningDigest()
    {
        var evaluation = EvaluateVersionLine(CreateService(),
                                             "19.0-trixie",
                                             [
                                                 CreateLineTag("19.0-trixie", RunningDigest, 0),
                                                 CreateLineTag("19.3-trixie", "SHA256:CUR", 1),
                                             ]);

        AssertUpToDateWithoutRecommendation(evaluation, "No newer version was found in the 19.x version line", null);
    }

    /// <summary>
    /// Verify a running pre-release line tag is moved to the release of its line
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void UpdateDetectionServicePreReleaseVersionLineTagRecommendsRelease()
    {
        var evaluation = EvaluateVersionLine(CreateService(),
                                             "19.1-rc1-trixie",
                                             [
                                                 CreateLineTag("19.1-rc1-trixie", RunningDigest, 0),
                                                 CreateLineTag("19.1-trixie", "sha256:191", 1),
                                             ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "The release of the running pre-release line must be an available update");
        Assert.AreEqual("19.1-trixie",
                        evaluation.RecommendedTag,
                        "The release tag must be recommended to a running pre-release of the same line");
    }

    /// <summary>
    /// Verify the review rule never lists a tag with the running digest, as on Docker Hub where no tag has a publication time
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void UpdateDetectionServiceAliasTagReviewExcludesRunningDigest()
    {
        var evaluation = EvaluateVersionLine(CreateService(),
                                             "stable",
                                             [
                                                 CreateLineTag("stable", RunningDigest, null),
                                                 CreateLineTag("production", RunningDigest, null),
                                                 CreateLineTag("canary", "sha256:canary", null),
                                             ]);

        Assert.AreEqual(UpdateEvaluationStatus.NeedsReview,
                        evaluation.Status,
                        "A real alternative must still need a review");
        Assert.AreSequenceEqual(["canary"],
                                [.. evaluation.Candidates.Select(candidate => candidate.Tag)],
                                "An alias of the running digest must never be offered as an alternative");
    }

    /// <summary>
    /// Verify the review rule is up to date when only aliases of the running digest remain
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void UpdateDetectionServiceAliasTagWithOnlyRunningDigestAliasesReturnsUpToDate()
    {
        var evaluation = EvaluateVersionLine(CreateService(),
                                             "stable",
                                             [
                                                 CreateLineTag("stable", RunningDigest, null),
                                                 CreateLineTag("production", "SHA256:CUR", null),
                                             ]);

        AssertUpToDateWithoutRecommendation(evaluation, "No newer tags were identified", null);
    }

    /// <summary>
    /// Verify the real ubuntu sample needs a review without publication times
    /// </summary>
    [TestMethod]
    [TestCategory("AC8")]
    public void UpdateDetectionServiceUbuntuReleaseWithoutTimesReturnsNeedsReview()
    {
        var evaluation = EvaluateUbuntu(CreateUbuntuTags(false));

        Assert.AreEqual(UpdateEvaluationStatus.NeedsReview,
                        evaluation.Status,
                        "Newer version lines without publication times must need a review");
        Assert.AreEqual("Newer version line tags are available and require manual review",
                        evaluation.Summary,
                        "The summary must name the manual review");
        Assert.AreEqual("Publication times are unknown, so a newer version line cannot be recommended",
                        evaluation.Details,
                        "The details must name the missing publication times");
        Assert.IsNull(evaluation.RecommendedTag,
                      "Nothing may be recommended without publication times");
        Assert.AreSequenceEqual(["24.10", "26.04", "25.10", "25.04"],
                                [.. evaluation.Candidates.Select(candidate => candidate.Tag)],
                                "The in-line successors must come first, then the higher majors highest first");
    }

    /// <summary>
    /// Verify the real ubuntu sample is up to date with the probed publication times
    /// </summary>
    [TestMethod]
    [TestCategory("AC8")]
    public void UpdateDetectionServiceUbuntuReleaseWithTimesReturnsUpToDate()
    {
        var evaluation = EvaluateUbuntu(CreateUbuntuTags(true));

        AssertUpToDateWithoutRecommendation(evaluation, "No newer version was found in the 24.x version line", null);
    }

    /// <summary>
    /// Verify a version line tag republished under a new digest stays a republished alias although a newer line exists
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void UpdateDetectionServiceVersionLineTagWithChangedDigestReturnsRepublishedTag()
    {
        var evaluation = EvaluateVersionLine(CreateService(),
                                             "19.0-trixie",
                                             [
                                                 CreateLineTag("19.0-trixie", "sha256:new", 1),
                                                 CreateLineTag("19.1-trixie", "sha256:191", 2),
                                             ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "A republished alias must be an available update");
        Assert.AreEqual("Update available",
                        evaluation.Summary,
                        "The summary must be the one of a changed digest, not of a newer line");
        Assert.AreEqual("19.0-trixie",
                        evaluation.RecommendedTag,
                        "The republished tag itself must be recommended, never the newer line");
        Assert.AreEqual("sha256:new",
                        evaluation.RecommendedDigest,
                        "The registry digest of the republished tag must be reported");
    }

    /// <summary>
    /// Verify a version line tag whose running digest matches a semantic tag of its line follows the resolved version
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void UpdateDetectionServiceVersionLineTagWithPatchTagUsesResolvedVersion()
    {
        var evaluation = EvaluateVersionLine(CreateService(),
                                             "1.27-alpine",
                                             [
                                                 CreateLineTag("1.27-alpine", RunningDigest, 0),
                                                 CreateLineTag("1.27.3-alpine", RunningDigest, 0),
                                                 CreateLineTag("1.27.4-alpine", "sha256:1274", 1),
                                                 CreateLineTag("1.28-alpine", "sha256:128", 2),
                                             ]);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        evaluation.Status,
                        "A newer patch of the resolved version must be an available update");
        Assert.AreEqual("1.27.4-alpine",
                        evaluation.RecommendedTag,
                        "The patch successor of the resolved version must win, so rule 7 must not recommend the next line");
        Assert.Contains("1.27.3-alpine",
                        evaluation.Candidates.Select(candidate => candidate.Tag),
                        "The resolved current version must be listed as a candidate");
    }

    /// <summary>
    /// Verify a version line tag with an unknown running digest needs a review
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void UpdateDetectionServiceVersionLineTagWithUnknownDigestReturnsNeedsReview()
    {
        var evaluation = CreateService().Evaluate(new ImageReference
                                                  {
                                                      Registry = "docker.io",
                                                      Repository = "library/postgres",
                                                      Tag = "19.0-trixie",
                                                  },
                                                  [
                                                      CreateLineTag("19.0-trixie", RunningDigest, 0),
                                                      CreateLineTag("19.1-trixie", "sha256:191", 1),
                                                  ]);

        Assert.AreEqual(UpdateEvaluationStatus.NeedsReview,
                        evaluation.Status,
                        "An unknown running digest must need a review, never a rule 7 recommendation");
        Assert.AreEqual("Alternative tags are available and require manual review",
                        evaluation.Summary,
                        "The summary must be the one of the review rule");
        Assert.IsNull(evaluation.RecommendedTag,
                      "Nothing may be recommended for an unknown running digest");
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Create an update detection service with the default scanning options
    /// </summary>
    /// <returns>Update detection service</returns>
    private static UpdateDetectionService CreateService()
    {
        return CreateService(new ScanningOptions());
    }

    /// <summary>
    /// Create an update detection service with the given scanning options
    /// </summary>
    /// <param name="scanningOptions">Scanning options</param>
    /// <returns>Update detection service</returns>
    private static UpdateDetectionService CreateService(ScanningOptions scanningOptions)
    {
        return CreateService(scanningOptions, CreateClock(_fixedNow));
    }

    /// <summary>
    /// Create an update detection service with the given scanning options and clock
    /// </summary>
    /// <param name="scanningOptions">Scanning options</param>
    /// <param name="timeProvider">Clock</param>
    /// <returns>Update detection service</returns>
    private static UpdateDetectionService CreateService(ScanningOptions scanningOptions, TimeProvider timeProvider)
    {
        var options = new DockerUpdateGuardOptions
                      {
                          Scanning = scanningOptions,
                      };

        return new UpdateDetectionService(new TestOptionsMonitor<DockerUpdateGuardOptions>(options), timeProvider);
    }

    /// <summary>
    /// Create a clock that answers a fixed instant
    /// </summary>
    /// <param name="now">Instant the clock answers</param>
    /// <returns>Clock</returns>
    private static TimeProvider CreateClock(DateTimeOffset now)
    {
        var clock = Substitute.For<TimeProvider>();

        clock.GetUtcNow().Returns(now);

        return clock;
    }

    /// <summary>
    /// Create a publication timestamp relative to the fixed clock instant
    /// </summary>
    /// <param name="offsetDays">Offset in days</param>
    /// <returns>Publication timestamp</returns>
    private static DateTimeOffset CreateRelativeTimestamp(int offsetDays)
    {
        return _fixedNow.AddDays(offsetDays);
    }

    /// <summary>
    /// Evaluate a year-prefixed current tag against registry tags
    /// </summary>
    /// <param name="currentTag">Current tag</param>
    /// <param name="currentDigest">Running image digest</param>
    /// <param name="tags">Registry tags</param>
    /// <returns>Evaluation result</returns>
    private static UpdateEvaluationResult EvaluateCalendarTag(string currentTag, string? currentDigest, IReadOnlyList<DockerHubTagData> tags)
    {
        var service = CreateService();

        return service.Evaluate(new ImageReference
                                {
                                    Registry = "registry.example.com",
                                    Repository = "example/app",
                                    Tag = currentTag,
                                    Digest = currentDigest,
                                },
                                tags);
    }

    /// <summary>
    /// Evaluate the semantic version 1.4.0 against registry tags
    /// </summary>
    /// <param name="service">Update detection service</param>
    /// <param name="tags">Registry tags</param>
    /// <returns>Evaluation result</returns>
    private static UpdateEvaluationResult EvaluateMajorUpgrade(UpdateDetectionService service, IReadOnlyList<DockerHubTagData> tags)
    {
        return service.Evaluate(new ImageReference
                                {
                                    Registry = "docker.io",
                                    Repository = "example/app",
                                    Tag = "1.4.0",
                                    Digest = "sha256:140",
                                },
                                tags);
    }

    /// <summary>
    /// Create registry tag data
    /// </summary>
    /// <param name="tag">Tag</param>
    /// <param name="digest">Digest</param>
    /// <param name="publishedAtUtc">Publication time</param>
    /// <returns>Tag data</returns>
    private static DockerHubTagData CreateTagData(string tag, string digest, DateTimeOffset publishedAtUtc)
    {
        return new DockerHubTagData
               {
                   Tag = tag,
                   Digest = digest,
                   PublishedAtUtc = publishedAtUtc,
               };
    }

    /// <summary>
    /// Create tag data with a publication time relative to the base time of the version line tests
    /// </summary>
    /// <param name="tag">Tag</param>
    /// <param name="digest">Digest</param>
    /// <param name="dayOffset">Days after the base time, or null for an unknown publication time</param>
    /// <returns>Tag data</returns>
    private static DockerHubTagData CreateLineTag(string tag, string digest, int? dayOffset)
    {
        return new DockerHubTagData
               {
                   Tag = tag,
                   Digest = digest,
                   PublishedAtUtc = dayOffset is null
                                        ? null
                                        : _lineBaseTime.AddDays(dayOffset.Value),
               };
    }

    /// <summary>
    /// Evaluate a current tag of the running digest <see cref="RunningDigest"/> against registry tags
    /// </summary>
    /// <param name="service">Update detection service</param>
    /// <param name="currentTag">Current tag</param>
    /// <param name="tags">Registry tags</param>
    /// <returns>Evaluation result</returns>
    private static UpdateEvaluationResult EvaluateVersionLine(UpdateDetectionService service, string currentTag, IReadOnlyList<DockerHubTagData> tags)
    {
        return service.Evaluate(new ImageReference
                                {
                                    Registry = "docker.io",
                                    Repository = "library/postgres",
                                    Tag = currentTag,
                                    Digest = RunningDigest,
                                },
                                tags);
    }

    /// <summary>
    /// Assert an up-to-date result without a recommendation and without candidates
    /// </summary>
    /// <param name="evaluation">Evaluation result</param>
    /// <param name="summary">Expected summary</param>
    /// <param name="details">Expected details, or null for none</param>
    private static void AssertUpToDateWithoutRecommendation(UpdateEvaluationResult evaluation, string summary, string? details)
    {
        Assert.AreEqual(UpdateEvaluationStatus.UpToDate,
                        evaluation.Status,
                        "The result must be up to date");
        Assert.AreEqual(summary,
                        evaluation.Summary,
                        "The summary must state the evaluated line");
        Assert.AreEqual(details,
                        evaluation.Details,
                        "The details must match the expectation");
        Assert.IsNull(evaluation.RecommendedTag,
                      "No tag may be recommended");
        Assert.IsNull(evaluation.RecommendedDigest,
                      "No digest may be recommended");
        Assert.IsEmpty(evaluation.Candidates,
                       "No candidate may be listed");
    }

    /// <summary>
    /// Create the tags of the issue's first example: PostgreSQL 19.0-trixie with its aliases and other families
    /// </summary>
    /// <param name="timed">Whether the tags carry a publication time</param>
    /// <returns>Registry tags</returns>
    private static List<DockerHubTagData> CreateIssueSampleTags(bool timed)
    {
        int? dayOffset = timed ? 0 : null;

        return [
                   CreateLineTag("19.0-trixie", RunningDigest, dayOffset),
                   CreateLineTag("19-trixie", RunningDigest, dayOffset),
                   CreateLineTag("19.0", RunningDigest, dayOffset),
                   CreateLineTag("trixie", RunningDigest, dayOffset),
                   CreateLineTag("latest", RunningDigest, dayOffset),
                   CreateLineTag("19.0-alpine", "sha256:alpine", dayOffset),
                   CreateLineTag("19.0-bookworm", "sha256:bookworm", dayOffset),
                   CreateLineTag("15", "sha256:15", dayOffset),
                   CreateLineTag("15-alpine", "sha256:15alpine", dayOffset),
               ];
    }

    /// <summary>
    /// Create the current tag with only higher majors of its family after it
    /// </summary>
    /// <param name="timed">Whether the tags carry a publication time</param>
    /// <returns>Registry tags</returns>
    private static List<DockerHubTagData> CreateHigherMajorTags(bool timed)
    {
        return [
                   CreateLineTag("19.0-trixie", RunningDigest, timed ? 0 : null),
                   CreateLineTag("20.0-trixie", "sha256:200", timed ? 1 : null),
                   CreateLineTag("20.1-trixie", "sha256:201", timed ? 2 : null),
                   CreateLineTag("21.0-trixie", "sha256:210", timed ? 3 : null),
               ];
    }

    /// <summary>
    /// Evaluate the running ubuntu 24.04 against registry tags
    /// </summary>
    /// <param name="tags">Registry tags</param>
    /// <returns>Evaluation result</returns>
    private static UpdateEvaluationResult EvaluateUbuntu(IReadOnlyList<DockerHubTagData> tags)
    {
        return CreateService().Evaluate(new ImageReference
                                        {
                                            Registry = "docker.io",
                                            Repository = "library/ubuntu",
                                            Tag = "24.04",
                                            Digest = "sha256:b70dd3c4c010",
                                        },
                                        tags);
    }

    /// <summary>
    /// Create the ubuntu tags of the probe of 2026-12-19 (digests shortened to twelve characters)
    /// </summary>
    /// <param name="timed">Whether the tags carry their probed publication time</param>
    /// <returns>Registry tags</returns>
    private static List<DockerHubTagData> CreateUbuntuTags(bool timed)
    {
        return [
                   CreateUbuntuTag("24.04", "sha256:b70dd3c4c010", new DateTimeOffset(2026, 12, 16, 07, 04, 36, TimeSpan.Zero), timed),
                   CreateUbuntuTag("noble", "sha256:b70dd3c4c010", new DateTimeOffset(2026, 12, 16, 07, 04, 17, TimeSpan.Zero), timed),
                   CreateUbuntuTag("24.10", "sha256:cdf755952ed1", new DateTimeOffset(2025, 07, 02, 11, 04, 21, TimeSpan.Zero), timed),
                   CreateUbuntuTag("25.04", "sha256:27771fb7b40a", new DateTimeOffset(2025, 10, 13, 08, 04, 17, TimeSpan.Zero), timed),
                   CreateUbuntuTag("25.10", "sha256:7cc5e35f6567", new DateTimeOffset(2026, 06, 19, 16, 04, 14, TimeSpan.Zero), timed),
                   CreateUbuntuTag("26.04", "sha256:a8417def3fc3", new DateTimeOffset(2026, 12, 03, 07, 04, 30, TimeSpan.Zero), timed),
                   CreateUbuntuTag("latest", "sha256:a8417def3fc3", new DateTimeOffset(2026, 12, 03, 07, 04, 17, TimeSpan.Zero), timed),
               ];
    }

    /// <summary>
    /// Create an ubuntu tag with or without its publication time
    /// </summary>
    /// <param name="tag">Tag</param>
    /// <param name="digest">Digest</param>
    /// <param name="publishedAtUtc">Probed publication time</param>
    /// <param name="timed">Whether the publication time is kept</param>
    /// <returns>Tag data</returns>
    private static DockerHubTagData CreateUbuntuTag(string tag, string digest, DateTimeOffset publishedAtUtc, bool timed)
    {
        return new DockerHubTagData
               {
                   Tag = tag,
                   Digest = digest,
                   PublishedAtUtc = timed ? publishedAtUtc : null,
               };
    }

    #endregion // Static methods
}