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
/// Rendering tests for <see cref="ObservedImageDetail"/>
/// </summary>
[TestClass]
public class ObservedImageDetailRenderTests
{
    #region Methods

    /// <summary>
    /// Verify the header shows the breadcrumb, the title, the neutral source chip before the vulnerability chips and the scan line
    /// </summary>
    /// <param name="isOwnImage">Whether the image is an own image</param>
    /// <param name="sourceText">Expected source chip text</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow(true, "Own image from Docker account")]
    [DataRow(false, "Manual image")]
    public async Task ObservedImageDetailHeaderShowsSourceChipBeforeVulnerabilityChips(bool isOwnImage, string sourceText)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateDetail(isOwnImage);

            detail.VulnerabilityAssessment = ImageDetailPageHelper.CreateAssessment();

            var page = Render(testContext, detail);
            var breadcrumb = page.Find(".dug-page-header__breadcrumb");
            var link = breadcrumb.QuerySelector("a");

            Assert.AreEqual("Company API", page.Find("h1").TextContent.Trim(), "The title must be the image name");
            Assert.AreEqual("Observed Images", link?.TextContent.Trim(), "The breadcrumb must start with the list link");
            Assert.AreEqual("/observed-images", link?.GetAttribute("href"), "The breadcrumb link must point to the list");
            Assert.AreEqual("Observed Images / Company API", ImageDetailPageHelper.Normalize(breadcrumb.TextContent), "The breadcrumb must end with the image name");
            Assert.AreEqual($"{sourceText}:neutral,Enabled:success,Critical:critical", ImageDetailPageHelper.DescribeChips(page.Find(".dug-page-header__title-row")), "The neutral source chip must precede the vulnerability chips");
            Assert.AreEqual("docker.io/company/api:1.0.0 · Succeeded 2026-03-05 12:00 UTC", ImageDetailPageHelper.Normalize(page.Find("p.dug-page-header__description").TextContent), "The line must show the reference, the scan status and the scan start");
            Assert.IsEmpty(page.FindAll(".mud-chip"), "The source must not be a MudBlazor chip");
        }
    }

    /// <summary>
    /// Verify a stored hostile reference URL renders the advisory id as plain text, never as an anchor, in the findings table
    /// </summary>
    /// <param name="referenceUrl">Reference URL stored on the finding</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("javascript:alert(1)")]
    [DataRow("JavaScript:alert(1)")]
    [DataRow(" javascript:alert(1)")]
    [DataRow("java\tscript:alert(1)")]
    [DataRow("data:text/html,<script>alert(1)</script>")]
    [DataRow("vbscript:msgbox(1)")]
    [DataRow("//evil.example/x")]
    [DataRow("/relative/path")]
    [DataRow("file:///etc/passwd")]
    public async Task ObservedImageDetailRenderUnsafeReferenceUrlShowsPlainIdentifier(string referenceUrl)
    {
        AdvisoryReferenceTestData.AssertTabFormIntact(referenceUrl);

        var dbContext = AdvisoryReferenceTestData.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var observedImageId = await AdvisoryReferenceTestData.SeedAsync(dbContext, referenceUrl).ConfigureAwait(false);

            var testContext = BlazorTestContextFactory.Create();

            await using (testContext)
            {
                testContext.Services.AddSingleton<IApplicationViewService>(AdvisoryReferenceTestData.CreateService(dbContext));

                var page = testContext.Render<ObservedImageDetail>(parameters => parameters.Add(detail => detail.ObservedImageId, observedImageId));

                await page.WaitForAssertionAsync(() => Assert.HasCount(1, page.FindAll("td[data-label='Advisory']"), "The stored advisory must be listed"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

                var cell = page.Find("td[data-label='Advisory']");

                Assert.IsEmpty(cell.QuerySelectorAll("a"), $"The reference URL '{referenceUrl}' must not render an anchor");
                Assert.Contains(AdvisoryReferenceTestData.AdvisoryId, cell.TextContent, "The advisory id must stay visible as plain text");
            }
        }
    }

    /// <summary>
    /// Verify a stored https reference URL renders the advisory id as a link to it
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task ObservedImageDetailRenderHttpsReferenceUrlShowsLink()
    {
        var dbContext = AdvisoryReferenceTestData.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var observedImageId = await AdvisoryReferenceTestData.SeedAsync(dbContext, AdvisoryReferenceTestData.SafeReferenceUrl).ConfigureAwait(false);

            var testContext = BlazorTestContextFactory.Create();

            await using (testContext)
            {
                testContext.Services.AddSingleton<IApplicationViewService>(AdvisoryReferenceTestData.CreateService(dbContext));

                var page = testContext.Render<ObservedImageDetail>(parameters => parameters.Add(detail => detail.ObservedImageId, observedImageId));

                await page.WaitForAssertionAsync(() => Assert.HasCount(1, page.FindAll("td[data-label='Advisory'] a"), "The advisory id must render as a link"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

                var link = page.Find("td[data-label='Advisory'] a");

                Assert.AreEqual(AdvisoryReferenceTestData.SafeReferenceUrl, link.GetAttribute("href"), "The link must point to the stored https URL");
                Assert.AreEqual(AdvisoryReferenceTestData.AdvisoryId, link.TextContent.Trim(), "The link text must be the advisory id");
            }
        }
    }

    /// <summary>
    /// Verify the base runtime chip follows the source of the image
    /// </summary>
    /// <param name="isOwnImage">Whether the image is an own image</param>
    /// <param name="expectedChip">Expected chip text and tone</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow(true, "Runtime warning:warning")]
    [DataRow(false, "Runtime hint:info")]
    public async Task ObservedImageDetailBaseRuntimeChipFollowsSource(bool isOwnImage, string expectedChip)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateDetail(isOwnImage);

            detail.BaseRuntimeAlertSummary = "The base runtime is outdated";

            var page = Render(testContext, detail);
            var entry = ImageDetailPageHelper.GetEntry(page, "Base runtime");

            Assert.AreEqual(expectedChip, ImageDetailPageHelper.DescribeChips(entry), "The chip must follow the source of the image");
            Assert.Contains("The base runtime is outdated", entry.TextContent, "The entry must show the summary");
        }
    }

    /// <summary>
    /// Verify the details panel lists its entries in order and leaves out the conditional ones without values
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task ObservedImageDetailDetailsPanelListsEntriesInOrder()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var fullPage = Render(testContext, ImageDetailPageHelper.CreateFullDetail(false));

            Assert.AreSequenceEqual(["Image", "Latest scan", "Base runtime", "Vulnerabilities", "Base image vulnerabilities"],
                                    ImageDetailPageHelper.GetEntries(fullPage).Select(entry => entry.Label).ToList(),
                                    "The details panel must list its entries in order");
        }

        var plainContext = BlazorTestContextFactory.Create();

        await using (plainContext)
        {
            var plainPage = Render(plainContext, ImageDetailPageHelper.CreateDetail(false));

            Assert.AreSequenceEqual(["Image", "Latest scan", "Vulnerabilities"],
                                    ImageDetailPageHelper.GetEntries(plainPage).Select(entry => entry.Label).ToList(),
                                    "Without a runtime alert and base image findings only three entries must show");
        }
    }

    /// <summary>
    /// Verify the outcome of a failed rescan of an earlier route is not shown after the route changed
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task ObservedImageDetailRescanOutcomeOfPreviousRouteIsNotShown()
    {
        var viewService = Substitute.For<IApplicationViewService>();
        var enrichmentService = Substitute.For<IVulnerabilityEnrichmentService>();
        var controlLogger = new TestLogger<VulnerabilityRescanControl>();
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var first = ImageDetailPageHelper.CreateDetail(true);
            var second = ImageDetailPageHelper.CreateDetail(true);

            second.Name = "Company Web";

            enrichmentService.RefreshImageVersionAsync(Arg.Any<Guid>(), Arg.Any<ScanTriggerSource>(), Arg.Any<CancellationToken>())
                             .Returns(Task.FromException(new InvalidOperationException("secret text")));
            viewService.GetObservedImageDetailAsync(first.Id, Arg.Any<CancellationToken>())
                       .Returns(first);
            viewService.GetObservedImageDetailAsync(second.Id, Arg.Any<CancellationToken>())
                       .Returns(second);
            ImageDetailPageHelper.RegisterServices(testContext, viewService, enrichmentService, controlLogger);

            var page = testContext.Render<ObservedImageDetail>(parameters => parameters.Add(component => component.ObservedImageId, first.Id));

            await DetailPageAssert.AssertLoadedAsync(page, "Company API", "This observed image does not exist.").ConfigureAwait(false);
            await ImageDetailPageHelper.FindButton(page, "Rescan").ClickAsync().ConfigureAwait(false);

            Assert.Contains("Vulnerability rescan failed: unexpected error", page.Markup, "The error must show on its own route");

            page.Render(parameters => parameters.Add(component => component.ObservedImageId, second.Id));

            await DetailPageAssert.AssertLoadedAsync(page, "Company Web", "This observed image does not exist.").ConfigureAwait(false);

            Assert.DoesNotContain("Vulnerability rescan failed", page.Markup, "The error of the earlier route must not show on the new one");
            Assert.AreEqual("Rescan vulnerabilities", ImageDetailPageHelper.FindButton(page, "Rescan").GetAttribute("aria-label"), "The new route must offer its own rescan");
        }
    }

    /// <summary>
    /// Verify a successful rescan reloads the detail of the page
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task ObservedImageDetailSuccessfulRescanReloadsDetail()
    {
        var viewService = Substitute.For<IApplicationViewService>();
        var enrichmentService = Substitute.For<IVulnerabilityEnrichmentService>();
        var controlLogger = new TestLogger<VulnerabilityRescanControl>();
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var before = ImageDetailPageHelper.CreateDetail(true);
            var after = ImageDetailPageHelper.CreateDetail(true);

            after.Id = before.Id;
            after.Name = "Company API reloaded";

            enrichmentService.RefreshImageVersionAsync(Arg.Any<Guid>(), Arg.Any<ScanTriggerSource>(), Arg.Any<CancellationToken>())
                             .Returns(Task.CompletedTask);
            viewService.GetObservedImageDetailAsync(before.Id, Arg.Any<CancellationToken>())
                       .Returns(before, after);
            ImageDetailPageHelper.RegisterServices(testContext, viewService, enrichmentService, controlLogger);

            var page = testContext.Render<ObservedImageDetail>(parameters => parameters.Add(component => component.ObservedImageId, before.Id));

            await DetailPageAssert.AssertLoadedAsync(page, "Company API", "This observed image does not exist.").ConfigureAwait(false);
            await ImageDetailPageHelper.FindButton(page, "Rescan").ClickAsync().ConfigureAwait(false);
            await DetailPageAssert.AssertLoadedAsync(page, "Company API reloaded", "This observed image does not exist.").ConfigureAwait(false);

            Assert.AreEqual("Company API reloaded", page.Find("h1").TextContent.Trim(), "The page must show the reloaded detail after the rescan");
        }
    }

    /// <summary>
    /// Verify the fix hint chip stays hidden when fixable findings exist but no update finding is active
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task ObservedImageDetailFixHintHiddenWithoutActiveUpdateFinding()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateFullDetail(true);

            detail.UpdateFindings[0].IsActive = false;

            var page = Render(testContext, detail);

            Assert.DoesNotContain("Updating may resolve", page.Markup, "The hint must be hidden when no update finding is active");
        }
    }

    /// <summary>
    /// Verify the main column of an own image shows its four panels in order, the findings panel even without findings, and no scan history
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task ObservedImageDetailMainColumnShowsPanelsInOrder()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, ImageDetailPageHelper.CreateFullDetail(true));

            Assert.AreSequenceEqual(["Running containers", "Update findings", "Vulnerability findings", "Base image chain"],
                                    ImageDetailPageHelper.GetPanelTitles(page, "dug-detail__main"),
                                    "The main column must show its panels in order and no scan history, although runs exist");
            Assert.AreEqual("6 active · checked 2026-03-14 10:30 UTC", ImageDetailPageHelper.FindPanel(page, "Vulnerability findings").QuerySelector(".dug-panel__meta")?.TextContent.Trim(), "The meta must show the active count and the check time");
            Assert.AreEqual("Container,Instance,Status,Image", string.Join(",", ImageDetailPageHelper.FindPanel(page, "Running containers").QuerySelectorAll("thead th").Select(header => header.TextContent.Trim())), "The containers table must show its four columns");
            Assert.AreEqual("Running:info", ImageDetailPageHelper.DescribeChips(ImageDetailPageHelper.FindPanel(page, "Running containers").QuerySelector("td[data-label='Status']")!), "The status must be a chip of the shared tone");
        }

        var noFindingsContext = BlazorTestContextFactory.Create();

        await using (noFindingsContext)
        {
            var detail = ImageDetailPageHelper.CreateDetail(true);

            var noFindingsPage = Render(noFindingsContext, detail);

            Assert.Contains("Vulnerability findings", ImageDetailPageHelper.GetPanelTitles(noFindingsPage, "dug-detail__main"), "The findings panel must show without findings");
        }
    }

    /// <summary>
    /// Verify a manual image shows no running containers panel
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task ObservedImageDetailManualImageHidesRunningContainers()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, ImageDetailPageHelper.CreateFullDetail(false));

            Assert.AreSequenceEqual(["Update findings", "Vulnerability findings", "Base image chain"],
                                    ImageDetailPageHelper.GetPanelTitles(page, "dug-detail__main"),
                                    "A manual image must show no running containers panel");
        }
    }

    /// <summary>
    /// Verify the panels without data show the texts of the observed image
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task ObservedImageDetailEmptyPanelsShowTheirTexts()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, ImageDetailPageHelper.CreateDetail(true));

            Assert.AreEqual("This own image is currently not linked to a running container.", ImageDetailPageHelper.FindPanel(page, "Running containers").QuerySelector(".dug-panel__body")?.TextContent.Trim(), "The containers panel must show its empty text");
            Assert.AreEqual("No update findings are currently stored.", ImageDetailPageHelper.FindPanel(page, "Update findings").QuerySelector(".dug-panel__body")?.TextContent.Trim(), "The update findings panel must show its empty text");
            Assert.AreEqual("No base image chain is currently stored for this observed image.", ImageDetailPageHelper.FindPanel(page, "Base image chain").QuerySelector(".dug-panel__body")?.TextContent.Trim(), "The chain panel must show its empty text");
            Assert.Contains("No vulnerability findings are currently stored", ImageDetailPageHelper.FindPanel(page, "Vulnerability findings").TextContent, "The findings panel must show the empty text of the findings table");
        }
    }

    /// <summary>
    /// Verify the details panel precedes the main column in the markup and the header precedes both
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task ObservedImageDetailDetailsPanelPrecedesMainColumn()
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
    public async Task ObservedImageDetailLatestScanMessageCarriesMessageClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, ImageDetailPageHelper.CreateFullDetail(false));
            var messages = ImageDetailPageHelper.GetEntry(page, "Latest scan")
                                                .QuerySelectorAll(".dug-message-text")
                                                .Select(element => element.TextContent.Trim())
                                                .ToList();

            Assert.AreSequenceEqual(["Scan finished with warnings"], messages, "Only the latest scan message must carry the message class, so a long one wraps");
        }
    }

    /// <summary>
    /// Verify the Observed Image detail shows the guidance of a timed out image configuration lookup once, directly below the scan message
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task ObservedImageDetailRegistryTimeoutShowsGuidance()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, ImageDetailPageHelper.CreateRegistryTimeoutDetail(false));

            ImageDetailPageHelper.AssertRegistryTimeoutGuidance(page);
        }
    }

    /// <summary>
    /// Verify a scan message of another kind shows no guidance
    /// </summary>
    /// <param name="message">Scan message</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow("Trivy scan timed out after 300 seconds")]
    [DataRow("Registry image configuration lookup failed for 'docker.io/library/app:latest@sha256:abc': timed out after 30 seconds")]
    [DataRow("")]
    public async Task ObservedImageDetailOtherScanMessageShowsNoGuidance(string message)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateDetail(false);

            detail.LatestScanMessage = message;

            var page = Render(testContext, detail);
            var texts = ImageDetailPageHelper.GetLatestScanTexts(page);
            string[] expected = message.Length == 0 ? [] : [message];

            Assert.AreSequenceEqual(expected, texts, "Only the scan message must show, without guidance");
        }
    }

    /// <summary>
    /// Verify the title row shows the status chip between the source chip and the vulnerability chips, and the header's actions the buttons of the state
    /// </summary>
    /// <param name="stateReason">State of the image</param>
    /// <param name="chip">Expected status chip text and tone</param>
    /// <param name="buttonTexts">Expected buttons, comma separated</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC13")]
    [DataRow(ObservedImageStateReason.None, "Enabled:success", "Disable,Delete")]
    [DataRow(ObservedImageStateReason.DisabledByUser, "Disabled:neutral", "Enable,Delete")]
    [DataRow(ObservedImageStateReason.MissingFromAccount, "Missing from account:warning", "Enable,Delete")]
    public async Task ObservedImageDetailHeaderShowsStateAndActions(ObservedImageStateReason stateReason, string chip, string buttonTexts)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateDetail(false);

            detail.StateReason = stateReason;
            detail.VulnerabilityAssessment = ImageDetailPageHelper.CreateAssessment();

            var page = Render(testContext, detail);
            var actions = page.Find(".dug-page-header__actions");

            Assert.AreEqual($"Manual image:neutral,{chip},Critical:critical", ImageDetailPageHelper.DescribeChips(page.Find(".dug-page-header__title-row")), "The status chip must stand after the source chip");
            Assert.AreEqual(buttonTexts, string.Join(",", actions.QuerySelectorAll("button").Select(button => button.TextContent.Trim())), "The actions must offer the buttons of the state");
        }
    }

    /// <summary>
    /// Verify a confirmed delete moves to the list of the image's source, whichever page it was opened under
    /// </summary>
    /// <param name="isOwnImage">Whether the image is an own image</param>
    /// <param name="expectedPath">Expected path of the list</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC13")]
    [DataRow(false, "observed-images")]
    [DataRow(true, "my-images")]
    public async Task ObservedImageDetailDeleteNavigatesToList(bool isOwnImage, string expectedPath)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            testContext.AddManagementService();
            testContext.Services.AddSingleton(new DashboardRefreshState());

            var detail = ImageDetailPageHelper.CreateDetail(isOwnImage);
            var page = Render(testContext, detail);
            var dialogs = testContext.Render<MudDialogProvider>();

            await ObservedImageActionAssert.ClickAsync(page, $"Delete {detail.Name}").ConfigureAwait(false);
            await ObservedImageActionAssert.AnswerDialogAsync(dialogs, "Delete").ConfigureAwait(false);

            await ObservedImageActionAssert.AssertNavigatesAsync(page, testContext, expectedPath).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify a failed action keeps its message when the reload fails too
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC14")]
    public async Task ObservedImageDetailFailedActionAndReloadKeepsActionMessage()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateDetail(false);
            var managementService = testContext.AddManagementService();

            managementService.DisableAsync(detail.Id, Arg.Any<CancellationToken>())
                             .Returns(Task.FromException(new InvalidOperationException("secret text")));

            var page = RenderWithFailingReload(testContext, detail);

            await ObservedImageActionAssert.ClickAsync(page, $"Disable {detail.Name}").ConfigureAwait(false);
            await ObservedImageActionAssert.AssertAlertAsync(page, "Disabling the image failed: unexpected error").ConfigureAwait(false);

            Assert.DoesNotContain("Loading the image failed", page.Markup, "The action's message must stay");
            Assert.DoesNotContain("secret", page.Markup, "No exception text may show");
        }
    }

    /// <summary>
    /// Verify a failed reload after a successful action shows the page's load message
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC14")]
    public async Task ObservedImageDetailFailedReloadAfterActionShowsLoadMessage()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = ImageDetailPageHelper.CreateDetail(false);

            testContext.AddManagementService();

            var page = RenderWithFailingReload(testContext, detail);

            await ObservedImageActionAssert.ClickAsync(page, $"Disable {detail.Name}").ConfigureAwait(false);
            await ObservedImageActionAssert.AssertAlertAsync(page, "Loading the image failed: unexpected error").ConfigureAwait(false);

            Assert.DoesNotContain("secret", page.Markup, "No exception text may show");
        }
    }

    /// <summary>
    /// Render the page for a detail whose second load fails
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="detail">Detail of the first load</param>
    /// <returns>Rendered page</returns>
    private static IRenderedComponent<ObservedImageDetail> RenderWithFailingReload(BunitContext testContext, ObservedImageDetailViewData detail)
    {
        var viewService = Substitute.For<IApplicationViewService>();

        viewService.GetObservedImageDetailAsync(detail.Id, Arg.Any<CancellationToken>())
                   .Returns(_ => Task.FromResult<ObservedImageDetailViewData?>(detail),
                            _ => Task.FromException<ObservedImageDetailViewData?>(new InvalidOperationException("secret reload")));
        ImageDetailPageHelper.RegisterServices(testContext, viewService, null, null);
        testContext.Services.AddSingleton(new DashboardRefreshState());

        return testContext.Render<ObservedImageDetail>(parameters => parameters.Add(page => page.ObservedImageId, detail.Id));
    }

    /// <summary>
    /// Render the page for a detail
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="detail">Detail the view service answers</param>
    /// <returns>Rendered page</returns>
    private static IRenderedComponent<ObservedImageDetail> Render(BunitContext testContext, ObservedImageDetailViewData detail)
    {
        var viewService = Substitute.For<IApplicationViewService>();

        viewService.GetObservedImageDetailAsync(detail.Id, Arg.Any<CancellationToken>())
                   .Returns(detail);
        ImageDetailPageHelper.RegisterServices(testContext, viewService, null, null);

        return testContext.Render<ObservedImageDetail>(parameters => parameters.Add(page => page.ObservedImageId, detail.Id));
    }

    #endregion // Methods
}