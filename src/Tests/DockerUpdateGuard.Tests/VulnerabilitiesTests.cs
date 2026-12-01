using Bunit;

using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using MudBlazor;

using NSubstitute;

using VulnerabilitiesPage = DockerUpdateGuard.Components.Pages.Vulnerabilities;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="VulnerabilitiesPage"/>
/// </summary>
[TestClass]
public class VulnerabilitiesTests
{
    #region Methods

    /// <summary>
    /// Verify the page renders one row per advisory with its severity, package, and reference link
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task VulnerabilitiesActiveAdvisoriesRendersOverviewRow()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetVulnerabilityOverviewAsync(Arg.Any<CancellationToken>())
                       .Returns([
                                    new()
                                    {
                                        AdvisoryId = "CVE-2026-7001",
                                        Title = "Sample advisory",
                                        Severity = "Critical",
                                        CvssScore = 9.1m,
                                        ReferenceUrl = "https://nvd.nist.gov/vuln/detail/CVE-2026-7001",
                                        AffectedPackages = ["openssl"],
                                        FixedVersions = ["3.0.1"],
                                        AffectedImages = [
                                                             new VulnerabilityOverviewAffectedImageData
                                                             {
                                                                 ImageVersionId = Guid.NewGuid(),
                                                                 ImageReference = "docker.io/company/api:1.0.0",
                                                                 ObservedImageId = Guid.NewGuid(),
                                                                 IsOwnImage = true,
                                                             },
                                                         ],
                                        AffectedContainerCount = 3,
                                    }
                                ]);

            testContext.Services.AddSingleton(viewService);

            var component = testContext.Render<VulnerabilitiesPage>();

            Assert.Contains("CVE-2026-7001", component.Markup, "The advisory identifier must be rendered");
            Assert.Contains("openssl", component.Markup, "The affected package must be rendered");
            Assert.Contains("Critical", component.Markup, "The severity chip must be rendered");
        }
    }

    /// <summary>
    /// Verify the empty state is shown when there are no active vulnerability findings
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task VulnerabilitiesNoActiveFindingsShowsEmptyState()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetVulnerabilityOverviewAsync(Arg.Any<CancellationToken>())
                       .Returns([]);

            testContext.Services.AddSingleton(viewService);

            var component = testContext.Render<VulnerabilitiesPage>();

            Assert.Contains("No active vulnerability findings have been recorded yet.",
                            component.Markup,
                            "The empty state must be shown when no active findings exist");
        }
    }

    /// <summary>
    /// Verify the free-text filter hides advisories that do not match the search text
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task VulnerabilitiesFreeTextFilterHidesNonMatchingAdvisories()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetVulnerabilityOverviewAsync(Arg.Any<CancellationToken>())
                       .Returns([
                                    new()
                                    {
                                        AdvisoryId = "CVE-2026-7002",
                                        Title = "Critical advisory",
                                        Severity = "Critical",
                                    },
                                    new()
                                    {
                                        AdvisoryId = "CVE-2026-7003",
                                        Title = "Low advisory",
                                        Severity = "Low",
                                    }
                                ]);

            testContext.Services.AddSingleton(viewService);

            var component = testContext.Render<VulnerabilitiesPage>();

            await component.Find("input[placeholder='Advisory, title or package']").InputAsync("7002").ConfigureAwait(false);

            Assert.Contains("CVE-2026-7002", component.Markup, "A matching advisory must remain visible after filtering by text");
            Assert.DoesNotContain("CVE-2026-7003", component.Markup, "A non-matching advisory must be hidden after filtering by text");
        }
    }

    /// <summary>
    /// Verify no row carries a severity rail class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task VulnerabilitiesRowsCarryNoRailClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetVulnerabilityOverviewAsync(Arg.Any<CancellationToken>())
                       .Returns([
                                    new()
                                    {
                                        AdvisoryId = "CVE-2026-7004",
                                        Title = "Critical advisory",
                                        Severity = "Critical",
                                    },
                                    new()
                                    {
                                        AdvisoryId = "CVE-2026-7005",
                                        Title = "Low advisory",
                                        Severity = "Low",
                                    }
                                ]);

            testContext.Services.AddSingleton(viewService);

            var component = testContext.Render<VulnerabilitiesPage>();

            Assert.DoesNotContain("dug-rail-", component.Markup, "No row may carry a severity rail class");
            Assert.IsNotEmpty(component.FindAll(".vulnerabilities-table__expand"), "The page must render its rows in the reworked table");
        }
    }

    /// <summary>
    /// Verify a filter that matches nothing shows the no-match text, a zero count of the total and no pager
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task VulnerabilitiesEmptyFilterShowsNoMatchText()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetVulnerabilityOverviewAsync(Arg.Any<CancellationToken>())
                       .Returns([
                                    new()
                                    {
                                        AdvisoryId = "CVE-2026-7006",
                                        Title = "Some advisory",
                                        Severity = "High",
                                    }
                                ]);

            testContext.Services.AddSingleton(viewService);

            var component = testContext.Render<VulnerabilitiesPage>();

            await component.Find("input[placeholder='Advisory, title or package']").InputAsync("nothing-matches").ConfigureAwait(false);

            Assert.Contains("No advisories match the current filter.", component.Markup, "An empty filter result must show the no-match text");
            Assert.AreEqual("0 of 1", component.Find(".vulnerabilities-count").TextContent.Replace("·", string.Empty, StringComparison.Ordinal).Trim(), "The title must count zero of the total");
            Assert.IsEmpty(component.FindAll(".dug-pager"), "No pager must show without matches");
        }
    }

    /// <summary>
    /// Verify a failed first load shows the fixed error alert in place of the skeleton and logs the failure once
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task VulnerabilitiesLoadFailureShowsFixedErrorAndLogs()
    {
        var exception = new InvalidOperationException("secret text");
        var logger = new TestLogger<VulnerabilitiesPage>();
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetVulnerabilityOverviewAsync(Arg.Any<CancellationToken>())
                       .Returns(Task.FromException<IReadOnlyList<VulnerabilityOverviewItemData>>(exception));

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton<ILogger<VulnerabilitiesPage>>(logger);

            var page = testContext.Render<VulnerabilitiesPage>();

            await DetailPageAssert.AssertLoadErrorAsync(page, "Loading the vulnerabilities failed: unexpected error", "secret text").ConfigureAwait(false);
            DetailPageAssert.AssertLoadLoggedOnce(logger, "LoadVulnerabilities", exception);
        }
    }

    /// <summary>
    /// Verify the severity filter lists only the advisories of the selected severity
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task VulnerabilitiesSeverityFilterListsOnlyThatSeverity()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext,
                                  [
                                      CreateItem("CVE-2026-8001", "Critical"),
                                      CreateItem("CVE-2026-8002", "High"),
                                      CreateItem("CVE-2026-8003", "critical"),
                                      CreateItem("CVE-2026-8004", "Low")
                                  ]);
            var select = page.FindComponent<MudSelect<string>>();

            await page.InvokeAsync(() => select.Instance.ValueChanged.InvokeAsync("Critical")).ConfigureAwait(false);

            Assert.AreSequenceEqual(["CVE-2026-8001", "CVE-2026-8003"], GetListedIds(page), "Only the advisories of the selected severity must be listed, ignoring case");

            await page.InvokeAsync(() => select.Instance.ValueChanged.InvokeAsync("All")).ConfigureAwait(false);

            Assert.HasCount(4, GetListedIds(page), "The All filter must list every advisory again");
        }
    }

    /// <summary>
    /// Verify the page lists the advisories in the order the view service returned them
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task VulnerabilitiesListsAdvisoriesInServiceOrder()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext,
                                  [
                                      CreateItem("CVE-2026-8012", "Low"),
                                      CreateItem("CVE-2026-8011", "Critical"),
                                      CreateItem("CVE-2026-8013", "High")
                                  ]);

            Assert.AreSequenceEqual(["CVE-2026-8012", "CVE-2026-8011", "CVE-2026-8013"], GetListedIds(page), "The advisories must keep the order of the view service");
        }
    }

    /// <summary>
    /// Verify only an advisory with a reference URL links to it and the others show their identifier as plain text
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task VulnerabilitiesLinksOnlyAdvisoryWithReference()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var secure = CreateItem("CVE-2026-8021", "High");
            var plain = CreateItem("CVE-2026-8022", "High");
            var blank = CreateItem("CVE-2026-8023", "High");
            var none = CreateItem("CVE-2026-8024", "High");

            secure.ReferenceUrl = "https://nvd.nist.gov/vuln/detail/CVE-2026-8021";
            plain.ReferenceUrl = "http://example.test/CVE-2026-8022";
            blank.ReferenceUrl = "  ";
            none.ReferenceUrl = null;

            var page = RenderPage(testContext, [secure, plain, blank, none]);
            var links = page.FindAll("td[data-label='Advisory'] a.table-link");
            var plainIds = page.FindAll("td[data-label='Advisory'] span.vulnerabilities-table__id").Select(element => element.TextContent.Trim()).ToList();

            Assert.AreSequenceEqual(["https://nvd.nist.gov/vuln/detail/CVE-2026-8021", "http://example.test/CVE-2026-8022"],
                                    links.Select(link => link.GetAttribute("href")).ToList(),
                                    "Only an advisory with a http or https reference must link to it");
            Assert.AreEqual("_blank", links[0].GetAttribute("target"), "The reference link must open in a new tab");
            Assert.AreEqual("noopener noreferrer", links[0].GetAttribute("rel"), "The reference link must not leak the opener");
            Assert.AreSequenceEqual(["CVE-2026-8023", "CVE-2026-8024"], plainIds, "An advisory without a reference must show its identifier as plain text");
        }
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Create an overview item
    /// </summary>
    /// <param name="advisoryId">Advisory identifier</param>
    /// <param name="severity">Severity</param>
    /// <returns>Overview item</returns>
    private static VulnerabilityOverviewItemData CreateItem(string advisoryId, string severity)
    {
        return new VulnerabilityOverviewItemData
               {
                   AdvisoryId = advisoryId,
                   Title = $"Title {advisoryId}",
                   Severity = severity,
               };
    }

    /// <summary>
    /// Render the page with the given items
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="items">Overview items</param>
    /// <returns>Rendered page</returns>
    private static IRenderedComponent<VulnerabilitiesPage> RenderPage(BunitContext testContext, List<VulnerabilityOverviewItemData> items)
    {
        var viewService = Substitute.For<IApplicationViewService>();

        viewService.GetVulnerabilityOverviewAsync(Arg.Any<CancellationToken>())
                   .Returns(items);

        testContext.Services.AddSingleton(viewService);

        return testContext.Render<VulnerabilitiesPage>();
    }

    /// <summary>
    /// Get the advisory identifiers listed in the table, in row order
    /// </summary>
    /// <param name="page">Rendered page</param>
    /// <returns>Advisory identifiers</returns>
    private static List<string> GetListedIds(IRenderedComponent<VulnerabilitiesPage> page)
    {
        return [.. page.FindAll("td[data-label='Advisory']").Select(cell => cell.QuerySelector(".table-link, .vulnerabilities-table__id")?.TextContent.Trim() ?? string.Empty)];
    }

    #endregion // Static methods
}