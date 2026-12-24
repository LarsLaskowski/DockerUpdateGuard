using System.Text.Json;

using DockerUpdateGuard.DockerHub;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Images.Enums;
using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the pinned evaluation of <see cref="UpdateDetectionService"/>
/// </summary>
[TestClass]
public class UpdateDetectionServicePinTests
{
    #region Methods

    /// <summary>
    /// Verify the pinned tag is the target although the normal evaluation prefers another tag or defers the major
    /// </summary>
    /// <param name="withInLineSuccessor">Whether the registry also lists a successor in the current major</param>
    /// <param name="expectedCandidates">Expected candidate tags, comma separated</param>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow(true, "2.0.0,1.1.0")]
    [DataRow(false, "2.0.0")]
    public void UpdateDetectionServicePinnedIgnoresMajorUpgradePolicy(bool withInLineSuccessor, string expectedCandidates)
    {
        List<DockerHubTagData> tags = [
                                          PinTestData.CreateTag("1.0.0", "sha256:run"),
                                          PinTestData.CreateTag("2.0.0", "sha256:200", 31),
                                      ];

        tags.AddRange(Enumerable.Repeat(PinTestData.CreateTag("1.1.0", "sha256:110", 2), withInLineSuccessor ? 1 : 0));

        var result = PinTestData.CreateService().Evaluate(PinTestData.CreateImage("1.0.0", "sha256:run"),
                                                          tags,
                                                          PinTestData.CreatePin("2.0.0", "sha256:200", "sha256:200"));

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable, result.Status, "The pinned tag is the update target");
        Assert.AreEqual("Pinned tag '2.0.0' is the update target", result.Summary, "The summary must name the pinned tag");
        Assert.AreEqual("Pinned by the user on 2026-03-04", result.Details, "A higher pinned version is no downgrade");
        Assert.AreEqual("2.0.0", result.RecommendedTag, "The major-upgrade policy must not restrict a pin");
        Assert.AreEqual("sha256:200", result.RecommendedDigest, "The registry digest must be recommended");
        Assert.AreSequenceEqual(expectedCandidates.Split(','),
                                [.. result.Candidates.Select(candidate => candidate.Tag)],
                                "The pinned target must lead the candidates of the normal evaluation");
        Assert.IsTrue(result.IsPinned, "A result evaluated with a pin must be marked as pinned");
    }

    /// <summary>
    /// Verify a pinned older tag that the listing lacks is recommended with the downgrade note
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    [TestCategory("AC3")]
    public void UpdateDetectionServicePinnedOlderTagRecommendsDowngrade()
    {
        var result = PinTestData.CreateService().Evaluate(PinTestData.CreateImage("16.4", "sha256:run"),
                                                          CreateVersionLineTags(),
                                                          PinTestData.CreatePin("16.3", "sha256:163", "sha256:163"));

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable, result.Status, "A pin may point to an older version");
        Assert.AreEqual("16.3", result.RecommendedTag, "The older pinned tag must be recommended");
        Assert.AreEqual("sha256:163", result.RecommendedDigest, "The registry digest must be recommended");
        Assert.AreEqual("Pinned by the user on 2026-03-04. This is a downgrade from '16.4'",
                        result.Details,
                        "A lower pinned version must be called a downgrade");
    }

    /// <summary>
    /// Verify a pinned tag of another variant family is the target without a downgrade note
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    [TestCategory("AC3")]
    public void UpdateDetectionServicePinnedOtherVariantIsUpdateTarget()
    {
        var result = PinTestData.CreateService().Evaluate(PinTestData.CreateImage("16.4.0-bookworm", "sha256:run"),
                                                          [PinTestData.CreateTag("16.4.0-bookworm", "sha256:run")],
                                                          PinTestData.CreatePin("15.0.0-alpine", "sha256:alpine", "sha256:alpine"));

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable, result.Status, "The variant family must not restrict a pin");
        Assert.AreEqual("15.0.0-alpine", result.RecommendedTag, "The pinned tag must be recommended");
        Assert.AreEqual("Pinned by the user on 2026-03-04", result.Details, "Other variants are not ordered");
    }

    /// <summary>
    /// Verify a republished pinned tag needs a review that names both digests
    /// </summary>
    /// <param name="runningDigest">Running digest</param>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("sha256:run")]
    [DataRow("sha256:old")]
    public void UpdateDetectionServicePinnedTagWithMovedDigestNeedsReview(string runningDigest)
    {
        var result = PinTestData.CreateService().Evaluate(PinTestData.CreateImage("16.4", runningDigest),
                                                          [PinTestData.CreateTag("16.4", runningDigest)],
                                                          PinTestData.CreatePin("16.3", "sha256:old", "sha256:new"));

        Assert.AreEqual(UpdateEvaluationStatus.NeedsReview, result.Status, "A moved tag must be reviewed");
        Assert.AreEqual("Pinned tag '16.3' now points to a different digest", result.Summary, "The summary must name the pinned tag");
        Assert.AreEqual("The pinned digest was 'sha256:old', the registry now reports 'sha256:new'. Pin the tag again to confirm the new digest",
                        result.Details,
                        "The details must name both digests and ask to pin again");
        Assert.AreEqual("16.3", result.RecommendedTag, "The pinned tag stays the recommendation");
        Assert.AreEqual("sha256:new", result.RecommendedDigest, "The new digest must be recommended");
        Assert.AreEqual("sha256:new", result.Candidates[0].Digest, "The candidate to pin again must carry the new digest");
        Assert.IsTrue(result.IsPinned, "A result evaluated with a pin must be marked as pinned");
    }

    /// <summary>
    /// Verify a deleted pinned tag needs a review without a recommendation, also while its pinned digest is running
    /// </summary>
    /// <param name="runningDigest">Running digest</param>
    [TestMethod]
    [TestCategory("AC5")]
    [TestCategory("AC7")]
    [DataRow("sha256:run")]
    [DataRow("sha256:pin")]
    public void UpdateDetectionServicePinnedTagMissingNeedsReview(string runningDigest)
    {
        var service = PinTestData.CreateService();
        var image = PinTestData.CreateImage("16.4", runningDigest);
        var tags = CreateVersionLineTags(runningDigest);
        var unpinned = service.Evaluate(image, tags);
        var pin = PinTestData.CreatePin("16.3", "sha256:pin", null);
        pin.RegistryTag = null;

        var result = service.Evaluate(image, tags, pin);

        Assert.AreEqual(UpdateEvaluationStatus.NeedsReview, result.Status, "A deleted pinned tag must be reviewed");
        Assert.AreEqual("Pinned tag '16.3' is no longer available in the registry", result.Summary, "The summary must name the pinned tag");
        Assert.AreEqual("Clear or change the pin", result.Details, "The details must say what the user can do");
        Assert.IsNull(result.RecommendedTag, "A deleted tag cannot be recommended");
        Assert.IsNull(result.RecommendedDigest, "A deleted tag cannot be recommended");
        Assert.IsNotEmpty(unpinned.Candidates, "The arrangement needs candidates of the normal evaluation");
        Assert.AreSequenceEqual([.. unpinned.Candidates.Select(candidate => candidate.Tag)],
                                [.. result.Candidates.Select(candidate => candidate.Tag)],
                                "The candidates of the normal evaluation must stay available");
        Assert.AreSequenceEqual([.. unpinned.Candidates.Select(_ => unpinned.Summary)],
                                [.. result.Candidates.Select(candidate => candidate.Reason)],
                                "The candidates must state the reason of the normal evaluation");
        Assert.IsTrue(result.IsPinned, "A result evaluated with a pin must be marked as pinned");
    }

    /// <summary>
    /// Verify an evaluation without a pin equals the evaluation of the two-argument overload
    /// </summary>
    /// <param name="runningTag">Running tag</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow("16.4")]
    [DataRow("latest")]
    public void UpdateDetectionServiceWithoutPinMatchesUnpinnedEvaluation(string runningTag)
    {
        var service = PinTestData.CreateService();
        var image = PinTestData.CreateImage(runningTag, "sha256:run");
        var tags = CreateVersionLineTags();
        var expected = JsonSerializer.Serialize(service.Evaluate(image, tags));

        var result = service.Evaluate(image, tags, null);

        Assert.AreEqual(expected,
                        JsonSerializer.Serialize(result),
                        "Without a pin the result must be identical to the normal evaluation");
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Create the running version line tag and its successor
    /// </summary>
    /// <param name="runningDigest">Digest of the running tag</param>
    /// <returns>Registry tags</returns>
    private static List<DockerHubTagData> CreateVersionLineTags(string runningDigest = "sha256:run")
    {
        return [
                   PinTestData.CreateTag("16.4", runningDigest),
                   PinTestData.CreateTag("16.5", "sha256:165", 2),
               ];
    }

    #endregion // Static methods
}