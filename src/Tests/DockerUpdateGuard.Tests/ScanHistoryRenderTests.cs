using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Components.Pages;
using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Render tests for <see cref="ScanHistory"/>
/// </summary>
[TestClass]
public class ScanHistoryRenderTests
{
    #region Constants

    /// <summary>
    /// Class of the page's table
    /// </summary>
    private const string TableClass = "scan-history-table";

    /// <summary>
    /// Class of the error cell of a failed run
    /// </summary>
    private const string FailedErrorClass = "scan-history-table__error--failed";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Column heads in order
    /// </summary>
    private static readonly string[] _columnHeads = ["Type", "Status", "Trigger", "Target", "Started", "Error"];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify the page shows one header without eyebrow and one panel with the status counts in the fixed order as meta
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task ScanHistoryRenderShowsHeaderWithoutEyebrowAndPanelMeta()
    {
        var testContext = CreateContext([CreateScan("Failed"), CreateScan("Succeeded"), CreateScan("Succeeded"), CreateScan("Running"), CreateScan("Partial")], false);

        await using (testContext)
        {
            var page = testContext.Render<ScanHistory>();

            ListPageAssert.AssertHeader(page, "Scan History", "Image, runtime container and vulnerability scan runs with trigger, target and outcome.");
            ListPageAssert.AssertPanel(page, "Latest 20 runs", "2 succeeded · 1 running · 1 partial · 1 failed");
            Assert.HasCount(1, page.FindAll("section.dug-panel"), "The page must show exactly one panel");
        }
    }

    /// <summary>
    /// Verify the error cell is marked as failed only for a failed run, and stays empty for a run without an error
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task ScanHistoryRenderErrorCellIsDangerOnlyForFailedRun()
    {
        var failed = CreateScan("Failed");
        var partial = CreateScan("Partial");
        var succeeded = CreateScan("Succeeded");

        failed.ErrorMessage = "Registry answered with 500";
        partial.ErrorMessage = "2 of 3 tags could not be read";

        var testContext = CreateContext([failed, partial, succeeded], false);

        await using (testContext)
        {
            var page = testContext.Render<ScanHistory>();
            var failedCell = ListPageAssert.FindCell(page, 0, "Error");
            var partialCell = ListPageAssert.FindCell(page, 1, "Error");
            var emptyCell = ListPageAssert.FindCell(page, 2, "Error");

            Assert.AreEqual("Registry answered with 500", failedCell.TextContent.Trim(), "The failed run must show its stored message");
            Assert.IsTrue(HasFailedMarker(failedCell), "The error of a failed run must carry the danger marker");
            Assert.AreEqual("2 of 3 tags could not be read", partialCell.TextContent.Trim(), "A partial run must show its stored message");
            Assert.IsFalse(HasFailedMarker(partialCell), "The error of a run that did not fail must not carry the danger marker");
            Assert.AreEqual(string.Empty, emptyCell.TextContent.Trim(), "A run without an error must leave the cell empty");
            Assert.IsFalse(HasFailedMarker(emptyCell), "An empty error cell must not carry the danger marker");
        }
    }

    /// <summary>
    /// Verify the schedule line stands before the refresh button in the header's action
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task ScanHistoryRenderScheduleLineStandsBeforeButton()
    {
        var testContext = CreateContext([CreateScan("Succeeded")], true);

        await using (testContext)
        {
            var page = testContext.Render<ScanHistory>();
            var actions = page.Find("div.dug-page-header__actions");
            var markup = actions.InnerHtml;
            var scheduleAt = markup.IndexOf("Next scheduled vulnerability refresh: 2026-07-29 18:30 UTC", StringComparison.Ordinal);
            var buttonAt = markup.IndexOf("<button", StringComparison.Ordinal);

            Assert.IsGreaterThanOrEqualTo(0, scheduleAt, "The action must carry the schedule line");
            Assert.IsGreaterThanOrEqualTo(0, buttonAt, "The action must carry the refresh button");
            Assert.IsLessThan(buttonAt, scheduleAt, "The schedule line must stand to the left of the button");
            Assert.AreEqual("Refresh vulnerabilities", actions.QuerySelector("button")?.TextContent.Trim(), "The primary button must read Refresh vulnerabilities");
            Assert.IsNotNull(actions.QuerySelector("button.mud-button-filled-primary"), "The refresh button must be the primary button");
        }
    }

    /// <summary>
    /// Verify the table switches to cards below 960 px and labels every cell with its head
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task ScanHistoryRenderTableSwitchesToCardsBelow960Px()
    {
        var testContext = CreateContext([CreateScan("Succeeded")], false);

        await using (testContext)
        {
            var page = testContext.Render<ScanHistory>();

            ListPageAssert.AssertCardLayout(page, TableClass, _columnHeads);
        }
    }

    /// <summary>
    /// Verify an empty list shows the empty state in a panel of its own, without table and meta
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task ScanHistoryRenderEmptyListShowsEmptyStateWithoutTable()
    {
        var testContext = CreateContext([], false);

        await using (testContext)
        {
            var page = testContext.Render<ScanHistory>();

            Assert.AreEqual("No scan history exists yet.", page.Find(".empty-state-panel").TextContent.Trim(), "The empty state must show today's text");
            Assert.IsEmpty(page.FindAll("table"), "The table must not be shown for an empty list");
            Assert.IsEmpty(page.FindAll(".dug-panel__meta"), "The meta text must not be shown for an empty list");
        }
    }

    /// <summary>
    /// Verify the table has the six column heads in order
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task ScanHistoryRenderShowsColumnHeadsInOrder()
    {
        var testContext = CreateContext([CreateScan("Succeeded")], false);

        await using (testContext)
        {
            var page = testContext.Render<ScanHistory>();

            Assert.AreSequenceEqual(_columnHeads, ListPageAssert.GetHeads(page), "The heads must be the six columns in order");
        }
    }

    /// <summary>
    /// Verify a pending load shows the table skeleton with the panel title, and neither table nor empty state
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task ScanHistoryRenderLoadingShowsSkeletonWithPanelTitle()
    {
        var testContext = CreateContext([], false);

        await using (testContext)
        {
            var pending = new TaskCompletionSource<IReadOnlyList<ScanHistoryItemData>>();

            testContext.Services.GetRequiredService<IApplicationViewService>()
                                .GetScanHistoryAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
                                .Returns(pending.Task);

            var page = testContext.Render<ScanHistory>();

            Assert.AreEqual("Latest 20 runs", page.FindComponent<TableSkeleton>().Instance.Title, "The skeleton must carry the panel title");
            Assert.IsEmpty(page.FindAll("table"), "The table must not be shown while loading");
            Assert.IsEmpty(page.FindAll(".empty-state-panel"), "The empty state must not be shown while loading");

            pending.SetResult([]);
            await page.WaitForAssertionAsync(() => Assert.IsEmpty(page.FindAll(".mud-skeleton"), "The skeleton must disappear after the load"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify the refresh button is disabled and names the running refresh while it runs, and reads Refresh vulnerabilities again after it
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task ScanHistoryRenderRefreshWhileRunningDisablesButtonAndShowsProgress()
    {
        var testContext = CreateContext([CreateScan("Succeeded")], true);

        await using (testContext)
        {
            var pending = new TaskCompletionSource();

            testContext.Services.GetRequiredService<IVulnerabilityEnrichmentService>()
                                .RefreshAsync(Arg.Any<ScanTriggerSource>(), Arg.Any<CancellationToken>())
                                .Returns(pending.Task);

            var page = testContext.Render<ScanHistory>();
            var click = page.Find("div.dug-page-header__actions button").ClickAsync();

            await page.WaitForAssertionAsync(() =>
                                             {
                                                 var button = page.Find("div.dug-page-header__actions button");

                                                 Assert.AreEqual("Refreshing vulnerabilities...", button.TextContent.Trim(), "The button must name the running refresh");
                                                 Assert.IsNotNull(button.GetAttribute("disabled"), "The button must be disabled while the refresh runs");
                                             },
                                             TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            pending.SetResult();
            await click.ConfigureAwait(false);
            await page.WaitForAssertionAsync(() => Assert.AreEqual("Refresh vulnerabilities", page.Find("div.dug-page-header__actions button").TextContent.Trim(), "The button must read Refresh vulnerabilities again"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify the error message of a failed and of a partial run carries the shared message class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task ScanHistoryRenderErrorCarriesMessageClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var failed = CreateScan("Failed");
            var partial = CreateScan("Partial");

            failed.ErrorMessage = "Registry answered with 500";
            partial.ErrorMessage = "2 of 3 tags could not be read";

            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetScanHistoryAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
                       .Returns([failed, partial]);
            viewService.GetVulnerabilityScheduleAsync(Arg.Any<CancellationToken>())
                       .Returns(new VulnerabilityScheduleViewData());
            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(Substitute.For<IVulnerabilityEnrichmentService>());
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton<IOptionsMonitor<DockerUpdateGuardOptions>>(new TestOptionsMonitor<DockerUpdateGuardOptions>(new DockerUpdateGuardOptions()));

            var page = testContext.Render<ScanHistory>();
            var messages = page.FindAll("tbody td[data-label='Error'] .dug-message-text")
                               .Select(element => element.TextContent.Trim())
                               .ToList();

            Assert.AreSequenceEqual(["Registry answered with 500", "2 of 3 tags could not be read"], messages, "The errors of failed and partial runs must carry the message class");
        }
    }

    #endregion // Methods

    #region Helper methods

    /// <summary>
    /// Determine whether the error cell or an element inside it carries the failed marker
    /// </summary>
    /// <param name="cell">Error cell</param>
    /// <returns><c>true</c> when marked</returns>
    private static bool HasFailedMarker(AngleSharp.Dom.IElement cell)
    {
        return cell.ClassList.Contains(FailedErrorClass) || cell.QuerySelector($".{FailedErrorClass}") is not null;
    }

    /// <summary>
    /// Create a run
    /// </summary>
    /// <param name="status">Run status</param>
    /// <returns>Run</returns>
    private static ScanHistoryItemData CreateScan(string status)
    {
        return new ScanHistoryItemData
               {
                   Id = Guid.NewGuid(),
                   Type = "Registry",
                   Status = status,
                   TriggerSource = "Manual",
                   SubjectName = "web",
                   StartedAtUtc = new DateTimeOffset(2026, 11, 23, 21, 27, 0, TimeSpan.Zero),
               };
    }

    /// <summary>
    /// Create a test context with the page's services
    /// </summary>
    /// <param name="scans">Listed runs</param>
    /// <param name="vulnerabilitiesEnabled">Whether vulnerability scanning is enabled</param>
    /// <returns>Test context</returns>
    private static BunitContext CreateContext(IReadOnlyList<ScanHistoryItemData> scans, bool vulnerabilitiesEnabled)
    {
        var testContext = BlazorTestContextFactory.Create();
        var viewService = Substitute.For<IApplicationViewService>();
        var options = new DockerUpdateGuardOptions
                      {
                          Vulnerabilities = new VulnerabilityOptions
                                            {
                                                Enabled = vulnerabilitiesEnabled,
                                                Provider = vulnerabilitiesEnabled ? VulnerabilityProviderKind.Trivy : VulnerabilityProviderKind.None,
                                            },
                      };

        viewService.GetScanHistoryAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
                   .Returns(scans);
        viewService.GetVulnerabilityScheduleAsync(Arg.Any<CancellationToken>())
                   .Returns(new VulnerabilityScheduleViewData
                            {
                                VulnerabilityScanningEnabled = vulnerabilitiesEnabled,
                                NextVulnerabilityRefreshUtc = new DateTimeOffset(2026, 7, 29, 20, 30, 0, TimeSpan.FromHours(2)),
                            });

        testContext.Services.AddSingleton(viewService);
        testContext.Services.AddSingleton(Substitute.For<IVulnerabilityEnrichmentService>());
        testContext.Services.AddSingleton(new DashboardRefreshState());
        testContext.Services.AddSingleton<IOptionsMonitor<DockerUpdateGuardOptions>>(new TestOptionsMonitor<DockerUpdateGuardOptions>(options));

        return testContext;
    }

    #endregion // Helper methods
}