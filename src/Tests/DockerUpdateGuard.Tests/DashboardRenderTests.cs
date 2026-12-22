using Bunit;
using Bunit.TestDoubles;

using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NSubstitute;

using DashboardPage = DockerUpdateGuard.Components.Pages.Dashboard;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Rendering tests for <see cref="DashboardPage"/>
/// </summary>
[TestClass]
public class DashboardRenderTests
{
    #region Methods

    /// <summary>
    /// Verify the info banner is rendered when vulnerability scanning is disabled
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task DashboardWithDisabledVulnerabilityScanningRendersInfoBanner()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var markup = RenderDashboardMarkup(testContext, VulnerabilityConfigurationHintKind.ScanningDisabled);

            Assert.Contains("Vulnerability scanning is disabled",
                            markup,
                            "The dashboard must explain how to enable vulnerability scanning when it is switched off");
            Assert.Contains("DockerUpdateGuard:Vulnerabilities:Enabled",
                            markup,
                            "The disabled banner must name the configuration key that enables vulnerability scanning");
        }
    }

    /// <summary>
    /// Verify no configuration banner is rendered for a correctly configured provider
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task DashboardWithConfiguredVulnerabilityProviderRendersNoBanner()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var markup = RenderDashboardMarkup(testContext, VulnerabilityConfigurationHintKind.None);

            Assert.DoesNotContain("Vulnerability scanning is disabled",
                                  markup,
                                  "The disabled banner must not be rendered while vulnerability scanning is enabled");
            Assert.DoesNotContain("DockerUpdateGuard:Vulnerabilities:TrivyBaseUrl",
                                  markup,
                                  "The misconfiguration banner must not be rendered for a correctly configured provider");
        }
    }

    /// <summary>
    /// Verify a failed first load shows the fixed error alert in place of the skeleton and logs the failure once
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task DashboardLoadFailureShowsFixedErrorAndLogs()
    {
        var exception = new InvalidOperationException("secret text");
        var logger = new TestLogger<DashboardPage>();
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetDashboardAsync(Arg.Any<CancellationToken>())
                       .Returns(Task.FromException<DashboardViewData>(exception));

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton(Options.Create(new DockerUpdateGuardOptions()));
            testContext.Services.AddSingleton<ILogger<DashboardPage>>(logger);

            var page = testContext.Render<DashboardPage>();

            await DetailPageAssert.AssertLoadErrorAsync(page, "Loading the dashboard failed: unexpected error", "secret text").ConfigureAwait(false);
            DetailPageAssert.AssertLoadLoggedOnce(logger, "LoadDashboard", exception);
        }
    }

    /// <summary>
    /// Verify a refresh signal whose reload fails keeps the shown dashboard, shows no alert and logs the failure once
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task DashboardFailedRefreshKeepsDashboardAndLogs()
    {
        var exception = new InvalidOperationException("secret text");
        var logger = new TestLogger<DashboardPage>();
        var refreshState = new DashboardRefreshState();
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();
            var dashboard = new DashboardViewData
                            {
                                RecentScans = [
                                                  new ScanHistoryItemData
                                                  {
                                                      Type = "Runtime",
                                                      Status = "Succeeded",
                                                      SubjectName = "kept-scan-subject",
                                                      StartedAtUtc = DateTimeOffset.UtcNow,
                                                  },
                                              ],
                            };

            viewService.GetDashboardAsync(Arg.Any<CancellationToken>())
                       .Returns(Task.FromResult(dashboard), Task.FromException<DashboardViewData>(exception));

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(refreshState);
            testContext.Services.AddSingleton(Options.Create(new DockerUpdateGuardOptions()));
            testContext.Services.AddSingleton<ILogger<DashboardPage>>(logger);

            var page = testContext.Render<DashboardPage>();
            var alertCount = page.FindAll(".mud-alert").Count;

            Assert.Contains("kept-scan-subject", page.Markup, "The first load must show the dashboard");

            await page.InvokeAsync(() => refreshState.NotifyChanged()).ConfigureAwait(false);
            await page.WaitForAssertionAsync(() => DetailPageAssert.AssertLoadLoggedOnce(logger, "LoadDashboard", exception), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            Assert.Contains("kept-scan-subject", page.Markup, "A failed reload must keep the dashboard shown");
            Assert.HasCount(alertCount, page.FindAll(".mud-alert"), "A failed reload must show no alert");
            Assert.DoesNotContain("secret text", page.Markup, "A failed reload must not show the exception's text");
        }
    }

    /// <summary>
    /// Verify the headline shows the counted parts in their tones
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task DashboardWithCountsRendersHeadlineWithColoredParts()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = RenderDashboard(testContext, CreateDashboard());

            var headline = component.Find("h1.dug-dashboard__headline");
            var warningParts = component.FindAll("h1 .dug-dashboard__headline-part--warning")
                                        .Select(element => element.TextContent.Trim())
                                        .ToList();
            var dangerParts = component.FindAll("h1 .dug-dashboard__headline-part--danger")
                                       .Select(element => element.TextContent.Trim())
                                       .ToList();

            Assert.AreEqual("7 updates, 2 runtime warnings and 31 vulnerabilities need attention.",
                            Normalize(headline.TextContent),
                            "The headline must name the three counted parts");
            Assert.AreSequenceEqual(new List<string>
                                    {
                                        "7 updates",
                                        "2 runtime warnings"
                                    },
                                    warningParts,
                                    "Updates and runtime warnings must be colored with the warning tone");
            Assert.AreSequenceEqual(new List<string>
                                    {
                                        "31 vulnerabilities"
                                    },
                                    dangerParts,
                                    "Vulnerabilities must be colored with the danger tone");
        }
    }

    /// <summary>
    /// Verify the headline counts equal the counts of the panels
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task DashboardHeadlineCountsEqualPanelCounts()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = RenderDashboard(testContext, CreateDashboard());

            var updatesCount = FindPanel(component, "Updates available").QuerySelector(".dug-dashboard__count--warning")!.TextContent.Trim();
            var vulnerabilitiesCount = FindPanel(component, "Vulnerabilities").QuerySelector(".dug-dashboard__count--danger")!.TextContent.Trim();
            var warningsCount = FindPanel(component, "Own base runtime warnings").QuerySelector(".dug-dashboard__count--warning")!.TextContent.Trim();
            var headline = Normalize(component.Find("h1.dug-dashboard__headline").TextContent);

            Assert.AreEqual("7", updatesCount, "The updates panel must show the update count");
            Assert.AreEqual("31", vulnerabilitiesCount, "The vulnerabilities panel must show the vulnerability count");
            Assert.AreEqual("2", warningsCount, "The runtime warnings panel must show the warning count");
            Assert.Contains($"{updatesCount} updates", headline, "The headline must use the updates panel count");
            Assert.Contains($"{warningsCount} runtime warnings", headline, "The headline must use the warnings panel count");
            Assert.Contains($"{vulnerabilitiesCount} vulnerabilities", headline, "The headline must use the vulnerabilities panel count");
        }
    }

    /// <summary>
    /// Verify the sub line shows assets, instances and the latest activity in UTC
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task DashboardWithRecentScanRendersSubLineWithUtcActivity()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();

            dashboard.ObservedImageCount = 10;
            dashboard.MyImageCount = 3;
            dashboard.RuntimeContainerCount = 30;
            dashboard.DockerInstanceCount = 2;
            dashboard.RecentScans = [CreateScan("Succeeded", "Runtime", "local", new DateTimeOffset(2026, 11, 14, 11, 42, 0, TimeSpan.FromHours(2)))];

            var component = RenderDashboard(testContext, dashboard);

            Assert.AreEqual("43 protected assets on 2 Docker instances · last activity 2026-11-14 09:42 UTC",
                            Normalize(component.Find("p.dug-dashboard__subline").TextContent),
                            "The sub line must show the protected assets, the instances and the latest activity in UTC");
        }
    }

    /// <summary>
    /// Verify the updates panel renders rows, links and the footer
    /// </summary>
    /// <param name="total">Total update count</param>
    /// <param name="shown">Number of shown entries</param>
    /// <param name="expectedFooter">Expected footer text</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow(7, 5, "2 more in Runtime Containers")]
    [DataRow(3, 3, "Open Runtime Containers")]
    public async Task DashboardUpdatesPanelRendersRowsLinksAndFooter(int total, int shown, string expectedFooter)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();
            var instanceId = Guid.NewGuid();

            dashboard.UpdateCount = total;
            dashboard.Updates = [.. Enumerable.Range(1, shown).Select(index => CreateUpdate($"web-{index}", instanceId))];

            var component = RenderDashboard(testContext, dashboard);

            var panel = FindPanel(component, "Updates available");
            var rows = panel.QuerySelectorAll("ul.dug-dashboard__list > li > a.dug-dashboard__row");
            var firstRow = rows[0];
            var footer = panel.QuerySelector("a.dug-dashboard__footer-link")!;

            Assert.HasCount(shown, rows, "The panel must render one row per shown update");
            Assert.AreEqual($"/runtime-containers/{instanceId}/container-web-1",
                            firstRow.GetAttribute("href"),
                            "The row must link to the container detail");
            Assert.AreEqual("web-1", firstRow.QuerySelector(".dug-dashboard__row-title")!.TextContent.Trim(), "The row title must be the container name");
            Assert.AreEqual("docker-a", firstRow.QuerySelector(".dug-dashboard__row-aside")!.TextContent.Trim(), "The row aside must be the instance name");
            Assert.Contains("latest (1.25.3)", Normalize(firstRow.QuerySelector(".dug-dashboard__row-detail")!.TextContent), "The detail must show the current tag with its resolved version");
            Assert.Contains("→", firstRow.QuerySelector(".dug-dashboard__row-detail")!.TextContent, "The detail must show an arrow to the available tag");
            Assert.AreEqual("1.26.0", firstRow.QuerySelector(".dug-dashboard__row-target")!.TextContent.Trim(), "The available tag must be marked as target");
            Assert.AreEqual(expectedFooter, footer.TextContent.Trim(), "The footer must name the remainder or offer to open the page");
            Assert.AreEqual("/runtime-containers", footer.GetAttribute("href"), "The footer must open the Runtime Containers page");
        }
    }

    /// <summary>
    /// Verify an update row without an available tag shows the current tag only
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task DashboardUpdatesPanelWithoutAvailableTagRendersCurrentTagOnly()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();
            var update = CreateUpdate("web-1", Guid.NewGuid());

            update.AvailableUpdateVersionTag = null;
            update.ResolvedVersionTag = null;
            update.CurrentTag = "1.25.3";
            dashboard.UpdateCount = 1;
            dashboard.Updates = [update];

            var component = RenderDashboard(testContext, dashboard);

            var detail = FindPanel(component, "Updates available").QuerySelector(".dug-dashboard__row-detail")!;

            Assert.AreEqual("1.25.3", Normalize(detail.TextContent), "The detail must show the current tag only");
            Assert.IsNull(detail.QuerySelector(".dug-dashboard__row-target"), "No target must be rendered without an available tag");
        }
    }

    /// <summary>
    /// Verify an updates panel without entries shows its empty text and no count
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task DashboardUpdatesPanelWithoutEntriesRendersEmptyTextWithoutCount()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();

            dashboard.UpdateCount = 0;
            dashboard.Updates = [];

            var component = RenderDashboard(testContext, dashboard);

            var panel = FindPanel(component, "Updates available");

            Assert.AreEqual("No updates available.", panel.QuerySelector("p.dug-dashboard__empty")!.TextContent.Trim(), "The panel must show its empty text");
            Assert.IsNull(panel.QuerySelector("[class*='dug-dashboard__count--']"), "The panel must show no count at 0");
            Assert.IsNull(panel.QuerySelector("a.dug-dashboard__row"), "The panel must show no row");
        }
    }

    /// <summary>
    /// Verify the vulnerabilities panel renders the bar, rows, accessible identifier, link and footer
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task DashboardVulnerabilitiesPanelRendersBarRowsAndAccessibleIdentifier()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();

            dashboard.VulnerabilityCount = 5;
            dashboard.VulnerabilityAdvisorySeveritySummary = new VulnerabilitySeveritySummaryViewData
                                                             {
                                                                 CriticalCount = 2,
                                                                 HighCount = 3
                                                             };
            dashboard.Vulnerabilities = [
                                            new DashboardVulnerabilityItemData
                                            {
                                                AdvisoryId = "CVE-2026-0001",
                                                Severity = "Critical",
                                                AffectedPackages = ["openssl", "libssl3"],
                                                FixedVersions = ["3.0.1"],
                                                AffectedContainerCount = 2
                                            }
                                        ];

            var component = RenderDashboard(testContext, dashboard);

            var panel = FindPanel(component, "Vulnerabilities");
            var row = panel.QuerySelector("ul.dug-dashboard__list > li > a.dug-dashboard__row")!;
            var footer = panel.QuerySelector("a.dug-dashboard__footer-link")!;

            Assert.IsNotNull(panel.QuerySelector(".dug-severity"), "The panel must render the severity bar");
            Assert.AreEqual("/vulnerabilities", row.GetAttribute("href"), "The row must open the Vulnerabilities page");
            Assert.Contains("openssl, libssl3", row.QuerySelector(".dug-dashboard__row-title")!.TextContent, "The title must name the affected packages");
            Assert.AreEqual(", CVE-2026-0001", row.QuerySelector("span.dug-visually-hidden")!.TextContent.Trim(), "The advisory identifier must be announced with the row after a separator");
            Assert.AreEqual("Critical", row.QuerySelector(".dug-dashboard__row-aside .dug-chip")!.TextContent.Trim(), "The severity must be shown as a chip");
            Assert.AreEqual("Fixed in 3.0.1 · 2 running containers",
                            Normalize(row.QuerySelector(".dug-dashboard__row-detail")!.TextContent),
                            "The detail must show the fix and the container count");
            Assert.AreEqual("4 more in Vulnerabilities", footer.TextContent.Trim(), "The footer must name the remainder");
            Assert.AreEqual("/vulnerabilities", footer.GetAttribute("href"), "The footer must open the Vulnerabilities page");
        }
    }

    /// <summary>
    /// Verify a vulnerability row with packages reads the packages, then the advisory identifier once
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task DashboardVulnerabilityRowWithPackagesReadsPackagesThenAdvisoryId()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();

            dashboard.Vulnerabilities = [
                                            new DashboardVulnerabilityItemData
                                            {
                                                AdvisoryId = "CVE-2026-0001",
                                                Severity = "Critical",
                                                AffectedPackages = ["openssl", "libssl3"],
                                                FixedVersions = ["3.0.1"],
                                                AffectedContainerCount = 2
                                            }
                                        ];

            var component = RenderDashboard(testContext, dashboard);

            var row = FindPanel(component, "Vulnerabilities").QuerySelector("a.dug-dashboard__row")!;
            var title = row.QuerySelector(".dug-dashboard__row-title")!;

            Assert.AreEqual("openssl, libssl3, CVE-2026-0001", title.TextContent, "The title text must hold the separator before the identifier");
            Assert.AreEqual(", CVE-2026-0001", title.QuerySelector("span.dug-visually-hidden")!.TextContent, "The separator and the identifier must be in the hidden span");
            Assert.AreEqual(1, CountOccurrences(row.TextContent, "CVE-2026-0001"), "The row must hold the identifier exactly once");
            Assert.AreEqual("openssl, libssl3, CVE-2026-0001 Critical Fixed in 3.0.1 · 2 running containers",
                            ReadRowParts(row),
                            "The three parts of the row must read as one sentence");
        }
    }

    /// <summary>
    /// Verify a vulnerability row without packages shows the advisory identifier once and no hidden element
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task DashboardVulnerabilityRowWithoutPackagesReadsAdvisoryIdOnce()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();

            dashboard.Vulnerabilities = [
                                            new DashboardVulnerabilityItemData
                                            {
                                                AdvisoryId = "CVE-2026-0002",
                                                Severity = "High",
                                                AffectedPackages = [],
                                                FixedVersions = [],
                                                AffectedContainerCount = 1
                                            }
                                        ];

            var component = RenderDashboard(testContext, dashboard);

            var row = FindPanel(component, "Vulnerabilities").QuerySelector("a.dug-dashboard__row")!;

            Assert.AreEqual("CVE-2026-0002", row.QuerySelector(".dug-dashboard__row-title")!.TextContent, "The title must be the identifier alone");
            Assert.IsEmpty(row.QuerySelectorAll(".dug-visually-hidden"), "The row must hold no hidden element");
            Assert.AreEqual(1, CountOccurrences(row.TextContent, "CVE-2026-0002"), "The row must hold the identifier exactly once");
            Assert.AreEqual("CVE-2026-0002 High No fix available · 1 running container",
                            ReadRowParts(row),
                            "The three parts of the row must read as one sentence");
        }
    }

    /// <summary>
    /// Verify a blank advisory identifier with packages gets no hidden span
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task DashboardVulnerabilityRowWithBlankAdvisoryIdRendersNoHiddenSpan()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();

            dashboard.Vulnerabilities = [
                                            new DashboardVulnerabilityItemData
                                            {
                                                AdvisoryId = string.Empty,
                                                Severity = "High",
                                                AffectedPackages = ["openssl"],
                                                AffectedContainerCount = 1
                                            }
                                        ];

            var component = RenderDashboard(testContext, dashboard);

            var row = FindPanel(component, "Vulnerabilities").QuerySelector("a.dug-dashboard__row")!;

            Assert.AreEqual("openssl", row.QuerySelector(".dug-dashboard__row-title")!.TextContent, "The title must be the packages alone");
            Assert.IsEmpty(row.QuerySelectorAll(".dug-visually-hidden"), "A blank identifier must get no hidden span");
        }
    }

    /// <summary>
    /// Verify the page's root stack carries the container class while loading and once loaded
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task DashboardRootCarriesContainerClassWhileLoadingAndLoaded()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var completion = new TaskCompletionSource<DashboardViewData>();
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetDashboardAsync(Arg.Any<CancellationToken>())
                       .Returns(completion.Task);

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton(Options.Create(new DockerUpdateGuardOptions()));
            testContext.AddBunitPersistentComponentState();

            var component = testContext.Render<DashboardPage>();

            Assert.IsNotEmpty(component.FindAll(".dug-dashboard-skeleton__headline"), "The skeleton must be shown while loading");
            Assert.HasCount(1, component.FindAll(".page-shell.dug-dashboard"), "The root stack must carry the container class while loading");

            completion.SetResult(CreateDashboard());

            await component.WaitForAssertionAsync(() => Assert.IsNotEmpty(component.FindAll("h1.dug-dashboard__headline"), "The dashboard must be shown once loaded"));

            Assert.HasCount(1, component.FindAll(".page-shell.dug-dashboard"), "The root stack must carry the container class once loaded");
        }
    }

    /// <summary>
    /// Verify a vulnerabilities panel without entries shows its empty text and no bar
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task DashboardVulnerabilitiesPanelWithoutEntriesRendersEmptyTextWithoutBar()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();

            dashboard.VulnerabilityCount = 0;
            dashboard.Vulnerabilities = [];
            dashboard.VulnerabilityAdvisorySeveritySummary = new VulnerabilitySeveritySummaryViewData();

            var component = RenderDashboard(testContext, dashboard);

            var panel = FindPanel(component, "Vulnerabilities");

            Assert.AreEqual("No vulnerabilities in running containers.", panel.QuerySelector("p.dug-dashboard__empty")!.TextContent.Trim(), "The panel must show its empty text");
            Assert.IsNull(panel.QuerySelector(".dug-severity"), "The panel must render no severity bar");
            Assert.IsNull(panel.QuerySelector("[class*='dug-dashboard__count--']"), "The panel must show no count at 0");
        }
    }

    /// <summary>
    /// Verify the runtime warnings panel renders rows, link and footer
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task DashboardRuntimeWarningsPanelRendersRowsAndFooter()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();
            var imageId = Guid.NewGuid();

            dashboard.RuntimeWarningCount = 7;
            dashboard.RuntimeWarnings = [
                                            new DashboardRuntimeWarningItemData
                                            {
                                                Id = imageId,
                                                Name = "company/api",
                                                BaseRuntimeAlertSummary = "Base runtime 8.0 is outdated"
                                            }
                                        ];

            var component = RenderDashboard(testContext, dashboard, true);

            var panel = FindPanel(component, "Own base runtime warnings");
            var row = panel.QuerySelector("ul.dug-dashboard__list > li > a.dug-dashboard__row")!;
            var footer = panel.QuerySelector("a.dug-dashboard__footer-link")!;

            Assert.AreEqual($"/my-images/{imageId}", row.GetAttribute("href"), "The row must open the image detail");
            Assert.Contains("company/api", row.TextContent, "The row must show the image name");
            Assert.Contains("Base runtime 8.0 is outdated", row.TextContent, "The row must show the alert summary");
            Assert.AreEqual("6 more in My Images", footer.TextContent.Trim(), "The footer must name the remainder");
            Assert.AreEqual("/my-images", footer.GetAttribute("href"), "The footer must open the My Images page");
        }
    }

    /// <summary>
    /// Verify the runtime warnings panel has no footer when all entries are shown
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task DashboardRuntimeWarningsPanelWithAllEntriesShownRendersNoFooter()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = RenderDashboard(testContext, CreateDashboard(), true);

            var panel = FindPanel(component, "Own base runtime warnings");

            Assert.AreEqual(2,
                            panel.QuerySelectorAll("a.dug-dashboard__row").Length,
                            "The panel must show both warnings");
            Assert.IsNull(panel.QuerySelector("a.dug-dashboard__footer-link"), "The panel must have no footer when nothing remains");
        }
    }

    /// <summary>
    /// Verify the runtime warnings panel is hidden without an account and without warnings
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task DashboardRuntimeWarningsPanelWithoutAccountAndWarningsIsHidden()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();

            dashboard.RuntimeWarningCount = 0;
            dashboard.RuntimeWarnings = [];

            var component = RenderDashboard(testContext, dashboard);

            var titles = component.FindAll("section.dug-panel h2")
                                  .Select(title => title.TextContent.Trim())
                                  .ToList();

            Assert.DoesNotContain("Own base runtime warnings", titles, "The runtime warnings panel must not be rendered");
            Assert.Contains("Updates available", titles, "The other panels must still be rendered");
        }
    }

    /// <summary>
    /// Verify the runtime warnings panel with an account and without warnings shows its empty text
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task DashboardRuntimeWarningsPanelWithAccountAndNoWarningsRendersEmptyText()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();

            dashboard.RuntimeWarningCount = 0;
            dashboard.RuntimeWarnings = [];

            var component = RenderDashboard(testContext, dashboard, true);

            var panel = FindPanel(component, "Own base runtime warnings");

            Assert.AreEqual("No runtime warnings.", panel.QuerySelector("p.dug-dashboard__empty")!.TextContent.Trim(), "The panel must show its empty text");
            Assert.IsNull(panel.QuerySelector("[class*='dug-dashboard__count--']"), "The panel must show no count at 0");
        }
    }

    /// <summary>
    /// Verify the scan panel renders the strip, the count line, the problem line and the link
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task DashboardScanPanelRendersStripCountsProblemLineAndLink()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();
            var failed = CreateScan("Failed", "Registry", "nginx:latest", new DateTimeOffset(2026, 11, 14, 9, 42, 0, TimeSpan.Zero));

            failed.ErrorMessage = "registry unreachable";
            dashboard.RecentScans = [
                                        failed,
                                        CreateScan("Succeeded", "Vulnerability refresh", null, new DateTimeOffset(2026, 11, 14, 8, 0, 0, TimeSpan.Zero)),
                                        CreateScan("Succeeded", "Runtime", "local", new DateTimeOffset(2026, 11, 14, 7, 0, 0, TimeSpan.Zero)),
                                        CreateScan("Running", "Runtime", "local", new DateTimeOffset(2026, 11, 14, 6, 0, 0, TimeSpan.Zero))
                                    ];

            var component = RenderDashboard(testContext, dashboard);

            var panel = FindPanel(component, "Last 10 scans");
            var strip = panel.QuerySelector(".dug-scan-strip")!;
            var segments = strip.QuerySelectorAll("li[class*='dug-scan-strip__segment--']");
            var classNames = segments.Select(segment => segment.ClassName!.Split(' ').Single(name => name.StartsWith("dug-scan-strip__segment--", StringComparison.Ordinal)))
                                     .ToList();
            var footer = panel.QuerySelector("a.dug-dashboard__footer-link")!;

            Assert.AreEqual("ol", strip.LocalName, "The strip must be an ordered list");
            Assert.IsNull(strip.GetAttribute("role"), "The strip must carry no role that replaces its list role");
            Assert.AreEqual("2 succeeded, 1 running, 1 failed", strip.GetAttribute("aria-label"), "The strip must be named by the counts");
            Assert.AreSequenceEqual(new List<string>
                                    {
                                        "dug-scan-strip__segment--failed",
                                        "dug-scan-strip__segment--succeeded",
                                        "dug-scan-strip__segment--succeeded",
                                        "dug-scan-strip__segment--running"
                                    },
                                    classNames,
                                    "The segments must follow the run order, newest first, with one status class each");
            Assert.AreEqual("Registry · nginx:latest · Failed · 2026-11-14 09:42 UTC", segments[0].GetAttribute("title"), "The segment must carry the tooltip text");
            Assert.AreEqual("Vulnerability refresh · Succeeded · 2026-11-14 08:00 UTC", segments[1].GetAttribute("title"), "A run without a target must leave out the target");
            Assert.AreEqual("2 succeeded · 1 running · 1 failed", Normalize(panel.QuerySelector("p.dug-dashboard__scan-counts")!.TextContent), "The count line must list the counts");
            Assert.AreEqual("1 failed", panel.QuerySelector("p.dug-dashboard__scan-counts strong.dug-dashboard__scan-failed")!.TextContent.Trim(), "The failed count must be emphasized");
            Assert.AreEqual("nginx:latest · registry unreachable", Normalize(panel.QuerySelector("p.dug-dashboard__scan-problem")!.TextContent), "The problem line must name the newest failed run");
            Assert.AreEqual("Open scan history", footer.TextContent.Trim(), "The footer must offer the scan history");
            Assert.AreEqual("/scan-history", footer.GetAttribute("href"), "The footer must open the scan history");
        }
    }

    /// <summary>
    /// Verify the strip is a list named by the counts with one item per run, newest first, each holding the run's status text
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task DashboardScanPanelRendersRunsAsListWithStatusText()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();
            var failed = CreateScan("Failed", "Registry", "nginx:latest", new DateTimeOffset(2026, 11, 14, 9, 42, 0, TimeSpan.Zero));
            var succeeded = CreateScan("Succeeded", "Vulnerability refresh", null, new DateTimeOffset(2026, 11, 14, 8, 0, 0, TimeSpan.Zero));
            var running = CreateScan("Running", "Runtime", "local", new DateTimeOffset(2026, 11, 14, 6, 0, 0, TimeSpan.Zero));

            dashboard.RecentScans = [failed, succeeded, running];

            var component = RenderDashboard(testContext, dashboard);

            var panel = FindPanel(component, "Last 10 scans");
            var strip = panel.QuerySelector("ol.dug-scan-strip");

            Assert.IsNotNull(strip, "The strip must be an ordered list");

            var items = strip.QuerySelectorAll(":scope > li");

            Assert.AreEqual(DashboardScanStripFormatter.FormatStripLabel(DashboardScanStripFormatter.GetStatusCounts(dashboard.RecentScans)), strip.GetAttribute("aria-label"), "The list must be named by the counts");
            Assert.IsNull(strip.GetAttribute("role"), "The list must carry no role that replaces its list role");
            Assert.HasCount(3, items, "The list must hold one item per run");
            Assert.AreEqual("dug-scan-strip__segment dug-scan-strip__segment--failed|dug-scan-strip__segment dug-scan-strip__segment--succeeded|dug-scan-strip__segment dug-scan-strip__segment--running", string.Join('|', items.Select(item => item.GetAttribute("class"))), "The items must follow the run order, newest first, with the segment classes");

            for (var index = 0; index < items.Length; index++)
            {
                var scan = new[] { failed, succeeded, running }[index];
                var hidden = items[index].QuerySelectorAll("span.dug-visually-hidden");

                Assert.AreEqual(DashboardScanStripFormatter.FormatSegmentTitle(scan), items[index].GetAttribute("title"), "The item must keep the tooltip text");
                Assert.HasCount(1, hidden, "The item must hold one visually hidden text");
                Assert.AreEqual(DashboardScanStripFormatter.FormatSegmentTitle(scan), hidden[0].TextContent.Trim(), "The hidden text must be the run's segment title");
            }
        }
    }

    /// <summary>
    /// Verify the scan panel without runs shows its empty text and keeps the link
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task DashboardScanPanelWithoutRunsRendersEmptyText()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();

            dashboard.RecentScans = [];

            var component = RenderDashboard(testContext, dashboard);

            var panel = FindPanel(component, "Last 10 scans");

            Assert.AreEqual("No scans have been recorded yet.", panel.QuerySelector("p.dug-dashboard__empty")!.TextContent.Trim(), "The panel must show its empty text");
            Assert.IsNull(panel.QuerySelector(".dug-scan-strip"), "The panel must show no strip");
            Assert.IsNull(panel.QuerySelector("p.dug-dashboard__scan-counts"), "The panel must show no count line");
            Assert.IsNotNull(panel.QuerySelector("a.dug-dashboard__footer-link[href='/scan-history']"), "The scan history link must stay");
        }
    }

    /// <summary>
    /// Verify the inventory strip shows its cells under the visibility rules
    /// </summary>
    /// <param name="withAccount">Whether a Docker Hub account is configured</param>
    /// <param name="baseImageCount">Number of shared base images</param>
    /// <param name="expectedLabels">Expected labels joined with a comma</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    [DataRow(true, 2, "My Images,Observed Images,Runtime Containers,Docker Instances,Base Images")]
    [DataRow(false, 2, "Observed Images,Runtime Containers,Docker Instances,Base Images")]
    [DataRow(true, 0, "My Images,Observed Images,Runtime Containers,Docker Instances")]
    [DataRow(false, 0, "Observed Images,Runtime Containers,Docker Instances")]
    public async Task DashboardInventoryStripRendersCellsWithVisibilityRules(bool withAccount, int baseImageCount, string expectedLabels)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();

            dashboard.BaseImageCount = baseImageCount;
            dashboard.ObservedImageCount = 3;

            var component = RenderDashboard(testContext, dashboard, withAccount);

            var cells = component.FindAll("section.dug-inventory a.dug-inventory__cell");
            var labels = cells.Select(cell => cell.QuerySelector(".dug-inventory__label")!.TextContent.Trim())
                              .ToList();
            var observed = cells.Single(cell => cell.QuerySelector(".dug-inventory__label")!.TextContent.Trim() == "Observed Images");

            Assert.AreEqual(expectedLabels, string.Join(",", labels), "The strip must show the cells its visibility rules allow");
            Assert.AreEqual("/observed-images", observed.GetAttribute("href"), "The cell must link to its page");
            Assert.AreEqual("3", observed.QuerySelector(".dug-inventory__value")!.TextContent.Trim(), "The cell must show its figure");
        }
    }

    /// <summary>
    /// Verify every inventory cell links to its overview route
    /// </summary>
    /// <param name="label">Cell label</param>
    /// <param name="expectedRoute">Expected route</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("My Images", "/my-images")]
    [DataRow("Observed Images", "/observed-images")]
    [DataRow("Docker Instances", "/docker-instances")]
    [DataRow("Runtime Containers", "/runtime-containers")]
    [DataRow("Base Images", "/base-images")]
    public async Task DashboardInventoryCellLinksToItsOverviewRoute(string label, string expectedRoute)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();

            dashboard.BaseImageCount = 2;

            var component = RenderDashboard(testContext, dashboard, true);

            var cell = component.FindAll("section.dug-inventory a.dug-inventory__cell")
                                .Single(candidate => candidate.QuerySelector(".dug-inventory__label")!.TextContent.Trim() == label);

            Assert.AreEqual(expectedRoute, cell.GetAttribute("href"), $"The '{label}' cell must link to its overview route");
        }
    }

    /// <summary>
    /// Verify the all-clear state replaces the list panels by the nothing-to-do panel
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task DashboardWithoutFindingsRendersNothingToDoPanel()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = RenderDashboard(testContext, CreateAllClearDashboard(), true);

            var titles = component.FindAll("section.dug-panel h2")
                                  .Select(title => title.TextContent.Trim())
                                  .ToList();
            var nothingToDo = FindPanel(component, "Nothing to do");

            Assert.AreEqual("Everything is up to date.", Normalize(component.Find("h1.dug-dashboard__headline").TextContent), "The headline must be the all-clear sentence");
            Assert.AreEqual("No updates available, no own base runtime warnings and no vulnerabilities in running containers.",
                            Normalize(nothingToDo.QuerySelector("p.dug-dashboard__empty")!.TextContent),
                            "The panel must explain the all-clear state");
            Assert.AreSequenceEqual(new List<string>
                                    {
                                        "Nothing to do",
                                        "Last 10 scans"
                                    },
                                    titles,
                                    "Only the nothing-to-do panel and the scan panel must remain");
            Assert.IsNotNull(component.Find("section.dug-inventory"), "The inventory strip must stay");
        }
    }

    /// <summary>
    /// Verify the all-clear state keeps the scanning disabled hint
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task DashboardWithoutFindingsAndScanningDisabledRendersHintAndAllClear()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateAllClearDashboard();

            dashboard.VulnerabilityScanningEnabled = false;
            dashboard.VulnerabilityConfigurationHint = VulnerabilityConfigurationHintKind.ScanningDisabled;

            var component = RenderDashboard(testContext, dashboard);

            Assert.Contains("Vulnerability scanning is disabled", component.Markup, "The hint must be shown with the all-clear state");
            Assert.AreEqual("Everything is up to date.", Normalize(component.Find("h1.dug-dashboard__headline").TextContent), "The headline must be the all-clear sentence");
            Assert.IsNotNull(FindPanel(component, "Nothing to do"), "The nothing-to-do panel must be shown");
        }
    }

    /// <summary>
    /// Verify the dashboard shows its skeleton while loading
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task DashboardWhileLoadingRendersDashboardSkeleton()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var completion = new TaskCompletionSource<DashboardViewData>();
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetDashboardAsync(Arg.Any<CancellationToken>())
                       .Returns(completion.Task);

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton(Options.Create(new DockerUpdateGuardOptions()));

            var component = testContext.Render<DashboardPage>();

            Assert.IsNotNull(component.Find(".dug-dashboard-skeleton__headline"), "The skeleton must be shown while loading");
            Assert.IsEmpty(component.FindAll("h1.dug-dashboard__headline"), "No headline must be shown while loading");

            completion.SetResult(CreateDashboard());
        }
    }

    /// <summary>
    /// Verify a refresh signal reloads the dashboard
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task DashboardRefreshSignalReloadsDashboard()
    {
        var refreshState = new DashboardRefreshState();
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();
            var first = CreateDashboard();
            var second = CreateDashboard();

            first.Updates = [CreateUpdate("first-container", Guid.NewGuid())];
            second.Updates = [CreateUpdate("second-container", Guid.NewGuid())];
            viewService.GetDashboardAsync(Arg.Any<CancellationToken>())
                       .Returns(Task.FromResult(first), Task.FromResult(second));

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(refreshState);
            testContext.Services.AddSingleton(Options.Create(new DockerUpdateGuardOptions()));

            var component = testContext.Render<DashboardPage>();

            Assert.Contains("first-container", component.Markup, "The first load must show the first dashboard");

            await component.InvokeAsync(() => refreshState.NotifyChanged()).ConfigureAwait(false);
            await component.WaitForAssertionAsync(() => Assert.Contains("second-container", component.Markup, "The refresh must show the reloaded dashboard"),
                                                  TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify texts from outside are rendered as text and never as markup
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task DashboardRendersExternalTextAsText()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();
            var update = CreateUpdate("<script>alert(1)</script>", Guid.NewGuid());
            var failed = CreateScan("Failed", "Registry", "<img src=x>", DateTimeOffset.UtcNow);

            failed.ErrorMessage = "<b>boom</b>";
            update.AvailableUpdateVersionTag = "<i>2</i>";
            dashboard.Updates = [update];
            dashboard.Vulnerabilities = [
                                            new DashboardVulnerabilityItemData
                                            {
                                                AdvisoryId = "<u>CVE</u>",
                                                Severity = "High",
                                                AffectedPackages = ["<em>pkg</em>"]
                                            }
                                        ];
            dashboard.RecentScans = [failed];

            var component = RenderDashboard(testContext, dashboard);

            Assert.IsEmpty(component.FindAll("script"), "A container name must not become a script element");
            Assert.IsEmpty(component.FindAll("img"), "A scan target must not become an image element");
            Assert.IsEmpty(component.FindAll("main b, main i, main u, main em"), "Texts must not create formatting elements");
            Assert.Contains("<script>alert(1)</script>", FindPanel(component, "Updates available").TextContent, "The container name must be shown as text");
            Assert.Contains("<b>boom</b>", component.Find("p.dug-dashboard__scan-problem").TextContent, "The error message must be shown as text");
        }
    }

    /// <summary>
    /// Verify the problem line of the scans panel and the runtime warning detail carry the shared message class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task DashboardMessagesCarryMessageClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var dashboard = CreateDashboard();
            var failed = CreateScan("Failed", "Registry", "nginx:latest", new DateTimeOffset(2026, 11, 14, 9, 42, 0, TimeSpan.Zero));

            failed.ErrorMessage = "registry unreachable";
            dashboard.RecentScans = [failed];

            var component = RenderDashboard(testContext, dashboard);
            var messages = component.FindAll(".dug-message-text")
                                    .Select(element => Normalize(element.TextContent))
                                    .ToList();

            Assert.AreSequenceEqual(["Base runtime is outdated", "Base runtime is outdated", "nginx:latest · registry unreachable"],
                                    messages.Order(StringComparer.Ordinal).ToList(),
                                    "The problem line and each runtime warning detail must carry the message class");
        }
    }

    #endregion // Methods

    #region Helper methods

    /// <summary>
    /// Collapse runs of whitespace and trim a text
    /// </summary>
    /// <param name="text">Text</param>
    /// <returns>Normalized text</returns>
    private static string Normalize(string text)
    {
        return string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>
    /// Count the ordinal occurrences of a text
    /// </summary>
    /// <param name="text">Text to search</param>
    /// <param name="value">Text to count</param>
    /// <returns>Number of occurrences</returns>
    private static int CountOccurrences(string text, string value)
    {
        return text.Split(value, StringSplitOptions.None).Length - 1;
    }

    /// <summary>
    /// Read the title, aside and detail of a row joined with one space
    /// </summary>
    /// <param name="row">Row element</param>
    /// <returns>Joined text</returns>
    private static string ReadRowParts(AngleSharp.Dom.IElement row)
    {
        var title = Normalize(row.QuerySelector(".dug-dashboard__row-title")!.TextContent);
        var aside = Normalize(row.QuerySelector(".dug-dashboard__row-aside")!.TextContent);
        var detail = Normalize(row.QuerySelector(".dug-dashboard__row-detail")!.TextContent);

        return $"{title} {aside} {detail}";
    }

    /// <summary>
    /// Find the panel with a title
    /// </summary>
    /// <param name="component">Rendered page</param>
    /// <param name="title">Panel title</param>
    /// <returns>Panel element</returns>
    private static AngleSharp.Dom.IElement FindPanel(IRenderedComponent<DashboardPage> component, string title)
    {
        return component.FindAll("section.dug-panel")
                        .Single(panel => panel.QuerySelector("h2")?.TextContent.Trim() == title);
    }

    /// <summary>
    /// Render the dashboard with the given data
    /// </summary>
    /// <param name="testContext">bUnit test context</param>
    /// <param name="dashboard">Dashboard data</param>
    /// <param name="withAccount">Whether a Docker Hub account is configured</param>
    /// <returns>Rendered page</returns>
    private static IRenderedComponent<DashboardPage> RenderDashboard(BunitContext testContext, DashboardViewData dashboard, bool withAccount = false)
    {
        var viewService = Substitute.For<IApplicationViewService>();
        var options = new DockerUpdateGuardOptions();

        if (withAccount)
        {
            options.DockerHub.UserName = "octocat";
            options.DockerHub.Pat = "token";
        }

        viewService.GetDashboardAsync(Arg.Any<CancellationToken>())
                   .Returns(Task.FromResult(dashboard));

        testContext.Services.AddSingleton(viewService);
        testContext.Services.AddSingleton(new DashboardRefreshState());
        testContext.Services.AddSingleton(Options.Create(options));
        testContext.AddBunitPersistentComponentState();

        return testContext.Render<DashboardPage>();
    }

    /// <summary>
    /// Create a dashboard with an entry in every list: 7 updates, 31 vulnerabilities and 2 runtime warnings, of which 1 is listed
    /// </summary>
    /// <returns>Dashboard data</returns>
    private static DashboardViewData CreateDashboard()
    {
        return new DashboardViewData
               {
                   UpdateCount = 7,
                   Updates = [CreateUpdate("web-1", Guid.NewGuid())],
                   VulnerabilityCount = 31,
                   Vulnerabilities = [
                                         new DashboardVulnerabilityItemData
                                         {
                                             AdvisoryId = "CVE-2026-0001",
                                             Severity = "High",
                                             AffectedContainerCount = 1
                                         }
                                     ],
                   VulnerabilityAdvisorySeveritySummary = new VulnerabilitySeveritySummaryViewData
                                                          {
                                                              HighCount = 31
                                                          },
                   RuntimeWarningCount = 2,
                   RuntimeWarnings = [
                                         new DashboardRuntimeWarningItemData
                                         {
                                             Id = Guid.NewGuid(),
                                             Name = "company/api",
                                             BaseRuntimeAlertSummary = "Base runtime is outdated"
                                         },
                                         new DashboardRuntimeWarningItemData
                                         {
                                             Id = Guid.NewGuid(),
                                             Name = "company/worker",
                                             BaseRuntimeAlertSummary = "Base runtime is outdated"
                                         }
                                     ],
                   VulnerabilityScanningEnabled = true
               };
    }

    /// <summary>
    /// Create a dashboard without any finding
    /// </summary>
    /// <returns>Dashboard data</returns>
    private static DashboardViewData CreateAllClearDashboard()
    {
        return new DashboardViewData
               {
                   VulnerabilityScanningEnabled = true,
                   RecentScans = [CreateScan("Succeeded", "Runtime", "local", DateTimeOffset.UtcNow)]
               };
    }

    /// <summary>
    /// Create an update entry with an alias tag and an available tag
    /// </summary>
    /// <param name="containerName">Container name</param>
    /// <param name="instanceId">Docker instance identifier</param>
    /// <returns>Update entry</returns>
    private static DashboardUpdateItemData CreateUpdate(string containerName, Guid instanceId)
    {
        return new DashboardUpdateItemData
               {
                   DockerInstanceId = instanceId,
                   ContainerId = $"container-{containerName}",
                   ContainerName = containerName,
                   DockerInstanceName = "docker-a",
                   CurrentTag = "latest",
                   ResolvedVersionTag = "1.25.3",
                   AvailableUpdateVersionTag = "1.26.0"
               };
    }

    /// <summary>
    /// Create a scan
    /// </summary>
    /// <param name="status">Status</param>
    /// <param name="type">Type</param>
    /// <param name="subjectName">Target</param>
    /// <param name="startedAtUtc">Start</param>
    /// <returns>Scan</returns>
    private static ScanHistoryItemData CreateScan(string status, string type, string? subjectName, DateTimeOffset startedAtUtc)
    {
        return new ScanHistoryItemData
               {
                   Id = Guid.NewGuid(),
                   Status = status,
                   Type = type,
                   SubjectName = subjectName,
                   StartedAtUtc = startedAtUtc
               };
    }

    /// <summary>
    /// Render the dashboard for a vulnerability configuration hint and return its markup
    /// </summary>
    /// <param name="testContext">bUnit test context</param>
    /// <param name="hintKind">Vulnerability configuration hint kind</param>
    /// <returns>Rendered markup</returns>
    private static string RenderDashboardMarkup(BunitContext testContext, VulnerabilityConfigurationHintKind hintKind)
    {
        var viewService = Substitute.For<IApplicationViewService>();

        viewService.GetDashboardAsync(Arg.Any<CancellationToken>())
                   .Returns(Task.FromResult(new DashboardViewData
                                            {
                                                VulnerabilityScanningEnabled = hintKind != VulnerabilityConfigurationHintKind.ScanningDisabled,
                                                VulnerabilityConfigurationHint = hintKind,
                                            }));

        testContext.Services.AddSingleton(viewService);
        testContext.Services.AddSingleton(new DashboardRefreshState());
        testContext.Services.AddSingleton(Options.Create(new DockerUpdateGuardOptions()));

        var component = testContext.Render<DashboardPage>();

        return component.Markup;
    }

    #endregion // Helper methods
}