using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Components.Pages;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using MudBlazor;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Render tests for <see cref="ObservedImages"/>
/// </summary>
[TestClass]
public class ObservedImagesRenderTests
{
    #region Constants

    /// <summary>
    /// Class of the page's table
    /// </summary>
    private const string TableClass = "observed-images-table";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Column heads in order
    /// </summary>
    private static readonly string[] _columnHeads = ["Name", "Image", "Status", "Latest scan", "Updates", "Base runtime", "Vulnerabilities"];

    /// <summary>
    /// Expected labels of the registration form in order
    /// </summary>
    private static readonly string[] _formLabels = ["Name", "Image reference", "Description (optional)"];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify the page shows one header without eyebrow, the Register image panel without meta and the Manual images panel with the meta text
    /// </summary>
    /// <param name="imageCount">Number of listed images</param>
    /// <param name="expectedMeta">Expected meta text</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow(1, "1 image")]
    [DataRow(2, "2 images")]
    public async Task ObservedImagesRenderShowsHeaderWithoutEyebrowAndPanelMeta(int imageCount, string expectedMeta)
    {
        var images = Enumerable.Range(0, imageCount).Select(index => CreateImage($"image-{index}")).ToList();
        var testContext = CreateContext(images);

        await using (testContext)
        {
            var page = testContext.Render<ObservedImages>();

            ListPageAssert.AssertHeader(page, "Observed Images", "Manually tracked images. Register a registry reference to scan it right away.");
            ListPageAssert.AssertPanel(page, "Register image", null);
            ListPageAssert.AssertPanel(page, "Manual images", expectedMeta);
            Assert.HasCount(2, page.FindAll("section.dug-panel"), "The page must show the form panel and the list panel");
        }
    }

    /// <summary>
    /// Verify an empty list shows the empty state in the Manual images panel, without table and meta, and keeps the form
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task ObservedImagesRenderEmptyListShowsEmptyStateWithoutTable()
    {
        var testContext = CreateContext([]);

        await using (testContext)
        {
            var page = testContext.Render<ObservedImages>();
            var panel = ListPageAssert.FindPanel(page, "Manual images");

            Assert.AreEqual("No manual observed images are registered yet.", panel.QuerySelector(".dug-panel__body")?.TextContent.Trim(), "The panel body must show the empty text directly");
            Assert.IsEmpty(panel.QuerySelectorAll(".empty-state-panel, .mud-paper"), "The empty text must not stand in a frame of its own inside the panel");
            Assert.IsEmpty(page.FindAll("table"), "The table must not be shown for an empty list");
            Assert.IsEmpty(page.FindAll(".dug-panel__meta"), "The meta text must not be shown for an empty list");
            Assert.IsNotNull(page.Find("form"), "The registration form must stay");
        }
    }

    /// <summary>
    /// Verify a failed first load keeps the alert inside the Manual images panel and the registration form usable
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task ObservedImagesRenderLoadFailureKeepsAlertInsidePanelAndFormUsable()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetManualObservedImagesAsync(Arg.Any<CancellationToken>())
                       .Returns(Task.FromException<IReadOnlyList<ObservedImageListItemData>>(new InvalidOperationException("secret text")));
            RegisterServices(testContext, viewService);

            var page = testContext.Render<ObservedImages>();

            await DetailPageAssert.AssertLoadErrorAsync(page, "Loading the observed images failed: unexpected error", "secret text").ConfigureAwait(false);

            var panel = ListPageAssert.FindPanel(page, "Manual images");

            Assert.HasCount(1, panel.QuerySelectorAll(".mud-alert"), "The alert must stand inside the Manual images panel");
            Assert.IsNull(page.Find("button[type=submit]").GetAttribute("disabled"), "The registration button must stay usable");
        }
    }

    /// <summary>
    /// Verify the table has the seven column heads in order
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task ObservedImagesRenderShowsColumnHeadsInOrder()
    {
        var testContext = CreateContext([CreateImage("web")]);

        await using (testContext)
        {
            var page = testContext.Render<ObservedImages>();

            Assert.AreSequenceEqual(_columnHeads, ListPageAssert.GetHeads(page), "The heads must be the seven columns in order");
        }
    }

    /// <summary>
    /// Verify the updates cell shows the number of active update findings, or a dash for none
    /// </summary>
    /// <param name="count">Active update findings</param>
    /// <param name="expected">Expected cell text</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow(3, "3")]
    [DataRow(1, "1")]
    [DataRow(0, "—")]
    public async Task ObservedImagesRenderUpdatesCellShowsCountOrDash(int count, string expected)
    {
        var image = CreateImage("web");

        image.ActiveUpdateFindingCount = count;

        var testContext = CreateContext([image]);

        await using (testContext)
        {
            var page = testContext.Render<ObservedImages>();
            var cell = ListPageAssert.FindCell(page, 0, "Updates");

            Assert.AreEqual(expected, cell.TextContent.Trim(), "The cell must show the count or a dash");
            Assert.IsEmpty(cell.QuerySelectorAll(".mud-chip, .dug-chip"), "The cell must show no chip");
        }
    }

    /// <summary>
    /// Verify the name cell shows the description in a muted line only when there is one, and the latest scan cell the message likewise
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task ObservedImagesRenderNameAndScanCellsShowMutedLinesOnlyWhenNotEmpty()
    {
        var full = CreateImage("full");
        var empty = CreateImage("empty");

        full.Description = "Backend of the shop";
        full.LatestScanMessage = "Registry answered with 2 tags";
        empty.Description = "  ";
        empty.LatestScanMessage = string.Empty;

        var testContext = CreateContext([full, empty]);

        await using (testContext)
        {
            var page = testContext.Render<ObservedImages>();

            Assert.AreEqual("Backend of the shop", ListPageAssert.FindCell(page, 0, "Name").QuerySelector("span.table-secondary")?.TextContent.Trim(), "The description must stand muted below the link");
            Assert.AreEqual("Registry answered with 2 tags", ListPageAssert.FindCell(page, 0, "Latest scan").QuerySelector("span.table-secondary")?.TextContent.Trim(), "The message must stand muted below the indicator");
            Assert.IsEmpty(ListPageAssert.FindCell(page, 1, "Name").QuerySelectorAll("span.table-secondary"), "A blank description must show no muted line");
            Assert.IsEmpty(ListPageAssert.FindCell(page, 1, "Latest scan").QuerySelectorAll("span.table-secondary"), "An empty message must show no muted line");
        }
    }

    /// <summary>
    /// Verify a pending load shows the table skeleton with the panel title next to the usable form
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task ObservedImagesRenderLoadingShowsSkeletonWithPanelTitle()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var pending = new TaskCompletionSource<IReadOnlyList<ObservedImageListItemData>>();
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetManualObservedImagesAsync(Arg.Any<CancellationToken>())
                       .Returns(pending.Task);
            RegisterServices(testContext, viewService);

            var page = testContext.Render<ObservedImages>();

            Assert.AreEqual("Manual images", page.FindComponent<TableSkeleton>().Instance.Title, "The skeleton must carry the panel title");
            Assert.IsEmpty(page.FindAll("table"), "The table must not be shown while loading");
            Assert.DoesNotContain("No manual observed images are registered yet.", page.Markup, "The empty text must not be shown while loading");
            Assert.IsNotNull(page.Find("form"), "The registration form must stay");

            pending.SetResult([]);
            await page.WaitForAssertionAsync(() => Assert.IsEmpty(page.FindAll(".mud-skeleton"), "The skeleton must disappear after the load"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify the base runtime cell shows the hint summary in muted text, or a dash, and no chip
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task ObservedImagesRenderBaseRuntimeCellShowsHintOrDash()
    {
        var hinted = CreateImage("hinted");
        var plain = CreateImage("plain");

        hinted.BaseRuntimeAlertSummary = "Base image debian:12 runs in 2 containers";

        var testContext = CreateContext([hinted, plain]);

        await using (testContext)
        {
            var page = testContext.Render<ObservedImages>();
            var hintedCell = ListPageAssert.FindCell(page, 0, "Base runtime");
            var plainCell = ListPageAssert.FindCell(page, 1, "Base runtime");

            Assert.AreEqual("Base image debian:12 runs in 2 containers", hintedCell.TextContent.Trim(), "The hint summary must be the only text of the cell");
            Assert.AreEqual(1, hintedCell.QuerySelectorAll("span.table-secondary").Length, "The hint must be muted");
            Assert.AreEqual("—", plainCell.TextContent.Trim(), "Without a hint the cell must show a dash");
            Assert.IsEmpty(page.FindAll("td[data-label='Base runtime'] .mud-chip, td[data-label='Base runtime'] .dug-chip"), "The cell must show no chip");
        }
    }

    /// <summary>
    /// Verify every row renders its vulnerability cell with the shared component and the values of the row
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task ObservedImagesRenderVulnerabilityCellUsesSharedComponent()
    {
        var first = CreateImage("first");
        var second = CreateImage("second");

        first.VulnerabilityStatus = "Failed";
        first.VulnerabilitySeveritySummary = new VulnerabilitySeveritySummaryViewData
                                             {
                                                 CriticalCount = 1
                                             };
        first.ActiveBaseImageVulnerabilityFindingCount = 2;
        first.BaseImageVulnerabilitySummary = "2 active finding(s) across 1 base image";

        var testContext = CreateContext([first, second]);

        await using (testContext)
        {
            var page = testContext.Render<ObservedImages>();
            var cells = page.FindComponents<VulnerabilityListCell>();

            Assert.HasCount(2, cells, "Every row must render the shared vulnerability cell");
            Assert.AreEqual(first.CurrentImageVersionId, cells[0].Instance.ImageVersionId, "The cell must rescan the current image version of its row");
            Assert.AreEqual("Failed", cells[0].Instance.Status, "The cell must receive the status of its row");
            Assert.AreEqual(1, cells[0].Instance.SeveritySummary?.CriticalCount, "The cell must receive the severity summary of its row");
            Assert.AreEqual(2, cells[0].Instance.ActiveBaseImageFindingCount, "The cell must receive the base image finding count of its row");
            Assert.AreEqual(first.BaseImageVulnerabilitySummary, cells[0].Instance.BaseImageSummary, "The cell must receive the base image summary of its row");
            Assert.IsEmpty(page.FindAll("td[data-label='Vulnerabilities'] .mud-chip"), "The old MudBlazor chips must be gone");
        }
    }

    /// <summary>
    /// Verify the registration form shows a label above each of the three fields, tied to its input, and the button in one grid row
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task ObservedImagesRenderRegistrationFormShowsLabelsFieldsAndButton()
    {
        var testContext = CreateContext([]);

        await using (testContext)
        {
            var page = testContext.Render<ObservedImages>();
            var row = page.Find("form .register-image-form");
            var labels = row.QuerySelectorAll("label[for]").ToList();
            var inputs = row.QuerySelectorAll("input").ToList();

            Assert.AreSequenceEqual(_formLabels, labels.Select(label => string.Join(" ", label.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))).ToList(), "The row must show the three labels in order");
            Assert.HasCount(3, inputs, "The row must hold the three fields");

            for (var index = 0; index < labels.Count; index++)
            {
                var target = labels[index].GetAttribute("for");

                Assert.IsFalse(string.IsNullOrEmpty(target), "Every label must name its input");
                Assert.AreEqual(target, inputs[index].Id, $"The label '{_formLabels[index]}' must be tied to the input element of its field");
            }

            Assert.AreEqual("(optional)", labels[2].QuerySelector("span")?.TextContent.Trim(), "The Description label must carry a muted (optional) span");
            Assert.AreEqual("registry/repository:tag", inputs[1].GetAttribute("placeholder"), "The image reference must show its placeholder");
            Assert.IsEmpty(row.QuerySelectorAll("label.mud-input-label"), "The fields must not use MudBlazor's floating label");

            var button = row.QuerySelector("button[type=submit]");

            Assert.IsNotNull(button, "The primary button must end the row");
            Assert.AreEqual("Register and scan", button.TextContent.Trim(), "The button must read Register and scan");
            Assert.IsNotNull(row.QuerySelector(".mud-button-filled-primary"), "The button must be the primary button");

            var hint = page.FindAll("form .table-secondary").FirstOrDefault(element => element.TextContent.Contains("Formats: image:tag", StringComparison.Ordinal));

            Assert.IsNotNull(hint, "The formats hint must stay");
            Assert.IsNull(hint.Closest(".register-image-form"), "The formats hint must stand below the row, not inside it");
        }
    }

    /// <summary>
    /// Verify the table switches to cards below 960 px and labels every cell with its head
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task ObservedImagesRenderTableSwitchesToCardsBelow960Px()
    {
        var testContext = CreateContext([CreateImage("web")]);

        await using (testContext)
        {
            var page = testContext.Render<ObservedImages>();

            ListPageAssert.AssertCardLayout(page, TableClass, _columnHeads, "Name", "Latest scan", "Base runtime", "Vulnerabilities");
        }
    }

    /// <summary>
    /// Verify submitting the empty form shows the required messages, and registers nothing
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task ObservedImagesRegistrationWithEmptyRequiredFieldsShowsMessages()
    {
        var testContext = CreateContext([]);

        await using (testContext)
        {
            var page = testContext.Render<ObservedImages>();

            await page.Find("form").SubmitAsync().ConfigureAwait(false);

            Assert.Contains("The Name field is required.", page.Markup, "The empty name must be reported");
            Assert.Contains("The ImageReference field is required.", page.Markup, "The empty image reference must be reported");
            Assert.IsEmpty(page.FindAll(".mud-alert"), "A validation message is not a failed registration");
            await testContext.Services.GetRequiredService<IImageRegistrationService>().DidNotReceive().RegisterAsync(Arg.Any<ObservedImageRegistrationRequest>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify the button is disabled while a registration runs and usable again after it
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task ObservedImagesRegistrationWhileBusyDisablesButton()
    {
        var testContext = CreateContext([]);

        await using (testContext)
        {
            var pending = new TaskCompletionSource<ObservedImage>();

            testContext.Services.GetRequiredService<IImageRegistrationService>()
                                .RegisterAsync(Arg.Any<ObservedImageRegistrationRequest>(), Arg.Any<CancellationToken>())
                                .Returns(pending.Task);

            var page = testContext.Render<ObservedImages>();
            var inputs = page.FindAll("input");

            await inputs[0].ChangeAsync(new ChangeEventArgs
                                        {
                                            Value = "Company API"
                                        }).ConfigureAwait(false);
            await inputs[1].ChangeAsync(new ChangeEventArgs
                                        {
                                            Value = "docker.io/company/api:1.0.0"
                                        }).ConfigureAwait(false);

            Assert.IsNull(page.Find("button[type=submit]").GetAttribute("disabled"), "The button must be usable before the submit");

            var submit = page.Find("form").SubmitAsync();

            await page.WaitForAssertionAsync(() => Assert.IsNotNull(page.Find("button[type=submit]").GetAttribute("disabled"), "The button must be disabled while the registration runs"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            pending.SetException(new InvalidOperationException("registration failed"));
            await submit.ConfigureAwait(false);
            await page.WaitForAssertionAsync(() => Assert.IsNull(page.Find("button[type=submit]").GetAttribute("disabled"), "The button must be usable again after the registration"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify the name link renders the default color class, so the project class decides its color
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task ObservedImagesNameLinkUsesDefaultLinkColor()
    {
        var testContext = CreateContext([CreateImage("plain")]);

        await using (testContext)
        {
            var page = testContext.Render<ObservedImages>();

            LinkColorAssert.AssertUsesDefaultColor(ListPageAssert.FindCell(page, 0, "Name").QuerySelector("a.table-link"), "name link");
        }
    }

    /// <summary>
    /// Verify the latest scan message and the base runtime alert carry the shared message class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task ObservedImagesRenderMessagesCarryMessageClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var image = CreateImage("web");

            image.LatestScanMessage = "Scan finished with warnings";
            image.BaseRuntimeAlertSummary = "The base runtime is outdated";

            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetManualObservedImagesAsync(Arg.Any<CancellationToken>())
                       .Returns([image]);
            RegisterServices(testContext, viewService);

            var page = testContext.Render<ObservedImages>();
            var messages = page.FindAll("tbody .dug-message-text")
                               .Select(element => element.TextContent.Trim())
                               .ToList();

            Assert.AreSequenceEqual(["Scan finished with warnings", "The base runtime is outdated"], messages, "The scan message and the runtime alert must carry the message class");
        }
    }

    /// <summary>
    /// Verify every row shows its status chip and, below it, the state buttons named after the image
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC12")]
    public async Task ObservedImagesRenderStatusColumnShowsStateAndActions()
    {
        var images = ObservedImageActionAssert.CreateRowsOfEveryListedState(CreateImage);
        var testContext = CreateContext(images);

        await using (testContext)
        {
            var page = testContext.Render<ObservedImages>();

            ObservedImageActionAssert.AssertStatusColumn(page);
        }
    }

    /// <summary>
    /// Verify every state button and the registration button are disabled while an action runs, and usable again after it and its reload
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC14")]
    public async Task ObservedImagesActionDisablesButtonsWhileRunning()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = CreateReloadingViewService();

            RegisterServices(testContext, viewService);

            var managementService = testContext.AddManagementService();
            var pending = new TaskCompletionSource();

            managementService.DisableAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                             .Returns(pending.Task);

            var page = testContext.Render<ObservedImages>();

            await ObservedImageActionAssert.ClickAsync(page, "Disable alpha").ConfigureAwait(false);
            await page.WaitForAssertionAsync(() => Assert.IsTrue(ObservedImageActionAssert.FindStateButtons(page).TrueForAll(button => button.HasAttribute("disabled")), "Every state button must be disabled while an action runs"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            Assert.HasCount(4, ObservedImageActionAssert.FindStateButtons(page), "Both rows must keep their buttons");
            Assert.IsTrue(page.Find("button[type=submit]").HasAttribute("disabled"), "The registration button must be disabled while an action runs");

            pending.SetResult();

            await page.WaitForAssertionAsync(() => Assert.IsFalse(page.Find("button[type=submit]").HasAttribute("disabled"), "The registration button must be usable again"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
            await page.WaitForAssertionAsync(() => Assert.IsFalse(ObservedImageActionAssert.FindStateButtons(page).Exists(button => button.HasAttribute("disabled")), "Every state button must be usable again"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
            await viewService.Received(2).GetManualObservedImagesAsync(Arg.Any<CancellationToken>()).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify a delete confirmed after the list was reloaded by another row still runs
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC14")]
    public async Task ObservedImagesDeleteConfirmedAfterReloadRuns()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = CreateReloadingViewService();

            RegisterServices(testContext, viewService);

            var managementService = testContext.AddManagementService();
            var deletedId = (await viewService.GetManualObservedImagesAsync(CancellationToken.None).ConfigureAwait(false))[0].Id;
            var page = testContext.Render<ObservedImages>();
            var dialogs = testContext.Render<MudDialogProvider>();

            await ObservedImageActionAssert.ClickAsync(page, "Delete alpha").ConfigureAwait(false);
            await ObservedImageActionAssert.WaitForDialogAsync(dialogs).ConfigureAwait(false);

            var otherRow = page.FindComponents<VulnerabilityListCell>()[1];

            await page.InvokeAsync(() => otherRow.Instance.OnRescanned.InvokeAsync()).ConfigureAwait(false);
            await ObservedImageActionAssert.AnswerDialogAsync(dialogs, "Delete").ConfigureAwait(false);
            await page.WaitForAssertionAsync(() => Assert.HasCount(1, managementService.ReceivedCalls(), "The confirmed delete must run"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            await managementService.Received(1).DeleteAsync(deletedId, Arg.Any<CancellationToken>()).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify a failed action shows its message in the page's alert, without the own image link of an earlier rejection, and reloads the list
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC14")]
    public async Task ObservedImagesFailedActionShowsErrorWithoutOwnImageLinkAndReloads()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = CreateReloadingViewService();

            RegisterServices(testContext, viewService);

            var managementService = testContext.AddManagementService();

            managementService.DisableAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                             .Returns(Task.FromException(new InvalidOperationException("secret text")));
            testContext.Services.GetRequiredService<IImageRegistrationService>()
                                .RegisterAsync(Arg.Any<ObservedImageRegistrationRequest>(), Arg.Any<CancellationToken>())
                                .Returns(Task.FromException<ObservedImage>(new OwnImageAlreadyTrackedException("This image is already tracked as own image 'acme/api'.", Guid.NewGuid())));

            var page = testContext.Render<ObservedImages>();
            var inputs = page.FindAll("input");

            await inputs[0].ChangeAsync(new ChangeEventArgs
                                        {
                                            Value = "Company API"
                                        }).ConfigureAwait(false);
            await inputs[1].ChangeAsync(new ChangeEventArgs
                                        {
                                            Value = "docker.io/company/api:1.0.0"
                                        }).ConfigureAwait(false);
            await page.Find("form").SubmitAsync().ConfigureAwait(false);
            await page.WaitForAssertionAsync(() => Assert.Contains("Open own image", page.Markup, "The rejection must offer the own image"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            viewService.ClearReceivedCalls();

            await ObservedImageActionAssert.ClickAsync(page, "Disable alpha").ConfigureAwait(false);
            await page.WaitForAssertionAsync(() => Assert.Contains("Disabling the image failed: unexpected error", page.Markup, "The failure must show in the page's alert"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            Assert.DoesNotContain("Open own image", page.Markup, "The link of the earlier rejection must be gone");
            Assert.DoesNotContain("secret text", page.Markup, "The exception text must not be shown");
            Assert.HasCount(1, page.FindAll(".mud-alert"), "One alert must show");
            await viewService.Received(1).GetManualObservedImagesAsync(Arg.Any<CancellationToken>()).ConfigureAwait(false);
        }
    }

    #endregion // Methods

    #region Helper methods

    /// <summary>
    /// Create a view service that answers every load with new item instances of the same two images
    /// </summary>
    /// <returns>View service</returns>
    private static IApplicationViewService CreateReloadingViewService()
    {
        var viewService = Substitute.For<IApplicationViewService>();
        var first = CreateImage("alpha");
        var second = CreateImage("beta");

        viewService.GetManualObservedImagesAsync(Arg.Any<CancellationToken>())
                   .Returns(_ => [Copy(first), Copy(second)]);

        return viewService;
    }

    /// <summary>
    /// Copy an image row
    /// </summary>
    /// <param name="source">Row</param>
    /// <returns>New instance with the same identity</returns>
    private static ObservedImageListItemData Copy(ObservedImageListItemData source)
    {
        var copy = CreateImage(source.Name);

        copy.Id = source.Id;
        copy.CurrentImageVersionId = source.CurrentImageVersionId;

        return copy;
    }

    /// <summary>
    /// Create a test context with the page's services and a list the view service returns
    /// </summary>
    /// <param name="images">Listed images</param>
    /// <returns>Test context</returns>
    private static BunitContext CreateContext(IReadOnlyList<ObservedImageListItemData> images)
    {
        var testContext = BlazorTestContextFactory.Create();
        var viewService = Substitute.For<IApplicationViewService>();

        viewService.GetManualObservedImagesAsync(Arg.Any<CancellationToken>())
                   .Returns(images);
        RegisterServices(testContext, viewService);

        return testContext;
    }

    /// <summary>
    /// Register the services of the page
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="viewService">View service</param>
    private static void RegisterServices(BunitContext testContext, IApplicationViewService viewService)
    {
        testContext.Services.AddSingleton(viewService);
        testContext.Services.AddSingleton(Substitute.For<IImageRegistrationService>());
        testContext.Services.AddSingleton(Substitute.For<IImageScanOrchestrator>());
        testContext.Services.AddSingleton(Substitute.For<IVulnerabilityEnrichmentService>());
        testContext.Services.AddSingleton(new DashboardRefreshState());
        testContext.Services.AddSingleton<ILogger<ObservedImages>>(new TestLogger<ObservedImages>());
    }

    /// <summary>
    /// Create an image row without findings
    /// </summary>
    /// <param name="name">Image name</param>
    /// <returns>Image row</returns>
    private static ObservedImageListItemData CreateImage(string name)
    {
        return new ObservedImageListItemData
               {
                   Id = Guid.NewGuid(),
                   Name = name,
                   CurrentImageVersionId = Guid.NewGuid(),
                   ImageReference = $"docker.io/acme/{name}:1.0",
                   LatestScanStatus = "Succeeded",
                   VulnerabilityStatus = "No findings",
               };
    }

    #endregion // Helper methods
}