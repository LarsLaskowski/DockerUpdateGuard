using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Images.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="VersionTagResolutionHelper"/>
/// </summary>
[TestClass]
public class VersionTagResolutionHelperTests
{
    #region Methods

    /// <summary>
    /// Verify latest alias resolution only uses strict numeric version tags
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperResolveAliasVersionTagIgnoresNonNumericSuffixTags()
    {
        var resolvedTag = VersionTagResolutionHelper.ResolveAliasVersionTag("latest",
                                                                            "sha256:current",
                                                                            [
                                                                                new VersionTagCandidateData
                                                                                {
                                                                                    Tag = "latest",
                                                                                    Digest = "sha256:current",
                                                                                },
                                                                                new VersionTagCandidateData
                                                                                {
                                                                                    Tag = "1.2-alpine",
                                                                                    Digest = "sha256:current",
                                                                                },
                                                                                new VersionTagCandidateData
                                                                                {
                                                                                    Tag = "1.2.3",
                                                                                    Digest = "sha256:current",
                                                                                },
                                                                            ]);

        Assert.AreEqual("1.2.3",
                        resolvedTag,
                        "Alias resolution must ignore non-numeric suffix tags and only use strict numeric version tags");
    }

    /// <summary>
    /// Verify display version tags include supported year-prefixed tags
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperResolveDisplayVersionTagReturnsYearPrefixedTag()
    {
        var displayTag = VersionTagResolutionHelper.ResolveDisplayVersionTag("2019-release42-build7",
                                                                             "sha256:update",
                                                                             []);

        Assert.AreEqual("2019-release42-build7",
                        displayTag,
                        "Display-version resolution must keep supported year-prefixed tags");
    }

    /// <summary>
    /// Verify MCR aliases resolve to exact tags from the same variant family
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperResolveAliasVersionTagKeepsSameMcrVariantFamily()
    {
        var resolvedTag = VersionTagResolutionHelper.ResolveAliasVersionTag("10.0-alpine",
                                                                            "sha256:current",
                                                                            [
                                                                                new VersionTagCandidateData
                                                                                {
                                                                                    Tag = "10.0-alpine",
                                                                                    Digest = "sha256:current",
                                                                                },
                                                                                new VersionTagCandidateData
                                                                                {
                                                                                    Tag = "10.0.7-alpine3.23",
                                                                                    Digest = "sha256:current",
                                                                                    PublishedAtUtc = new DateTimeOffset(2025, 06, 02, 12, 00, 00, TimeSpan.Zero),
                                                                                },
                                                                                new VersionTagCandidateData
                                                                                {
                                                                                    Tag = "10.0.7-jammy",
                                                                                    Digest = "sha256:current",
                                                                                    PublishedAtUtc = new DateTimeOffset(2025, 06, 03, 12, 00, 00, TimeSpan.Zero),
                                                                                },
                                                                            ]);

        Assert.AreEqual("10.0.7-alpine3.23",
                        resolvedTag,
                        "Alias resolution must keep MCR tags within the same variant family when multiple digest-matching exact tags exist");
    }

    /// <summary>
    /// Verify alias resolution prefers digest-matching tags from the running variant family
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperResolveAliasVersionTagPrefersPreferredVariantFamilyCandidate()
    {
        var resolvedTag = VersionTagResolutionHelper.ResolveAliasVersionTag("latest",
                                                                            "sha256:update",
                                                                            [
                                                                                new VersionTagCandidateData
                                                                                {
                                                                                    Tag = "latest",
                                                                                    Digest = "sha256:update",
                                                                                    PublishedAtUtc = new DateTimeOffset(2026, 07, 03, 12, 00, 20, TimeSpan.Zero),
                                                                                },
                                                                                new VersionTagCandidateData
                                                                                {
                                                                                    Tag = "v2.7.6-ls352",
                                                                                    Digest = "sha256:update",
                                                                                    PublishedAtUtc = new DateTimeOffset(2026, 07, 03, 12, 00, 00, TimeSpan.Zero),
                                                                                },
                                                                                new VersionTagCandidateData
                                                                                {
                                                                                    Tag = "2.7.6",
                                                                                    Digest = "sha256:update",
                                                                                    PublishedAtUtc = new DateTimeOffset(2026, 07, 03, 12, 00, 10, TimeSpan.Zero),
                                                                                },
                                                                            ],
                                                                            "v2.7.6-ls350");

        Assert.AreEqual("v2.7.6-ls352",
                        resolvedTag,
                        "Alias resolution must prefer the digest-matching tag from the running variant family over a later-published plain alias");
    }

    /// <summary>
    /// Verify alias resolution prefers the plain version tag over later-published variant tags
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperResolveAliasVersionTagPrefersPlainVersionTagCandidate()
    {
        var resolvedTag = VersionTagResolutionHelper.ResolveAliasVersionTag("latest",
                                                                            "sha256:update",
                                                                            [
                                                                                new VersionTagCandidateData
                                                                                {
                                                                                    Tag = "5.2.3",
                                                                                    Digest = "sha256:update",
                                                                                    PublishedAtUtc = new DateTimeOffset(2026, 07, 04, 10, 40, 54, TimeSpan.Zero),
                                                                                },
                                                                                new VersionTagCandidateData
                                                                                {
                                                                                    Tag = "5.2.3-apache",
                                                                                    Digest = "sha256:update",
                                                                                    PublishedAtUtc = new DateTimeOffset(2026, 07, 04, 10, 40, 57, TimeSpan.Zero),
                                                                                },
                                                                                new VersionTagCandidateData
                                                                                {
                                                                                    Tag = "latest",
                                                                                    Digest = "sha256:update",
                                                                                    PublishedAtUtc = new DateTimeOffset(2026, 07, 04, 10, 41, 14, TimeSpan.Zero),
                                                                                },
                                                                            ]);

        Assert.AreEqual("5.2.3",
                        resolvedTag,
                        "Alias resolution must prefer the plain version tag over a later-published variant tag with the same digest");
    }

    /// <summary>
    /// Verify alias resolution falls back to publication order when no candidate matches the preferred variant family
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperResolveAliasVersionTagFallsBackWhenPreferredVariantFamilyMissing()
    {
        var resolvedTag = VersionTagResolutionHelper.ResolveAliasVersionTag("latest",
                                                                            "sha256:update",
                                                                            [
                                                                                new VersionTagCandidateData
                                                                                {
                                                                                    Tag = "2.7.5",
                                                                                    Digest = "sha256:update",
                                                                                    PublishedAtUtc = new DateTimeOffset(2026, 07, 03, 12, 00, 00, TimeSpan.Zero),
                                                                                },
                                                                                new VersionTagCandidateData
                                                                                {
                                                                                    Tag = "2.7.6",
                                                                                    Digest = "sha256:update",
                                                                                    PublishedAtUtc = new DateTimeOffset(2026, 07, 03, 12, 00, 10, TimeSpan.Zero),
                                                                                },
                                                                            ],
                                                                            "v2.7.6-ls350");

        Assert.AreEqual("2.7.6",
                        resolvedTag,
                        "Alias resolution must fall back to the latest published version tag when no candidate matches the preferred variant family");
    }

    /// <summary>
    /// Verify pre-release increments order numerically instead of comparing equal
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperTryCompareVersionTagsOrdersPreReleaseIncrements()
    {
        var firstComparison = VersionTagResolutionHelper.TryCompareVersionTags("1.2.3-rc1", "1.2.3-rc2", out var rc1ToRc2);
        var secondComparison = VersionTagResolutionHelper.TryCompareVersionTags("1.2.3-rc2", "1.2.3-rc10", out var rc2ToRc10);

        Assert.IsTrue(firstComparison, "Pre-release tags of the same version must be comparable");
        Assert.IsLessThan(0, rc1ToRc2, "'1.2.3-rc1' must order below '1.2.3-rc2'");
        Assert.IsTrue(secondComparison, "Pre-release tags of the same version must be comparable");
        Assert.IsLessThan(0, rc2ToRc10, "'1.2.3-rc2' must order below '1.2.3-rc10' using numeric ordering");
    }

    /// <summary>
    /// Verify the general-availability release ranks above its pre-releases
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperTryCompareVersionTagsRanksReleaseAbovePreRelease()
    {
        var comparable = VersionTagResolutionHelper.TryCompareVersionTags("1.2.3", "1.2.3-rc1", out var comparison);

        Assert.IsTrue(comparable, "A pre-release and its general-availability release must be comparable");
        Assert.IsGreaterThan(0, comparison, "'1.2.3' must order above '1.2.3-rc1'");
    }

    /// <summary>
    /// Verify a pre-release tag is offered an update to its general-availability release
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperIsMatchingVersionLineTagMatchesPreReleaseWithRelease()
    {
        var isMatching = VersionTagResolutionHelper.IsMatchingVersionLineTag("1.2.3-rc1", "1.2.3");

        Assert.IsTrue(isMatching,
                      "A pre-release tag and its general-availability release must belong to the same version line");
    }

    /// <summary>
    /// Verify variant sub-versions of the same family order by their numeric base
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperTryCompareVersionTagsOrdersVariantSubVersions()
    {
        var comparable = VersionTagResolutionHelper.TryCompareVersionTags("1.2.3-alpine3.19", "1.2.3-alpine3.18", out var comparison);

        Assert.IsTrue(comparable, "Tags of the same variant family must be comparable");
        Assert.IsGreaterThan(0, comparison, "'1.2.3-alpine3.19' must order above '1.2.3-alpine3.18'");
    }

    /// <summary>
    /// Verify pre-release detection distinguishes pre-releases, releases and build variants
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperIsPreReleaseVersionTagDetectsPreReleaseTags()
    {
        Assert.IsTrue(VersionTagResolutionHelper.IsPreReleaseVersionTag("1.2.3-rc1"),
                      "'1.2.3-rc1' must be detected as a pre-release tag");
        Assert.IsFalse(VersionTagResolutionHelper.IsPreReleaseVersionTag("1.2.3"),
                       "'1.2.3' must not be detected as a pre-release tag");
        Assert.IsFalse(VersionTagResolutionHelper.IsPreReleaseVersionTag("1.2.3-alpine3.19"),
                       "A build variant such as '1.2.3-alpine3.19' must not be detected as a pre-release tag");
    }

    /// <summary>
    /// Verify a build variant is kept separate from the plain release family
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperTryCompareVersionTagsRejectsCrossVariantComparison()
    {
        var comparable = VersionTagResolutionHelper.TryCompareVersionTags("1.2.3-alpine", "1.2.3", out _);

        Assert.IsFalse(comparable,
                       "A build variant and a plain release must not be treated as the same variant family");
    }

    /// <summary>
    /// Verify an overly long numeric version component is rejected instead of throwing
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperTryParseVersionTagRejectsOverlyLongComponent()
    {
        var parsed = VersionTagResolutionHelper.TryParseVersionTag("99999999999.0.0", out _);

        Assert.IsFalse(parsed, "A version component exceeding Int32 range must not throw and must return false");
    }

    /// <summary>
    /// Verify an overly long numeric version-line component is rejected instead of throwing
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperIsMatchingVersionLineTagRejectsOverlyLongComponent()
    {
        var isMatching = VersionTagResolutionHelper.IsMatchingVersionLineTag("99999999999.0", "1.2.3");

        Assert.IsFalse(isMatching, "A version-line component exceeding Int32 range must not throw and must return false");
    }

    /// <summary>
    /// Verify year-prefixed servicing levels of the same variant family are matched
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperIsMatchingYearPrefixedVariantFamilyMatchesServicingLevels()
    {
        var isMatching = VersionTagResolutionHelper.IsMatchingYearPrefixedVariantFamily("2019-CU32-GDR10-ubuntu-20.04",
                                                                                        "2019-CU33-ubuntu-20.04");

        Assert.IsTrue(isMatching,
                      "Servicing levels of the same year line and operating system must belong to the same variant family");
    }

    /// <summary>
    /// Verify year-prefixed alias tags are kept separate from concrete servicing tags
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperIsMatchingYearPrefixedVariantFamilyRejectsAliasTag()
    {
        var isMatching = VersionTagResolutionHelper.IsMatchingYearPrefixedVariantFamily("2019-CU32-GDR10-ubuntu-20.04",
                                                                                        "2019-latest");

        Assert.IsFalse(isMatching,
                       "A year alias tag must not share the variant family of a concrete servicing tag");
    }

    /// <summary>
    /// Verify year-prefixed tags of different operating systems are kept separate
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperIsMatchingYearPrefixedVariantFamilyRejectsOtherOperatingSystem()
    {
        var isMatching = VersionTagResolutionHelper.IsMatchingYearPrefixedVariantFamily("2019-CU32-ubuntu-20.04",
                                                                                        "2019-CU33-ubuntu-22.04");

        Assert.IsFalse(isMatching,
                       "Servicing tags built on different operating systems must not share a variant family");
    }

    /// <summary>
    /// Verify calendar-style year-prefixed tags stay comparable
    /// </summary>
    [TestMethod]
    public void VersionTagResolutionHelperIsMatchingYearPrefixedVariantFamilyMatchesCalendarTags()
    {
        var isMatching = VersionTagResolutionHelper.IsMatchingYearPrefixedVariantFamily("2024-01-15", "2024-02-01");

        Assert.IsTrue(isMatching,
                      "Calendar-style year-prefixed tags must stay comparable because they carry no variant family");
    }

    /// <summary>
    /// Verify year-prefixed tags of the same year match
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void VersionTagResolutionHelperIsMatchingYearPrefixedLineMatchesSameYear()
    {
        var isMatching = VersionTagResolutionHelper.IsMatchingYearPrefixedLine("2019-CU32-ubuntu-20.04", "2019-CU33-ubuntu-20.04");

        Assert.IsTrue(isMatching,
                      "Year-prefixed tags of the same year must be in the same line");
    }

    /// <summary>
    /// Verify calendar tags of different years match
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void VersionTagResolutionHelperIsMatchingYearPrefixedLineMatchesCalendarTagsAcrossYears()
    {
        var isMatching = VersionTagResolutionHelper.IsMatchingYearPrefixedLine("2024-12-15", "2025-01-05");

        Assert.IsTrue(isMatching,
                      "Calendar tags must be comparable across years");
    }

    /// <summary>
    /// Verify tags of different years with a lettered suffix do not match
    /// </summary>
    /// <param name="tag">Current tag</param>
    /// <param name="candidateTag">Candidate tag</param>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow("2024-12-15", "2025-CU1")]
    [DataRow("2019-CU32", "2022-CU1")]
    public void VersionTagResolutionHelperIsMatchingYearPrefixedLineRejectsLetteredTagsAcrossYears(string tag, string candidateTag)
    {
        var isMatching = VersionTagResolutionHelper.IsMatchingYearPrefixedLine(tag, candidateTag);

        Assert.IsFalse(isMatching,
                       $"A lettered suffix in '{tag}' or '{candidateTag}' must keep the same-year rule");
    }

    /// <summary>
    /// Verify a tag that is not year-prefixed does not match
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void VersionTagResolutionHelperIsMatchingYearPrefixedLineRejectsNonYearPrefixedTag()
    {
        var isMatching = VersionTagResolutionHelper.IsMatchingYearPrefixedLine("2024-12-15", "1.2.3");

        Assert.IsFalse(isMatching,
                       "A tag that is not year-prefixed must never match");
    }

    /// <summary>
    /// Verify version line tags of one family are ordered by major and then numerically by minor
    /// </summary>
    /// <param name="left">Left tag</param>
    /// <param name="right">Right tag</param>
    /// <param name="expectedSign">Expected sign of the comparison</param>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("19.0-trixie", "19.1-trixie", -1)]
    [DataRow("20.0-trixie", "19.9-trixie", 1)]
    [DataRow("19.10-trixie", "19.2-trixie", 1)]
    [DataRow("19.1-trixie", "19.1-trixie", 0)]
    [DataRow("19.1-alpine3.25", "19.1-alpine", 0)]
    [DataRow("19.1", "19.0", 1)]
    public void VersionTagResolutionHelperTryCompareVersionLineTagsOrdersByMajorThenMinor(string left, string right, int expectedSign)
    {
        var isComparable = VersionTagResolutionHelper.TryCompareVersionLineTags(left, right, out var comparison);

        Assert.IsTrue(isComparable,
                      $"'{left}' and '{right}' are version line tags of one family and must be comparable");
        Assert.AreEqual(expectedSign,
                        Math.Sign(comparison),
                        $"'{left}' compared with '{right}' must order by major, then minor, never by variant segments");
    }

    /// <summary>
    /// Verify a version line tag is parsed into its version and raw suffix
    /// </summary>
    /// <param name="tag">Tag</param>
    /// <param name="major">Expected major</param>
    /// <param name="minor">Expected minor</param>
    /// <param name="expectedSuffix">Expected raw suffix without its leading dash</param>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("19.0-trixie", 19, 0, "trixie")]
    [DataRow("19.1-alpine3.25", 19, 1, "alpine3.25")]
    [DataRow("19.1-rc1-trixie", 19, 1, "rc1-trixie")]
    [DataRow("1.27", 1, 27, "")]
    [DataRow("v1.27-alpine", 1, 27, "alpine")]
    public void VersionTagResolutionHelperTryParseVersionLineTagReturnsVersionAndSuffix(string tag, int major, int minor, string expectedSuffix)
    {
        var isParsed = VersionTagResolutionHelper.TryParseVersionLineTag(tag, out var version, out var suffix);

        Assert.IsTrue(isParsed,
                      $"'{tag}' is a version line tag");
        Assert.AreEqual(new Version(major, minor),
                        version,
                        $"The version of '{tag}' must hold its major and minor");
        Assert.AreEqual(expectedSuffix,
                        suffix,
                        $"The suffix of '{tag}' must be the raw text without its leading dash");
    }

    /// <summary>
    /// Verify tags of another form are not parsed as version line tags
    /// </summary>
    /// <param name="tag">Tag</param>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("19-trixie")]
    [DataRow("19.0.1")]
    [DataRow("19.1.0-trixie")]
    [DataRow("19rc2-trixie")]
    [DataRow("latest")]
    [DataRow("trixie")]
    [DataRow("99999999999.1-trixie")]
    [DataRow("19.99999999999-trixie")]
    public void VersionTagResolutionHelperTryParseVersionLineTagRejectsOtherTagForms(string tag)
    {
        var isParsed = VersionTagResolutionHelper.TryParseVersionLineTag(tag, out _, out _);

        Assert.IsFalse(isParsed,
                       $"'{tag}' is no version line tag");
    }

    /// <summary>
    /// Verify tags of different variant families or of other forms are not comparable
    /// </summary>
    /// <param name="left">Left tag</param>
    /// <param name="right">Right tag</param>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("19.1-alpine", "19.0-trixie")]
    [DataRow("19.1", "19.0-trixie")]
    [DataRow("19.1-trixie", "19-trixie")]
    [DataRow("19.1-trixie", "19.1.0-trixie")]
    [DataRow("latest", "19.0-trixie")]
    public void VersionTagResolutionHelperTryCompareVersionLineTagsRejectsOtherVariantFamily(string left, string right)
    {
        var isComparable = VersionTagResolutionHelper.TryCompareVersionLineTags(left, right, out _);

        Assert.IsFalse(isComparable,
                       $"'{left}' and '{right}' must not be comparable");
    }

    /// <summary>
    /// Verify a release ranks above a pre-release of its line and pre-releases order naturally
    /// </summary>
    /// <param name="left">Left tag</param>
    /// <param name="right">Right tag</param>
    /// <param name="expectedSign">Expected sign of the comparison</param>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("19.1-trixie", "19.1-rc1-trixie", 1)]
    [DataRow("19.1-rc2-trixie", "19.1-rc1-trixie", 1)]
    [DataRow("19.1-rc10-trixie", "19.1-rc2-trixie", 1)]
    [DataRow("19.0-trixie", "19.1-rc1-trixie", -1)]
    public void VersionTagResolutionHelperTryCompareVersionLineTagsRanksReleaseAbovePreRelease(string left, string right, int expectedSign)
    {
        var isComparable = VersionTagResolutionHelper.TryCompareVersionLineTags(left, right, out var comparison);

        Assert.IsTrue(isComparable,
                      $"'{left}' and '{right}' share a variant family and must be comparable");
        Assert.AreEqual(expectedSign,
                        Math.Sign(comparison),
                        $"'{left}' compared with '{right}' must rank the release above the pre-release");
    }

    /// <summary>
    /// Verify only a version line tag with a pre-release segment counts as a pre-release
    /// </summary>
    /// <param name="tag">Tag</param>
    /// <param name="expected">Expected result</param>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("19.1-rc1-trixie", true)]
    [DataRow("19.1-beta-alpine", true)]
    [DataRow("19.1-trixie", false)]
    [DataRow("19.1-alpine3.25", false)]
    [DataRow("19.1", false)]
    [DataRow("19-trixie", false)]
    [DataRow("latest", false)]
    public void VersionTagResolutionHelperIsPreReleaseVersionLineTagDetectsPreReleaseSegment(string tag, bool expected)
    {
        var isPreRelease = VersionTagResolutionHelper.IsPreReleaseVersionLineTag(tag);

        Assert.AreEqual(expected,
                        isPreRelease,
                        $"'{tag}' must be classified as {(expected ? "a pre-release" : "no pre-release")} version line tag");
    }

    #endregion // Methods
}