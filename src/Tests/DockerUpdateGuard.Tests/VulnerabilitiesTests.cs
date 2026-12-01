using Bunit;

using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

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

    #endregion // Methods
}