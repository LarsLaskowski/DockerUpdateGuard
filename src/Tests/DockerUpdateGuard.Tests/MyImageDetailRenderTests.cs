using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Components.Pages;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.Extensions.DependencyInjection;

using MudBlazor;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Rendering tests for <see cref="MyImageDetail"/>
/// </summary>
[TestClass]
public class MyImageDetailRenderTests
{
    #region Methods

    /// <summary>
    /// Verify the header shows the breadcrumb, the title, the vulnerability chips and the line with the reference, the scan indicator and the scan start
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task MyImageDetailHeaderShowsBreadcrumbTitleChipsAndScanLine()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateDetail(true);

            detail.VulnerabilityAssessment = ImageDetailPageHelper.CreateAssessment();

            var page = Render(testContext, detail);
            var breadcrumb = page.Find(".dug-page-header__breadcrumb");
            var link = breadcrumb.QuerySelector("a");
            var description = page.Find("p.dug-page-header__description");
            var indicator = description.QuerySelector(".dug-status");

            Assert.AreEqual("Company API", page.Find("h1").TextContent.Trim(), "The title must be the image name");
            Assert.AreEqual("My Images", link?.TextContent.Trim(), "The breadcrumb must start with the list link");
            Assert.AreEqual("/my-images", link?.GetAttribute("href"), "The breadcrumb link must point to the list");
            Assert.AreEqual("My Images / Company API", ImageDetailPageHelper.Normalize(breadcrumb.TextContent), "The breadcrumb must end with the image name");
            Assert.AreEqual("Enabled:success,Critical:critical", ImageDetailPageHelper.DescribeChips(page.Find(".dug-page-header__title-row")), "The title row must show the status chip and the vulnerability chips of the list cell and no source chip");
            Assert.AreEqual("docker.io/company/api:1.0.0 · Succeeded 2026-03-05 12:00 UTC", ImageDetailPageHelper.Normalize(description.TextContent), "The line must show the reference, the scan status and the scan start");
            Assert.IsTrue(indicator?.ClassList.Contains("dug-status--success"), "The scan status must be an indicator of its tone");
        }
    }

    /// <summary>
    /// Verify the header line of a never scanned image shows the indicator without a time
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task MyImageDetailHeaderNeverScannedShowsIndicatorWithoutTime()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateDetail(true);

            detail.LatestScanStatus = "NotScanned";
            detail.LatestScanStartedAtUtc = null;

            var page = Render(testContext, detail);
            var description = page.Find("p.dug-page-header__description");

            Assert.AreEqual("docker.io/company/api:1.0.0 · NotScanned", ImageDetailPageHelper.Normalize(description.TextContent), "The line must show the status without a time");
            Assert.AreEqual("NotScanned", description.QuerySelector(".dug-status__text")?.TextContent, "The status must be an indicator");
            Assert.IsEmpty(ImageDetailPageHelper.GetEntry(page, "Latest scan").QuerySelectorAll(".table-secondary"), "The Latest scan entry must show no time line");
        }
    }

    /// <summary>
    /// Verify the header line of a running scan shows the indicator with the start time
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task MyImageDetailHeaderRunningScanShowsIndicatorWithStartTime()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateDetail(true);

            detail.LatestScanStatus = "Running";

            var page = Render(testContext, detail);

            Assert.AreEqual("docker.io/company/api:1.0.0 · Running 2026-03-05 12:00 UTC", ImageDetailPageHelper.Normalize(page.Find("p.dug-page-header__description").TextContent), "A running scan must show its start time and no completion");
        }
    }

    /// <summary>
    /// Verify the page shows no eyebrow, generic title, section description or summary card of the old structure
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task MyImageDetailShowsNoEyebrowSectionDescriptionOrSummaryCard()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, ImageDetailPageHelper.CreateFullDetail(true));
            var oldSelectors = new[]
                               {
                                   ".page-eyebrow", ".section-eyebrow", ".page-description", ".section-description", ".section-paper", ".section-header", ".page-header",
                                   ".summary-card", ".summary-label", ".summary-value", ".details-grid", ".muted-text", ".dug-panel__lead"
                               };

            Assert.HasCount(1, page.FindAll("h1"), "The page must show one title");
            Assert.AreEqual("Company API", page.Find("h1").TextContent.Trim(), "The title must not be the generic one");
            Assert.DoesNotContain("My Image Details", page.Markup, "The generic title must be gone");

            foreach (var selector in oldSelectors)
            {
                Assert.IsEmpty(page.FindAll(selector), $"The element '{selector}' of the old structure must be gone");
            }
        }
    }

    /// <summary>
    /// Verify the details panel lists its five entries in order with their contents
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task MyImageDetailDetailsPanelListsEntriesInOrder()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateFullDetail(true);

            detail.ImageReference = $"{ImageDetailPageHelper.ImageReference}@sha256:0123456789abcdef";

            var page = Render(testContext, detail);
            var entries = ImageDetailPageHelper.GetEntries(page);

            Assert.AreSequenceEqual(["Image", "Latest scan", "Base runtime", "Vulnerabilities", "Base image vulnerabilities"],
                                    entries.Select(entry => entry.Label).ToList(),
                                    "The details panel must list its entries in order");

            var image = ImageDetailPageHelper.Normalize(entries[0].Value.TextContent);
            var latestScan = entries[1].Value;
            var baseRuntime = ImageDetailPageHelper.Normalize(entries[2].Value.TextContent);
            var vulnerabilities = ImageDetailPageHelper.Normalize(entries[3].Value.TextContent);

            Assert.AreEqual("docker.io/company/api:1.0.0 Public API of the company", image, "The image entry must show the reference without digest and the description below it");
            Assert.AreEqual("Public API of the company", entries[0].Value.QuerySelector(".table-secondary")?.TextContent.Trim(), "The description must be a muted line");
            Assert.AreEqual("Succeeded", latestScan.QuerySelector(".dug-status__text")?.TextContent, "The latest scan entry must show the scan indicator");
            Assert.AreSequenceEqual(["2026-03-05 12:00 UTC", "Scan finished with warnings"],
                                    latestScan.QuerySelectorAll(".table-secondary").Select(line => line.TextContent.Trim()).ToList(),
                                    "The latest scan entry must show the time and the message as muted lines");
            Assert.AreEqual("Runtime warning:warning", ImageDetailPageHelper.DescribeChips(entries[2].Value), "An own image must show the warning chip");
            Assert.Contains("The base runtime is outdated", baseRuntime, "The base runtime entry must show the summary");
            Assert.Contains("Rebuild the image", baseRuntime, "The base runtime entry must show the details");
            Assert.Contains("Findings detected", vulnerabilities, "The vulnerabilities entry must show the assessment status");
            Assert.Contains("Trivy · 6 active", vulnerabilities, "The vulnerabilities entry must show the source and the active count");
            Assert.Contains("Checked 2026-03-14 10:30 UTC", vulnerabilities, "The vulnerabilities entry must show the check time");
            Assert.AreEqual(1, vulnerabilities.Split("Checked ").Length - 1, "The entry must show exactly one check line");
            Assert.AreEqual("Rescan vulnerabilities", ImageDetailPageHelper.FindButton(page, "Rescan").GetAttribute("aria-label"), "The button must be announced as 'Rescan vulnerabilities'");
            Assert.AreEqual("Findings detected:warning", ImageDetailPageHelper.DescribeChips(entries[4].Value), "The base image entry must show the fixed warning chip");
            Assert.Contains("2 base image findings", entries[4].Value.TextContent, "The base image entry must show the summary");
        }
    }

    /// <summary>
    /// Verify the details panel leaves out the conditional entries and the empty lines without values
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task MyImageDetailDetailsPanelWithoutOptionalValuesOmitsEntriesAndLines()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateDetail(true);

            var page = Render(testContext, detail);
            var entries = ImageDetailPageHelper.GetEntries(page);

            Assert.AreSequenceEqual(["Image", "Latest scan", "Vulnerabilities"],
                                    entries.Select(entry => entry.Label).ToList(),
                                    "Without a runtime alert and base image findings only three entries must show");
            Assert.IsEmpty(entries[0].Value.QuerySelectorAll(".table-secondary"), "Without a description the image entry must show no second line");
            Assert.AreSequenceEqual(["2026-03-05 12:00 UTC"],
                                    entries[1].Value.QuerySelectorAll(".table-secondary").Select(line => line.TextContent.Trim()).ToList(),
                                    "Without a message the latest scan entry must show the time only");
            Assert.DoesNotContain("Checked", entries[2].Value.TextContent, "A never checked image must show no check line");
        }
    }

    /// <summary>
    /// Verify a manual image opened on this page shows the runtime hint in the info tone
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task MyImageDetailManualImageShowsRuntimeHint()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateDetail(false);

            detail.BaseRuntimeAlertSummary = "The base runtime is outdated";

            var page = Render(testContext, detail);

            Assert.AreEqual("Runtime hint:info", ImageDetailPageHelper.DescribeChips(ImageDetailPageHelper.GetEntry(page, "Base runtime")), "A manual image must show the hint chip, whichever page shows it");
        }
    }

    /// <summary>
    /// Verify an own image shows the runtime warning in the warning tone
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task MyImageDetailOwnImageShowsRuntimeWarning()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateDetail(true);

            detail.BaseRuntimeAlertSummary = "The base runtime is outdated";

            var page = Render(testContext, detail);

            Assert.AreEqual("Runtime warning:warning", ImageDetailPageHelper.DescribeChips(ImageDetailPageHelper.GetEntry(page, "Base runtime")), "An own image must show the warning chip");
        }
    }

    /// <summary>
    /// Verify the rescan refreshes the image version of the page, is disabled while it runs and reloads the image afterwards
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task MyImageDetailRescanRefreshesImageVersionAndReloads()
    {
        var viewService = Substitute.For<IApplicationViewService>();
        var enrichmentService = Substitute.For<IVulnerabilityEnrichmentService>();
        var gate = new TaskCompletionSource();
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateDetail(true);

            detail.VulnerabilityAssessment = ImageDetailPageHelper.CreateAssessment();

            enrichmentService.RefreshImageVersionAsync(Arg.Any<Guid>(), Arg.Any<ScanTriggerSource>(), Arg.Any<CancellationToken>())
                             .Returns(gate.Task);
            viewService.GetObservedImageDetailAsync(detail.Id, Arg.Any<CancellationToken>())
                       .Returns(detail);
            ImageDetailPageHelper.RegisterServices(testContext, viewService, enrichmentService, null);

            var page = testContext.Render<MyImageDetail>(parameters => parameters.Add(component => component.ObservedImageId, detail.Id));

            await DetailPageAssert.AssertLoadedAsync(page, "Company API", "This image does not exist.").ConfigureAwait(false);

            Assert.Contains("Findings detected", ImageDetailPageHelper.GetEntry(page, "Vulnerabilities").TextContent, "The entry must show the assessment before the rescan");

            var reloaded = ImageDetailPageHelper.CreateDetail(true);

            reloaded.Id = detail.Id;
            reloaded.ImageVersionId = detail.ImageVersionId;

            viewService.GetObservedImageDetailAsync(detail.Id, Arg.Any<CancellationToken>())
                       .Returns(reloaded);

            var click = ImageDetailPageHelper.FindButton(page, "Rescan").ClickAsync();

            await page.WaitForAssertionAsync(() => Assert.IsTrue(ImageDetailPageHelper.FindButton(page, "Rescan").HasAttribute("disabled"), "The button must be disabled while the rescan runs"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            gate.SetResult();

            await click.ConfigureAwait(false);
            await enrichmentService.Received(1).RefreshImageVersionAsync(detail.ImageVersionId, ScanTriggerSource.Manual, Arg.Any<CancellationToken>()).ConfigureAwait(false);
            await page.WaitForAssertionAsync(() => Assert.Contains("No findings", ImageDetailPageHelper.GetEntry(page, "Vulnerabilities").TextContent, "The entry must show the reloaded assessment"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
            await viewService.Received(2).GetObservedImageDetailAsync(detail.Id, Arg.Any<CancellationToken>()).ConfigureAwait(false);
            Assert.IsFalse(ImageDetailPageHelper.FindButton(page, "Rescan").HasAttribute("disabled"), "The button must be enabled again afterwards");
        }
    }

    /// <summary>
    /// Verify a failed rescan shows a fixed reason in the vulnerabilities entry, logs the action and keeps the page usable
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task MyImageDetailRescanFailureShowsMessageAndLogs()
    {
        var viewService = Substitute.For<IApplicationViewService>();
        var enrichmentService = Substitute.For<IVulnerabilityEnrichmentService>();
        var controlLogger = new TestLogger<VulnerabilityRescanControl>();
        var exception = new InvalidOperationException("connection to db.internal.test:5432 refused");
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateFullDetail(true);

            enrichmentService.RefreshImageVersionAsync(Arg.Any<Guid>(), Arg.Any<ScanTriggerSource>(), Arg.Any<CancellationToken>())
                             .Returns(Task.FromException(exception));
            viewService.GetObservedImageDetailAsync(detail.Id, Arg.Any<CancellationToken>())
                       .Returns(detail);
            ImageDetailPageHelper.RegisterServices(testContext, viewService, enrichmentService, controlLogger);

            var page = testContext.Render<MyImageDetail>(parameters => parameters.Add(component => component.ObservedImageId, detail.Id));

            await DetailPageAssert.AssertLoadedAsync(page, "Company API", "This image does not exist.").ConfigureAwait(false);
            await ImageDetailPageHelper.FindButton(page, "Rescan").ClickAsync().ConfigureAwait(false);

            UserActionFailureAssert.AssertShown(page.Markup, "Vulnerability rescan failed: unexpected error", "db.internal.test", "refused");
            UserActionFailureAssert.AssertLogged(controlLogger, "VulnerabilityRescan", exception);
            Assert.Contains("Vulnerability rescan failed: unexpected error", ImageDetailPageHelper.GetEntry(page, "Vulnerabilities").QuerySelector(".vulnerability-rescan-control__details")?.TextContent ?? string.Empty, "The error must show in the vulnerabilities entry");
            Assert.Contains("Company API", page.Markup, "The page must stay usable");
            Assert.IsFalse(ImageDetailPageHelper.FindButton(page, "Rescan").HasAttribute("disabled"), "The rescan must be startable again");
        }
    }

    /// <summary>
    /// Verify the main column shows its five panels in order with their columns, meta texts and chips
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task MyImageDetailMainColumnShowsPanelsInOrder()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, ImageDetailPageHelper.CreateFullDetail(true));

            Assert.AreSequenceEqual(["Running containers", "Update findings", "Vulnerability findings", "Base image chain", "Scan history"],
                                    ImageDetailPageHelper.GetPanelTitles(page, "dug-detail__main"),
                                    "The main column must show its panels in order");

            var containers = ImageDetailPageHelper.FindPanel(page, "Running containers");
            var row = containers.QuerySelector("tbody tr");

            Assert.AreEqual("Container,Instance,Status,Image", HeaderTexts(containers), "The containers table must show its four columns");
            Assert.AreEqual("/runtime-containers/11111111-2222-3333-4444-555555555555/abc123", row?.QuerySelector("td[data-label='Container'] a")?.GetAttribute("href"), "The container must link to its page");
            Assert.AreEqual("api", row?.QuerySelector("td[data-label='Container'] a")?.TextContent.Trim(), "The link must carry the container name");
            Assert.AreEqual("2026-11-23 21:27 UTC", row?.QuerySelector("td[data-label='Container'] .table-secondary")?.TextContent.Trim(), "The observation time must stand below the name");
            Assert.AreEqual("Production", row?.QuerySelector("td[data-label='Instance']")?.TextContent.Trim(), "The instance column must show the instance name");
            Assert.AreEqual("Running:info", ImageDetailPageHelper.DescribeChips(row!.QuerySelector("td[data-label='Status']")!), "The status must be a chip of the shared tone");
            Assert.AreEqual("docker.io/company/api:1.0.0", row.QuerySelector("td[data-label='Image']")?.TextContent.Trim(), "The image column must show the reference without digest");

            var updates = ImageDetailPageHelper.FindPanel(page, "Update findings");

            Assert.AreEqual("Updating may resolve up to 4 of 6 active findings:info", ImageDetailPageHelper.DescribeChips(updates), "The hint must be an info chip above the table");
            Assert.AreEqual("Type,Summary,Recommended,Tag candidates", HeaderTexts(updates), "The update findings table must show its four columns");

            var findings = ImageDetailPageHelper.FindPanel(page, "Vulnerability findings");

            Assert.AreEqual("6 active · checked 2026-03-14 10:30 UTC", findings.QuerySelector(".dug-panel__meta")?.TextContent.Trim(), "The meta must show the active count and the check time");
            Assert.Contains("dug-panel--flush", findings.ClassName ?? string.Empty, "The findings table must be flush in its panel");
            Assert.Contains("CVE-2026-0001", findings.TextContent, "The panel must show the findings table");
            Assert.AreEqual("Depth,Base image,Source,Vulnerabilities", HeaderTexts(ImageDetailPageHelper.FindPanel(page, "Base image chain")), "The chain table must show its four columns");

            var history = ImageDetailPageHelper.FindPanel(page, "Scan history");

            Assert.AreEqual("Status,Trigger,Started,Error", HeaderTexts(history), "The scan history must show its four columns");
            Assert.AreEqual("Failed", history.QuerySelector("td[data-label='Status'] .dug-status--danger .dug-status__text")?.TextContent, "The status must be an indicator");
            Assert.IsEmpty(history.QuerySelectorAll("td[data-label='Status'] .mud-chip, td[data-label='Status'] .dug-chip"), "The scan status must not be a chip");
            Assert.AreEqual("Registry unreachable", history.QuerySelector("td[data-label='Error']")?.TextContent.Trim(), "The error column must show the message");
        }
    }

    /// <summary>
    /// Verify the linked runtime containers table of the image detail switches to cards below 960 px with MudBlazor's small breakpoint, so it never shows header-less cells between 960 and 1280 px
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task MyImageDetailLinkedContainersTableSwitchesToCardsBelow960Px()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateDetail(true);

            detail.LinkedRuntimeContainers = ImageDetailPageHelper.CreateFullDetail(true).LinkedRuntimeContainers;

            var page = Render(testContext, detail);

            DetailPageAssert.AssertSmallCardBreakpoint(page, ".mud-table.section-table");
        }
    }

    /// <summary>
    /// Verify the findings and the history panels are hidden without findings or runs, while the other panels stay
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task MyImageDetailWithoutFindingsOrRunsHidesFindingsAndHistoryPanels()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, ImageDetailPageHelper.CreateDetail(true));

            Assert.AreSequenceEqual(["Running containers", "Update findings", "Base image chain"],
                                    ImageDetailPageHelper.GetPanelTitles(page, "dug-detail__main"),
                                    "Without findings and runs the main column must show three panels");
        }
    }

    /// <summary>
    /// Verify the panels without data show their empty texts and no hint chip
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task MyImageDetailEmptyPanelsShowTheirTexts()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, ImageDetailPageHelper.CreateDetail(true));

            Assert.AreEqual("This image is currently not linked to a running container.", ImageDetailPageHelper.FindPanel(page, "Running containers").QuerySelector(".dug-panel__body")?.TextContent.Trim(), "The containers panel must show its empty text");
            Assert.AreEqual("No update findings are currently stored.", ImageDetailPageHelper.FindPanel(page, "Update findings").QuerySelector(".dug-panel__body")?.TextContent.Trim(), "The update findings panel must show its empty text");
            Assert.AreEqual("No base image chain is currently stored for this image.", ImageDetailPageHelper.FindPanel(page, "Base image chain").QuerySelector(".dug-panel__body")?.TextContent.Trim(), "The chain panel must show its empty text");
            Assert.IsEmpty(page.FindAll(".dug-detail__main table"), "No table must render without data");
        }
    }

    /// <summary>
    /// Verify the details panel precedes the main column in the markup and the header precedes both
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task MyImageDetailDetailsPanelPrecedesMainColumn()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, ImageDetailPageHelper.CreateDetail(true));
            var children = page.Find(".dug-detail").Children.ToList();

            Assert.HasCount(2, children, "The grid must hold the aside and the main column");
            Assert.AreEqual("ASIDE", children[0].TagName, "The details aside must come first");
            Assert.Contains("dug-detail__aside", children[0].ClassName ?? string.Empty, "The first child must be the aside column");
            Assert.Contains("dug-detail__main", children[1].ClassName ?? string.Empty, "The second child must be the main column");
            Assert.AreEqual("Details", children[0].QuerySelector(".dug-panel__title")?.TextContent.Trim(), "The aside must hold the details panel");
            Assert.IsLessThan(page.Markup.IndexOf("dug-detail__aside", StringComparison.Ordinal), page.Markup.IndexOf("dug-page-header", StringComparison.Ordinal), "The header must precede the details panel");
        }
    }

    /// <summary>
    /// Verify the message of the latest scan carries the shared message class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task MyImageDetailLatestScanMessageCarriesMessageClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, ImageDetailPageHelper.CreateFullDetail(true));
            var messages = ImageDetailPageHelper.GetEntry(page, "Latest scan")
                                                .QuerySelectorAll(".dug-message-text")
                                                .Select(element => element.TextContent.Trim())
                                                .ToList();

            Assert.AreSequenceEqual(["Scan finished with warnings"], messages, "Only the latest scan message must carry the message class, so a long one wraps");
        }
    }

    /// <summary>
    /// Verify the base runtime and base image vulnerability texts carry the shared message class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task MyImageDetailAssessmentTextsCarryMessageClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, ImageDetailPageHelper.CreateFullDetail(true));
            var runtime = ImageDetailPageHelper.GetEntry(page, "Base runtime")
                                               .QuerySelectorAll(".dug-message-text")
                                               .Select(element => element.TextContent.Trim())
                                               .ToList();
            var baseImages = ImageDetailPageHelper.GetEntry(page, "Base image vulnerabilities")
                                                  .QuerySelectorAll(".dug-message-text")
                                                  .Select(element => element.TextContent.Trim())
                                                  .ToList();

            Assert.AreSequenceEqual(["The base runtime is outdated", "Rebuild the image"], runtime, "The base runtime summary and details must carry the message class");
            Assert.AreSequenceEqual(["2 base image findings"], baseImages, "The base image vulnerability summary must carry the message class");
        }
    }

    /// <summary>
    /// Verify the My Image detail shows the guidance of a timed out image configuration lookup once, directly below the scan message
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task MyImageDetailRegistryTimeoutShowsGuidance()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, ImageDetailPageHelper.CreateRegistryTimeoutDetail(true));

            ImageDetailPageHelper.AssertRegistryTimeoutGuidance(page);
        }
    }

    /// <summary>
    /// Verify only the container and image cells of the running containers may break inside a word
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task MyImageDetailContainersTableOnlyContainerAndImageCarryReferenceClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, ImageDetailPageHelper.CreateFullDetail(true));
            var panel = ImageDetailPageHelper.FindPanel(page, "Running containers");

            DetailPageAssert.AssertCellsCarryingClass(panel, "dug-reference-text", "Container", "Image");
        }
    }

    /// <summary>
    /// Verify the container cell, which shows the recording date, carries the date column class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task MyImageDetailContainerCellCarriesDateColumnClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, ImageDetailPageHelper.CreateFullDetail(true));
            var panel = ImageDetailPageHelper.FindPanel(page, "Running containers");

            DetailPageAssert.AssertCellsCarryingClass(panel, "dug-date-column", "Container");
        }
    }

    /// <summary>
    /// Verify the title row shows the status chip before the vulnerability chips, and the header's actions the buttons of the state
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC13")]
    public async Task MyImageDetailHeaderShowsStateAndActions()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateDetail(true);

            detail.StateReason = ObservedImageStateReason.DisabledByUser;
            detail.VulnerabilityAssessment = ImageDetailPageHelper.CreateAssessment();

            var page = Render(testContext, detail);
            var actions = page.Find(".dug-page-header__actions");

            Assert.AreEqual("Disabled:neutral,Critical:critical", ImageDetailPageHelper.DescribeChips(page.Find(".dug-page-header__title-row")), "The status chip must stand before the vulnerability chips");
            Assert.AreEqual("Enable,Delete", string.Join(",", actions.QuerySelectorAll("button").Select(button => button.TextContent.Trim())), "The actions must offer the buttons of the state");
        }
    }

    /// <summary>
    /// Verify a confirmed delete moves to the My Images list
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC13")]
    public async Task MyImageDetailDeleteNavigatesToList()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            testContext.AddManagementService();
            testContext.Services.AddSingleton(new DashboardRefreshState());

            var detail = ImageDetailPageHelper.CreateDetail(true);
            var page = Render(testContext, detail);
            var dialogs = testContext.Render<MudDialogProvider>();

            await ObservedImageActionAssert.ClickAsync(page, $"Delete {detail.Name}").ConfigureAwait(false);
            await ObservedImageActionAssert.AnswerDialogAsync(dialogs, "Delete").ConfigureAwait(false);

            await ObservedImageActionAssert.AssertNavigatesAsync(page, testContext, "my-images").ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Read the header texts of the table of a panel
    /// </summary>
    /// <param name="panel">Panel element</param>
    /// <returns>Header texts, comma separated</returns>
    private static string HeaderTexts(AngleSharp.Dom.IElement panel)
    {
        return string.Join(",", panel.QuerySelectorAll("thead th").Select(header => header.TextContent.Trim()));
    }

    /// <summary>
    /// Render the page for a detail
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="detail">Detail the view service answers</param>
    /// <returns>Rendered page</returns>
    private static IRenderedComponent<MyImageDetail> Render(BunitContext testContext, ObservedImageDetailViewData detail)
    {
        var viewService = Substitute.For<IApplicationViewService>();

        viewService.GetObservedImageDetailAsync(detail.Id, Arg.Any<CancellationToken>())
                   .Returns(detail);
        ImageDetailPageHelper.RegisterServices(testContext, viewService, null, null);

        return testContext.Render<MyImageDetail>(parameters => parameters.Add(page => page.ObservedImageId, detail.Id));
    }

    #endregion // Methods
}