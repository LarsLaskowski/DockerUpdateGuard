using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Images.Enums;
using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="PinnedUpdateEvaluator"/>
/// </summary>
[TestClass]
public class PinnedUpdateEvaluatorTests
{
    #region Constants

    /// <summary>
    /// Summary of the evaluation without the pin
    /// </summary>
    private const string UnpinnedSummary = "Newer tag '1.2.0' is available";

    /// <summary>
    /// Maximum number of candidates passed to the evaluator
    /// </summary>
    private const int MaximumCandidateCount = 50;

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify a running digest equal to the registry digest is up to date, whatever digest is stored with the pin
    /// </summary>
    /// <param name="runningDigest">Running digest</param>
    /// <param name="registryDigest">Registry digest of the pinned tag</param>
    /// <param name="storedDigest">Digest stored with the pin</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("sha256:new", "sha256:new", "sha256:new")]
    [DataRow("sha256:new", "sha256:new", "sha256:old")]
    [DataRow(" SHA256:NEW ", "sha256:new", "sha256:new")]
    public void PinnedUpdateEvaluatorRunningRegistryDigestIsUpToDate(string runningDigest, string registryDigest, string storedDigest)
    {
        var pin = PinTestData.CreatePin("1.5.0", storedDigest, registryDigest);

        var result = Evaluate(PinTestData.CreateImage("1.0.0", runningDigest), pin);

        AssertRunningPinnedTag(result);
    }

    /// <summary>
    /// Verify the pinned digest is compared when the registry reports no digest
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void PinnedUpdateEvaluatorRunningPinnedDigestWithoutRegistryDigestIsUpToDate()
    {
        var pin = PinTestData.CreatePin("1.5.0", "sha256:pin", null);

        var result = Evaluate(PinTestData.CreateImage("1.0.0", "sha256:pin"), pin);

        AssertRunningPinnedTag(result);
    }

    /// <summary>
    /// Verify an unknown running digest never matches the pin
    /// </summary>
    /// <param name="digest">Registry and stored digest of the pinned tag</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("sha256:pin")]
    [DataRow(null)]
    public void PinnedUpdateEvaluatorUnknownRunningDigestIsUpdateTarget(string? digest)
    {
        var pin = PinTestData.CreatePin("1.5.0", digest, digest);

        var result = Evaluate(PinTestData.CreateImage("1.0.0", null), pin);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        result.Status,
                        "An unknown running digest cannot prove that the pinned tag is running");
        Assert.AreEqual("1.5.0",
                        result.RecommendedTag,
                        "The pinned tag must stay the target when the running digest is unknown");
    }

    /// <summary>
    /// Verify the pinned digest is recommended when the registry reports none, and no candidate exists without any digest
    /// </summary>
    /// <param name="storedDigest">Digest stored with the pin</param>
    /// <param name="expectedFirstCandidate">Expected first candidate tag</param>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("sha256:pin", "1.5.0")]
    [DataRow(null, "1.2.0")]
    public void PinnedUpdateEvaluatorMissingRegistryDigestRecommendsPinnedDigest(string? storedDigest, string expectedFirstCandidate)
    {
        var pin = PinTestData.CreatePin("1.5.0", storedDigest, null);

        var result = Evaluate(PinTestData.CreateImage("1.0.0", "sha256:run"), pin);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        result.Status,
                        "A tag without a registry digest cannot have moved");
        Assert.AreEqual("1.5.0",
                        result.RecommendedTag,
                        "The pinned tag must be recommended");
        Assert.AreEqual(storedDigest,
                        result.RecommendedDigest,
                        "The pinned digest is the target when the registry reports none");
        Assert.AreEqual(expectedFirstCandidate,
                        result.Candidates[0].Tag,
                        "A pinned target without any digest must not become a candidate");
    }

    /// <summary>
    /// Verify the downgrade note appears exactly when the pinned tag orders below the running one
    /// </summary>
    /// <param name="runningTag">Running tag</param>
    /// <param name="runningDigest">Running digest</param>
    /// <param name="pinnedTag">Pinned tag</param>
    /// <param name="pinnedDigest">Registry digest of the pinned tag</param>
    /// <param name="expectedDetails">Expected details</param>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("16.4.0", "sha256:a", "16.3.0", "sha256:b", "Pinned by the user on 2026-03-03. This is a downgrade from '16.4.0'")]
    [DataRow("16.4", "sha256:a", "16.3", "sha256:b", "Pinned by the user on 2026-03-03. This is a downgrade from '16.4'")]
    [DataRow("latest", "sha256:run", "16.3.1", "sha256:pin", "Pinned by the user on 2026-03-03. This is a downgrade from 'latest'")]
    [DataRow("16.4.2", "sha256:run", "lts", "sha256:pin", "Pinned by the user on 2026-03-03. This is a downgrade from '16.4.2'")]
    [DataRow("2026-05", "sha256:a", "2025-05", "sha256:b", "Pinned by the user on 2026-03-03. This is a downgrade from '2026-05'")]
    [DataRow("16.3.0", "sha256:a", "16.4.0", "sha256:b", "Pinned by the user on 2026-03-03")]
    [DataRow("16.4-alpine", "sha256:a", "16.3-bookworm", "sha256:b", "Pinned by the user on 2026-03-03")]
    [DataRow("16.4.2", "sha256:run", "stable", "sha256:stable", "Pinned by the user on 2026-03-03")]
    [DataRow("edge", "sha256:edge", "16.3.1", "sha256:pin", "Pinned by the user on 2026-03-03")]
    [DataRow("2022-CU12-ubuntu-20.04", "sha256:a", "2019-CU12-ubuntu-20.04", "sha256:b", "Pinned by the user on 2026-03-03")]
    public void PinnedUpdateEvaluatorDowngradeNoteFollowsOrdering(string runningTag,
                                                                  string runningDigest,
                                                                  string pinnedTag,
                                                                  string pinnedDigest,
                                                                  string expectedDetails)
    {
        var pin = PinTestData.CreatePin(pinnedTag, pinnedDigest, pinnedDigest);
        pin.PinnedAtUtc = new DateTimeOffset(2026, 03, 04, 01, 00, 00, TimeSpan.FromHours(2));

        var result = PinnedUpdateEvaluator.Evaluate(PinTestData.CreateImage(runningTag, runningDigest),
                                                    [
                                                        PinTestData.CreateTag("latest", "sha256:run"),
                                                        PinTestData.CreateTag("16.4.2", "sha256:run"),
                                                        PinTestData.CreateTag("16.3.1", "sha256:pin"),
                                                    ],
                                                    pin,
                                                    CreateUnpinnedResult(),
                                                    MaximumCandidateCount);

        Assert.AreEqual(expectedDetails,
                        result.Details,
                        "The details carry the UTC pin date and the downgrade note only for a lower pinned version");
    }

    /// <summary>
    /// Verify the pinned target leads the candidates and every candidate states its own reason
    /// </summary>
    /// <param name="storedDigest">Digest stored with the pin</param>
    /// <param name="expectedSummary">Expected summary of the pinned evaluation</param>
    [TestMethod]
    [TestCategory("AC7")]
    [DataRow("sha256:pin", "Pinned tag '1.5.0' is the update target")]
    [DataRow(null, "Pinned tag '1.5.0' is the update target")]
    [DataRow("sha256:old", "Pinned tag '1.5.0' now points to a different digest")]
    public void PinnedUpdateEvaluatorCandidatesStartWithPinnedTarget(string? storedDigest, string expectedSummary)
    {
        var pin = PinTestData.CreatePin("1.5.0", storedDigest, "sha256:pin");

        var result = Evaluate(PinTestData.CreateImage("1.0.0", "sha256:run"), pin);

        Assert.IsTrue(result.IsPinned, "A result evaluated with a pin must be marked as pinned");
        Assert.AreSequenceEqual(["1.5.0", "1.2.0", "1.1.0"],
                                [.. result.Candidates.Select(candidate => candidate.Tag)],
                                "The pinned target must come first, then the candidates of the normal evaluation");
        Assert.AreSequenceEqual([expectedSummary, UnpinnedSummary, UnpinnedSummary],
                                [.. result.Candidates.Select(candidate => candidate.Reason)],
                                "Every candidate must state the reason why it is listed");
        Assert.AreSequenceEqual(["sha256:pin", "sha256:120", "sha256:110"],
                                [.. result.Candidates.Select(candidate => candidate.Digest)],
                                "Every candidate must keep its digest, the pinned one the registry digest");
    }

    /// <summary>
    /// Verify a pinned tag that the normal evaluation lists appears once and the list keeps its limit
    /// </summary>
    /// <param name="pinnedTag">Pinned tag</param>
    /// <param name="expectedLastTag">Expected last candidate</param>
    [TestMethod]
    [TestCategory("AC7")]
    [DataRow("t10", "t49")]
    [DataRow("pin", "t48")]
    public void PinnedUpdateEvaluatorCandidatesHoldPinnedTagOnceAndAtMostFifty(string pinnedTag, string expectedLastTag)
    {
        var unpinnedResult = CreateUnpinnedResult();
        unpinnedResult.Candidates = [
                                        .. Enumerable.Range(0, MaximumCandidateCount)
                                                     .Select(index => new UpdateCandidateData
                                                                      {
                                                                          Tag = $"t{index}",
                                                                          Digest = $"sha256:{index}",
                                                                      })
                                    ];

        var result = PinnedUpdateEvaluator.Evaluate(PinTestData.CreateImage("1.0.0", "sha256:run"),
                                                    [],
                                                    PinTestData.CreatePin(pinnedTag, null, "sha256:pin"),
                                                    unpinnedResult,
                                                    MaximumCandidateCount);

        Assert.HasCount(MaximumCandidateCount, result.Candidates, "The candidate list must keep its limit");
        Assert.AreEqual(pinnedTag, result.Candidates[0].Tag, "The pinned target must come first");
        Assert.ContainsSingle(candidate => candidate.Tag == pinnedTag,
                              result.Candidates,
                              "The pinned tag must be listed only once");
        Assert.AreEqual(expectedLastTag,
                        result.Candidates[^1].Tag,
                        "Only the candidates beyond the limit may be dropped");
    }

    /// <summary>
    /// Verify a listing without any tag still applies the pin and lists only the pinned target
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void PinnedUpdateEvaluatorEmptyListingHoldsOnlyPinnedTarget()
    {
        var image = PinTestData.CreateImage("1.0.0", "sha256:run");
        var unpinnedResult = PinTestData.CreateService().Evaluate(image, []);

        var result = PinnedUpdateEvaluator.Evaluate(image,
                                                    [],
                                                    PinTestData.CreatePin("1.5.0", "sha256:pin", "sha256:pin"),
                                                    unpinnedResult,
                                                    MaximumCandidateCount);

        Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                        result.Status,
                        "The pin rules must apply without any listed tag");
        Assert.AreSequenceEqual(["1.5.0"],
                                [.. result.Candidates.Select(candidate => candidate.Tag)],
                                "The pinned target must be the only candidate");
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Evaluate a pin without listed tags against a result of the normal evaluation with two candidates
    /// </summary>
    /// <param name="image">Running image</param>
    /// <param name="pin">Pin</param>
    /// <returns>Evaluation result</returns>
    private static UpdateEvaluationResult Evaluate(ImageReference image, UpdatePinData pin)
    {
        return PinnedUpdateEvaluator.Evaluate(image,
                                              [],
                                              pin,
                                              CreateUnpinnedResult(),
                                              MaximumCandidateCount);
    }

    /// <summary>
    /// Create a result of the evaluation without a pin
    /// </summary>
    /// <returns>Evaluation result</returns>
    private static UpdateEvaluationResult CreateUnpinnedResult()
    {
        return new UpdateEvaluationResult
               {
                   Status = UpdateEvaluationStatus.UpdateAvailable,
                   Summary = UnpinnedSummary,
                   RecommendedTag = "1.2.0",
                   RecommendedDigest = "sha256:120",
                   Candidates = [
                                    new UpdateCandidateData
                                    {
                                        Tag = "1.2.0",
                                        Digest = "sha256:120",
                                    },
                                    new UpdateCandidateData
                                    {
                                        Tag = "1.1.0",
                                        Digest = "sha256:110",
                                    },
                                ],
               };
    }

    /// <summary>
    /// Assert the result of a container that runs its pinned tag
    /// </summary>
    /// <param name="result">Evaluation result</param>
    private static void AssertRunningPinnedTag(UpdateEvaluationResult result)
    {
        Assert.AreEqual(UpdateEvaluationStatus.UpToDate, result.Status, "Running the pinned tag is up to date");
        Assert.AreEqual("Running the pinned tag '1.5.0'", result.Summary, "The summary must name the pinned tag");
        Assert.IsNull(result.Details, "Running the pinned tag needs no details");
        Assert.IsNull(result.RecommendedTag, "Nothing is recommended while the pinned tag is running");
        Assert.IsNull(result.RecommendedDigest, "Nothing is recommended while the pinned tag is running");
        Assert.IsEmpty(result.Candidates, "No candidate is stored while the pinned tag is running");
        Assert.IsTrue(result.IsPinned, "A result evaluated with a pin must be marked as pinned");
    }

    #endregion // Static methods
}