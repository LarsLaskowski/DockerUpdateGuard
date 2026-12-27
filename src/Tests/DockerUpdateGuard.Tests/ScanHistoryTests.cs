using Bunit;

using DockerUpdateGuard.Components.Pages;
using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="ScanHistory"/>
/// </summary>
[TestClass]
public class ScanHistoryTests
{
    #region Methods

    /// <summary>
    /// Verify the page description names only the run types that are recorded
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task ScanHistoryPageDescriptionNamesOnlyRecordedRunTypes()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetScanHistoryAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
                       .Returns([]);

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(Substitute.For<IVulnerabilityEnrichmentService>());
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton<IOptionsMonitor<DockerUpdateGuardOptions>>(CreateOptionsMonitor(enabled: false));

            var component = testContext.Render<ScanHistory>();
            var description = component.Find("p.dug-page-header__description").TextContent.Trim();
            var lowerCaseDescription = description.ToLowerInvariant();

            Assert.AreEqual("Image, runtime container and vulnerability scan runs with trigger, target and outcome.",
                            description,
                            "The description must name exactly the recorded run types");
            Assert.DoesNotContain("discovery", lowerCaseDescription, "The description must not claim discovery runs");
            Assert.DoesNotContain("cleanup", lowerCaseDescription, "The description must not claim cleanup runs");
        }
    }

    /// <summary>
    /// Verify the refresh button is shown and triggers the enrichment service when scanning is enabled
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task ScanHistoryVulnerabilitiesEnabledClickingRefreshTriggersEnrichment()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();
            var enrichmentService = Substitute.For<IVulnerabilityEnrichmentService>();

            viewService.GetScanHistoryAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
                       .Returns([
                                    new()
                                    {
                                        Type = "Vulnerability",
                                        Status = "Succeeded",
                                        TriggerSource = "Manual",
                                        StartedAtUtc = DateTimeOffset.UtcNow,
                                    }
                                ]);

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(enrichmentService);
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton<IOptionsMonitor<DockerUpdateGuardOptions>>(CreateOptionsMonitor(enabled: true));

            var component = testContext.Render<ScanHistory>();

            Assert.Contains("Refresh vulnerabilities", component.Markup, "The refresh button must be shown when vulnerability scanning is enabled");

            await component.Find("button").ClickAsync().ConfigureAwait(false);

            await enrichmentService.Received(1).RefreshAsync(ScanTriggerSource.Manual, Arg.Any<CancellationToken>()).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify a signed-in user without the role for container actions refreshes the vulnerabilities
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task ScanHistoryWithoutRoleRefreshesVulnerabilitiesAsync()
    {
        var logger = new TestLogger<ScanHistory>();
        var viewService = Substitute.For<IApplicationViewService>();
        var enrichmentService = Substitute.For<IVulnerabilityEnrichmentService>();
        var testContext = BlazorTestContextFactory.Create();

        viewService.GetScanHistoryAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);

        await using (testContext)
        {
            testContext.AddSignedInUser(SignedInUserFactory.Create("alice"));
            testContext.Services.AddSingleton<ILogger<ScanHistory>>(logger);
            testContext.Services.AddSingleton<IOptionsMonitor<DockerUpdateGuardOptions>>(CreateOptionsMonitor(enabled: true));
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton(enrichmentService);
            testContext.Services.AddSingleton(viewService);

            var page = testContext.Render<ScanHistory>();
            var refreshButton = page.FindAll("button").Single(button => button.TextContent.Contains("Refresh vulnerabilities"));

            await refreshButton.ClickAsync().ConfigureAwait(false);

            await enrichmentService.Received(1).RefreshAsync(ScanTriggerSource.Manual, Arg.Any<CancellationToken>()).ConfigureAwait(false);

            Assert.IsEmpty(logger.Entries, "The refresh must not fail without the role");
        }
    }

    /// <summary>
    /// Verify the refresh button is hidden when scanning is disabled
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task ScanHistoryVulnerabilitiesDisabledHidesRefreshButton()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetScanHistoryAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
                       .Returns([]);

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(Substitute.For<IVulnerabilityEnrichmentService>());
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton<IOptionsMonitor<DockerUpdateGuardOptions>>(CreateOptionsMonitor(enabled: false));

            var component = testContext.Render<ScanHistory>();

            Assert.DoesNotContain("Refresh vulnerabilities", component.Markup, "The refresh button must be hidden when vulnerability scanning is disabled");
        }
    }

    /// <summary>
    /// Verify a surfaced enrichment failure shows a fixed reason instead of the exception message and logs the exception
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task ScanHistoryRefreshFailureShowsFixedReasonAndLogs()
    {
        var exception = new InvalidOperationException("connection to db.internal.test:5432 refused");
        var logger = new TestLogger<ScanHistory>();

        var testContext = CreateFailingRefreshContext(exception, logger);

        await using (testContext)
        {
            var component = testContext.Render<ScanHistory>();

            await component.Find("button").ClickAsync().ConfigureAwait(false);

            UserActionFailureAssert.AssertShown(component.Markup, "Vulnerability refresh failed: unexpected error", "db.internal.test", "refused");
            UserActionFailureAssert.AssertLogged(logger, "VulnerabilityRefresh", exception);
        }
    }

    /// <summary>
    /// Verify a connection failure shows the connection-failed reason without the host named by the exception
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task ScanHistoryRefreshConnectionFailureShowsConnectionFailedReason()
    {
        var exception = new HttpRequestException("No connection could be made to db.internal.test:5432");

        var testContext = CreateFailingRefreshContext(exception, new TestLogger<ScanHistory>());

        await using (testContext)
        {
            var component = testContext.Render<ScanHistory>();

            await component.Find("button").ClickAsync().ConfigureAwait(false);

            UserActionFailureAssert.AssertShown(component.Markup, "Vulnerability refresh failed: connection failed", "db.internal.test");
        }
    }

    /// <summary>
    /// Verify the estimated next scheduled vulnerability refresh is shown when scanning is enabled
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task ScanHistoryVulnerabilitiesEnabledShowsNextScheduledRefresh()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();
            var nextRefreshUtc = new DateTimeOffset(2026, 7, 29, 20, 30, 0, TimeSpan.FromHours(2));

            viewService.GetScanHistoryAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
                       .Returns([]);
            viewService.GetVulnerabilityScheduleAsync(Arg.Any<CancellationToken>())
                       .Returns(new VulnerabilityScheduleViewData
                                {
                                    VulnerabilityScanningEnabled = true,
                                    NextVulnerabilityRefreshUtc = nextRefreshUtc,
                                });

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(Substitute.For<IVulnerabilityEnrichmentService>());
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton<IOptionsMonitor<DockerUpdateGuardOptions>>(CreateOptionsMonitor(enabled: true));

            var component = testContext.Render<ScanHistory>();

            Assert.Contains("Next scheduled vulnerability refresh:",
                            component.Markup,
                            "The page header must show the estimated next scheduled vulnerability refresh");
            Assert.Contains("2026-07-29 18:30 UTC",
                            component.Markup,
                            "The estimated next scheduled vulnerability refresh must be rendered as a UTC timestamp");
        }
    }

    /// <summary>
    /// Verify the no-run-yet variant is shown when no vulnerability run was recorded
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task ScanHistoryWithoutRecordedVulnerabilityRunShowsShortlyHint()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetScanHistoryAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
                       .Returns([]);
            viewService.GetVulnerabilityScheduleAsync(Arg.Any<CancellationToken>())
                       .Returns(new VulnerabilityScheduleViewData
                                {
                                    VulnerabilityScanningEnabled = true,
                                });

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(Substitute.For<IVulnerabilityEnrichmentService>());
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton<IOptionsMonitor<DockerUpdateGuardOptions>>(CreateOptionsMonitor(enabled: true));

            var component = testContext.Render<ScanHistory>();

            Assert.Contains("Next scheduled vulnerability refresh: shortly (no run recorded yet)",
                            component.Markup,
                            "The page header must fall back to the no-run-yet variant when no vulnerability run was recorded");
        }
    }

    /// <summary>
    /// Verify the next scheduled vulnerability refresh is hidden when scanning is disabled
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task ScanHistoryVulnerabilitiesDisabledHidesNextScheduledRefresh()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetScanHistoryAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
                       .Returns([]);
            viewService.GetVulnerabilityScheduleAsync(Arg.Any<CancellationToken>())
                       .Returns(new VulnerabilityScheduleViewData());

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(Substitute.For<IVulnerabilityEnrichmentService>());
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton<IOptionsMonitor<DockerUpdateGuardOptions>>(CreateOptionsMonitor(enabled: false));

            var component = testContext.Render<ScanHistory>();

            Assert.DoesNotContain("Next scheduled vulnerability refresh",
                                  component.Markup,
                                  "The next scheduled vulnerability refresh must be hidden when vulnerability scanning is disabled");
        }
    }

    /// <summary>
    /// Verify a failed first load shows the fixed error alert in place of the skeleton and logs the failure once
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [TestCategory("AC2")]
    public async Task ScanHistoryLoadFailureShowsFixedErrorAndLogs()
    {
        var exception = new InvalidOperationException("secret text");
        var logger = new TestLogger<ScanHistory>();
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetScanHistoryAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
                       .Returns(Task.FromException<IReadOnlyList<ScanHistoryItemData>>(exception));

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(Substitute.For<IVulnerabilityEnrichmentService>());
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton((IOptionsMonitor<DockerUpdateGuardOptions>)CreateOptionsMonitor(enabled: false));
            testContext.Services.AddSingleton<ILogger<ScanHistory>>(logger);

            var page = testContext.Render<ScanHistory>();

            await DetailPageAssert.AssertLoadErrorAsync(page, "Loading the scan history failed: unexpected error", "secret text").ConfigureAwait(false);
            DetailPageAssert.AssertLoadLoggedOnce(logger, "LoadScanHistory", exception);
        }
    }

    /// <summary>
    /// Verify a failing schedule call shows no part of the data (no scan row, no next-refresh caption) and keeps the refresh button enabled
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task ScanHistoryScheduleLoadFailureShowsNoScheduleAndKeepsRefreshEnabled()
    {
        var exception = new InvalidOperationException("secret text");
        var logger = new TestLogger<ScanHistory>();
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetScanHistoryAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
                       .Returns([
                                    new()
                                    {
                                        Type = "Vulnerability",
                                        Status = "Succeeded",
                                        TriggerSource = "Manual",
                                        SubjectName = "unique-scan-subject",
                                        StartedAtUtc = DateTimeOffset.UtcNow,
                                    }
                                ]);
            viewService.GetVulnerabilityScheduleAsync(Arg.Any<CancellationToken>())
                       .Returns(Task.FromException<VulnerabilityScheduleViewData>(exception));

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(Substitute.For<IVulnerabilityEnrichmentService>());
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton<IOptionsMonitor<DockerUpdateGuardOptions>>(CreateOptionsMonitor(enabled: true));
            testContext.Services.AddSingleton<ILogger<ScanHistory>>(logger);

            var page = testContext.Render<ScanHistory>();

            await DetailPageAssert.AssertLoadErrorAsync(page,
                                                        "Loading the scan history failed: unexpected error",
                                                        "secret text",
                                                        "unique-scan-subject",
                                                        "Next scheduled vulnerability refresh").ConfigureAwait(false);

            var refreshButton = page.FindAll("button").SingleOrDefault(button => button.TextContent.Contains("Refresh vulnerabilities"));

            Assert.IsNotNull(refreshButton, "The refresh button must stay present");
            Assert.IsFalse(refreshButton.HasAttribute("disabled"), "The refresh button must stay enabled");
            DetailPageAssert.AssertLoadLoggedOnce(logger, "LoadScanHistory", exception);
        }
    }

    /// <summary>
    /// Verify the scan history table shows the scan status as an indicator in its tone
    /// </summary>
    /// <param name="status">Scan status</param>
    /// <param name="tone">Expected tone CSS name</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("Succeeded", "success")]
    [DataRow("Partial", "warning")]
    [DataRow("NotScanned", "neutral")]
    public async Task ScanHistoryStatusShowsIndicatorInToneAsync(string status, string tone)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetScanHistoryAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
                       .Returns([
                                    new()
                                    {
                                        Type = "Registry",
                                        Status = status,
                                        TriggerSource = "Manual",
                                        StartedAtUtc = DateTimeOffset.UtcNow,
                                    }
                                ]);

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(Substitute.For<IVulnerabilityEnrichmentService>());
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton<IOptionsMonitor<DockerUpdateGuardOptions>>(CreateOptionsMonitor(enabled: false));

            var page = testContext.Render<ScanHistory>();

            await page.WaitForAssertionAsync(() => Assert.IsNotEmpty(page.FindAll("td[data-label='Status']"), "The page must render the status cell"),
                                             TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            ListPageAssert.AssertIndicator(page.Find("td[data-label='Status']"), status, tone);
        }
    }

    /// <summary>
    /// Create a test context whose vulnerability refresh throws the given exception
    /// </summary>
    /// <param name="exception">Exception thrown by the refresh</param>
    /// <param name="logger">Logger registered for the page</param>
    /// <returns>Test context</returns>
    private static BunitContext CreateFailingRefreshContext(Exception exception, TestLogger<ScanHistory> logger)
    {
        var testContext = BlazorTestContextFactory.Create();
        var viewService = Substitute.For<IApplicationViewService>();
        var enrichmentService = Substitute.For<IVulnerabilityEnrichmentService>();

        viewService.GetScanHistoryAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
                   .Returns([]);
        enrichmentService.RefreshAsync(Arg.Any<ScanTriggerSource>(), Arg.Any<CancellationToken>())
                         .Returns(Task.FromException(exception));

        testContext.Services.AddSingleton(viewService);
        testContext.Services.AddSingleton(enrichmentService);
        testContext.Services.AddSingleton(new DashboardRefreshState());
        testContext.Services.AddSingleton<IOptionsMonitor<DockerUpdateGuardOptions>>(CreateOptionsMonitor(enabled: true));
        testContext.Services.AddSingleton<ILogger<ScanHistory>>(logger);

        return testContext;
    }

    /// <summary>
    /// Create an options monitor for the tests
    /// </summary>
    /// <param name="enabled">Whether vulnerability scanning is enabled</param>
    /// <returns>Options monitor</returns>
    private static TestOptionsMonitor<DockerUpdateGuardOptions> CreateOptionsMonitor(bool enabled)
    {
        return new TestOptionsMonitor<DockerUpdateGuardOptions>(new DockerUpdateGuardOptions
                                                                {
                                                                    Vulnerabilities = new VulnerabilityOptions
                                                                                      {
                                                                                          Enabled = enabled,
                                                                                          Provider = enabled ? VulnerabilityProviderKind.Trivy : VulnerabilityProviderKind.None,
                                                                                      },
                                                                });
    }

    #endregion // Methods
}