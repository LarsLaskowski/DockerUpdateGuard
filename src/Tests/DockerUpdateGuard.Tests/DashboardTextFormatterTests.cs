using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="DashboardTextFormatter"/>
/// </summary>
[TestClass]
public class DashboardTextFormatterTests
{
    #region Methods

    /// <summary>
    /// Verify every combination of zero and non-zero counts composes the headline sentence
    /// </summary>
    /// <param name="updateCount">Number of updates</param>
    /// <param name="runtimeWarningCount">Number of runtime warnings</param>
    /// <param name="vulnerabilityCount">Number of vulnerabilities</param>
    /// <param name="expectedSentence">Expected sentence</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow(0, 0, 0, "Everything is up to date.")]
    [DataRow(1, 0, 0, "1 update needs attention.")]
    [DataRow(0, 1, 0, "1 runtime warning needs attention.")]
    [DataRow(0, 0, 1, "1 vulnerability needs attention.")]
    [DataRow(2, 0, 0, "2 updates need attention.")]
    [DataRow(0, 3, 0, "3 runtime warnings need attention.")]
    [DataRow(0, 0, 4, "4 vulnerabilities need attention.")]
    [DataRow(1, 1, 0, "1 update and 1 runtime warning need attention.")]
    [DataRow(1, 0, 1, "1 update and 1 vulnerability need attention.")]
    [DataRow(0, 1, 1, "1 runtime warning and 1 vulnerability need attention.")]
    [DataRow(7, 2, 0, "7 updates and 2 runtime warnings need attention.")]
    [DataRow(7, 0, 31, "7 updates and 31 vulnerabilities need attention.")]
    [DataRow(0, 2, 31, "2 runtime warnings and 31 vulnerabilities need attention.")]
    [DataRow(1, 1, 1, "1 update, 1 runtime warning and 1 vulnerability need attention.")]
    [DataRow(7, 2, 31, "7 updates, 2 runtime warnings and 31 vulnerabilities need attention.")]
    public void DashboardTextFormatterGetHeadlineSegmentsCountCombinationReturnsSentence(int updateCount, int runtimeWarningCount, int vulnerabilityCount, string expectedSentence)
    {
        var segments = DashboardTextFormatter.GetHeadlineSegments(updateCount, runtimeWarningCount, vulnerabilityCount);

        var sentence = string.Concat(segments.Select(segment => segment.Text));

        Assert.AreEqual(expectedSentence,
                        sentence,
                        "The headline segments must concatenate to the composed sentence");
    }

    /// <summary>
    /// Verify only the counted parts are colored in the headline
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void DashboardTextFormatterGetHeadlineSegmentsTonesOnlyTheParts()
    {
        var segments = DashboardTextFormatter.GetHeadlineSegments(7, 2, 31);

        var updates = segments.Single(segment => segment.Text == "7 updates");
        var warnings = segments.Single(segment => segment.Text == "2 runtime warnings");
        var vulnerabilities = segments.Single(segment => segment.Text == "31 vulnerabilities");
        var connectors = segments.Where(segment => segment.Text != updates.Text && segment.Text != warnings.Text && segment.Text != vulnerabilities.Text)
                                 .ToList();

        Assert.AreEqual(StatusTone.Warning,
                        updates.Tone,
                        "The updates part must use the warning tone");
        Assert.AreEqual(StatusTone.Warning,
                        warnings.Tone,
                        "The runtime warnings part must use the warning tone");
        Assert.AreEqual(StatusTone.Danger,
                        vulnerabilities.Tone,
                        "The vulnerabilities part must use the danger tone");
        Assert.IsNotEmpty(connectors,
                          "The headline must hold connector segments between and after the parts");
        Assert.IsTrue(connectors.All(segment => segment.Tone == StatusTone.Neutral),
                      "Connectors and the closing words must use the neutral tone");
    }

    /// <summary>
    /// Verify the all-clear sentence uses the success tone
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void DashboardTextFormatterGetHeadlineSegmentsWithoutCountsReturnsSuccessSentence()
    {
        var segments = DashboardTextFormatter.GetHeadlineSegments(0, 0, 0);

        Assert.HasCount(1,
                        segments,
                        "The all-clear headline must be one segment");
        Assert.AreEqual(StatusTone.Success,
                        segments[0].Tone,
                        "The all-clear sentence must use the success tone");
    }

    /// <summary>
    /// Verify the count text uses the singular only for one
    /// </summary>
    /// <param name="count">Count</param>
    /// <param name="expected">Expected text</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow(0, "0 updates")]
    [DataRow(1, "1 update")]
    [DataRow(2, "2 updates")]
    public void DashboardTextFormatterFormatCountPicksSingularOnlyForOne(int count, string expected)
    {
        var text = DashboardTextFormatter.FormatCount(count, "update", "updates");

        Assert.AreEqual(expected,
                        text,
                        "The count must be followed by the singular only for a count of 1");
    }

    /// <summary>
    /// Verify the sub line names assets, instances and the UTC start of the newest run
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void DashboardTextFormatterFormatSubLineWithScanReturnsAssetsInstancesAndUtcTime()
    {
        var dashboard = new DashboardViewData
                        {
                            ObservedImageCount = 10,
                            MyImageCount = 3,
                            RuntimeContainerCount = 30,
                            DockerInstanceCount = 2,
                            RecentScans = [
                                              new ScanHistoryItemData
                                              {
                                                  StartedAtUtc = new DateTimeOffset(2026, 11, 14, 11, 42, 0, TimeSpan.FromHours(2))
                                              },
                                              new ScanHistoryItemData
                                              {
                                                  StartedAtUtc = new DateTimeOffset(2026, 11, 13, 8, 0, 0, TimeSpan.Zero)
                                              }
                                          ]
                        };

        var text = DashboardTextFormatter.FormatSubLine(dashboard);

        Assert.AreEqual("43 protected assets on 2 Docker instances · last activity 2026-11-14 09:42 UTC",
                        text,
                        "The sub line must sum the assets and show the newest run's start in UTC");
    }

    /// <summary>
    /// Verify the sub line without a recorded run
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void DashboardTextFormatterFormatSubLineWithoutScanReturnsNoScansYet()
    {
        var dashboard = new DashboardViewData
                        {
                            ObservedImageCount = 1,
                            MyImageCount = 1,
                            RuntimeContainerCount = 2,
                            DockerInstanceCount = 3
                        };

        var text = DashboardTextFormatter.FormatSubLine(dashboard);

        Assert.AreEqual("4 protected assets on 3 Docker instances · last activity no scans yet",
                        text,
                        "Without a recorded run the sub line must end with no scans yet");
    }

    /// <summary>
    /// Verify the singular forms of the sub line
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void DashboardTextFormatterFormatSubLineSingleInstanceAndAssetUsesSingular()
    {
        var dashboard = new DashboardViewData
                        {
                            RuntimeContainerCount = 1,
                            DockerInstanceCount = 1
                        };

        var text = DashboardTextFormatter.FormatSubLine(dashboard);

        Assert.AreEqual("1 protected asset on 1 Docker instance · last activity no scans yet",
                        text,
                        "One asset and one instance must use the singular nouns");
    }

    /// <summary>
    /// Verify the current tag of an alias is followed by its resolved version
    /// </summary>
    /// <param name="currentTag">Current tag</param>
    /// <param name="resolvedVersionTag">Resolved version</param>
    /// <param name="expected">Expected text</param>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("latest", "1.25.3", "latest (1.25.3)")]
    [DataRow("1.25.3", null, "1.25.3")]
    [DataRow("1.25.3", "", "1.25.3")]
    public void DashboardTextFormatterFormatCurrentTagWithAliasAppendsResolvedVersion(string currentTag, string? resolvedVersionTag, string expected)
    {
        var item = new DashboardUpdateItemData
                   {
                       CurrentTag = currentTag,
                       ResolvedVersionTag = resolvedVersionTag
                   };

        var text = DashboardTextFormatter.FormatCurrentTag(item);

        Assert.AreEqual(expected,
                        text,
                        "The resolved version must follow the current tag in parentheses only when present");
    }

    /// <summary>
    /// Verify the footer names the remainder or offers to open the page
    /// </summary>
    /// <param name="totalCount">Total entries</param>
    /// <param name="shownCount">Shown entries</param>
    /// <param name="expected">Expected text</param>
    [TestMethod]
    [TestCategory("AC3")]
    [TestCategory("AC4")]
    [DataRow(7, 5, "2 more in Runtime Containers")]
    [DataRow(6, 5, "1 more in Runtime Containers")]
    [DataRow(5, 5, "Open Runtime Containers")]
    [DataRow(3, 3, "Open Runtime Containers")]
    [DataRow(0, 0, "Open Runtime Containers")]
    public void DashboardTextFormatterFormatFooterLinkReturnsRemainderOrOpenText(int totalCount, int shownCount, string expected)
    {
        var text = DashboardTextFormatter.FormatFooterLink(totalCount, shownCount, "Runtime Containers");

        Assert.AreEqual(expected,
                        text,
                        "The footer must name the remainder when more entries exist than shown, else offer to open the page");
    }

    /// <summary>
    /// Verify the vulnerability title joins the packages or falls back to the advisory identifier
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void DashboardTextFormatterFormatVulnerabilityTitleWithPackagesJoinsPackages()
    {
        var item = new DashboardVulnerabilityItemData
                   {
                       AdvisoryId = "CVE-2026-0001",
                       AffectedPackages = ["openssl", "libssl3"]
                   };

        var text = DashboardTextFormatter.FormatVulnerabilityTitle(item);

        Assert.AreEqual("openssl, libssl3",
                        text,
                        "The title must join the affected packages with a comma");
    }

    /// <summary>
    /// Verify the vulnerability title without packages is the advisory identifier
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void DashboardTextFormatterFormatVulnerabilityTitleWithoutPackagesReturnsAdvisoryId()
    {
        var item = new DashboardVulnerabilityItemData
                   {
                       AdvisoryId = "CVE-2026-0001",
                       AffectedPackages = []
                   };

        var text = DashboardTextFormatter.FormatVulnerabilityTitle(item);

        Assert.AreEqual("CVE-2026-0001",
                        text,
                        "Without packages the title must be the advisory identifier");
    }

    /// <summary>
    /// Verify the advisory suffix of a vulnerability with packages is the separated advisory identifier
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void DashboardTextFormatterFormatVulnerabilityAdvisorySuffixWithPackagesReturnsSeparatedId()
    {
        var item = new DashboardVulnerabilityItemData
                   {
                       AdvisoryId = "CVE-2026-0001",
                       AffectedPackages = ["openssl", "libssl3"]
                   };

        var text = DashboardTextFormatter.FormatVulnerabilityAdvisorySuffix(item);

        Assert.AreEqual(", CVE-2026-0001", text, "The suffix must be the advisory identifier after a comma and a space");
    }

    /// <summary>
    /// Verify no advisory suffix is needed when the title is the identifier or the identifier is blank
    /// </summary>
    /// <param name="advisoryId">Advisory identifier</param>
    /// <param name="packages">Affected packages joined with a semicolon</param>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("CVE-2026-0002", "")]
    [DataRow("", "openssl")]
    [DataRow("   ", "openssl;libssl3")]
    public void DashboardTextFormatterFormatVulnerabilityAdvisorySuffixWhenTitleIsIdOrIdBlankReturnsNull(string advisoryId, string packages)
    {
        var item = new DashboardVulnerabilityItemData
                   {
                       AdvisoryId = advisoryId,
                       AffectedPackages = packages.Split(';', StringSplitOptions.RemoveEmptyEntries)
                   };

        var text = DashboardTextFormatter.FormatVulnerabilityAdvisorySuffix(item);

        Assert.IsNull(text, "No suffix must be returned when the title already is the identifier or the identifier is blank");
    }

    /// <summary>
    /// Verify the vulnerability detail line for fixes and container counts
    /// </summary>
    /// <param name="fixedVersions">Fixed versions joined with a semicolon</param>
    /// <param name="containerCount">Affected container count</param>
    /// <param name="expected">Expected text</param>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("3.0.1;3.0.2", 2, "Fixed in 3.0.1, 3.0.2 · 2 running containers")]
    [DataRow("3.0.1", 1, "Fixed in 3.0.1 · 1 running container")]
    [DataRow("", 1, "No fix available · 1 running container")]
    [DataRow("", 4, "No fix available · 4 running containers")]
    public void DashboardTextFormatterFormatVulnerabilityDetailReturnsFixAndContainerCount(string fixedVersions, int containerCount, string expected)
    {
        var item = new DashboardVulnerabilityItemData
                   {
                       AdvisoryId = "CVE-2026-0001",
                       FixedVersions = fixedVersions.Split(';', StringSplitOptions.RemoveEmptyEntries),
                       AffectedContainerCount = containerCount
                   };

        var text = DashboardTextFormatter.FormatVulnerabilityDetail(item);

        Assert.AreEqual(expected,
                        text,
                        "The detail must name the fixed versions or no fix and the affected running container count");
    }

    #endregion // Methods
}