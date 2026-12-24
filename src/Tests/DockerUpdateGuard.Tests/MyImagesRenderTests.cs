using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Components.Pages;
using DockerUpdateGuard.Configuration;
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
/// Render tests for the list of <see cref="MyImages"/>
/// </summary>
[TestClass]
public class MyImagesRenderTests
{
    #region Constants

    /// <summary>
    /// Class of the page's table
    /// </summary>
    private const string TableClass = "my-images-table";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Column heads in order
    /// </summary>
    private static readonly string[] _columnHeads = ["Name", "Image", "Status", "Latest scan", "Running", "Base runtime", "Vulnerabilities"];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify the page shows one header without eyebrow and one panel with the user name as title and the meta text
    /// </summary>
    /// <param name="imageCount">Number of listed images, of which the first one is running</param>
    /// <param name="expectedMeta">Expected meta text</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow(1, "1 image · 1 running")]
    [DataRow(3, "3 images · 1 running")]
    public async Task MyImagesRenderShowsHeaderWithoutEyebrowAndPanelMeta(int imageCount, string expectedMeta)
    {
        var images = Enumerable.Range(0, imageCount).Select(index => CreateImage($"image-{index}", index == 0 ? 2 : 0)).ToList();
        var testContext = CreateContext(images, "acme");

        await using (testContext)
        {
            var page = testContext.Render<MyImages>();

            ListPageAssert.AssertHeader(page, "My Images", "Own images discovered from the configured Docker Hub account; running ones come first.");
            ListPageAssert.AssertPanel(page, "acme", expectedMeta);
            Assert.HasCount(1, page.FindAll("section.dug-panel"), "The page must show exactly one panel");
        }
    }

    /// <summary>
    /// Verify the panel title is the trimmed Docker Hub user name, or the fallback without one
    /// </summary>
    /// <param name="userName">Configured user name</param>
    /// <param name="expectedTitle">Expected panel title</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("acme", "acme")]
    [DataRow("  acme  ", "acme")]
    [DataRow(null, "Images from Docker account")]
    [DataRow("", "Images from Docker account")]
    [DataRow("   ", "Images from Docker account")]
    public async Task MyImagesRenderPanelTitleIsUserNameOrFallback(string? userName, string expectedTitle)
    {
        var testContext = CreateContext([CreateImage("web", 0)], userName);

        await using (testContext)
        {
            var page = testContext.Render<MyImages>();

            Assert.AreEqual(expectedTitle, page.Find("h2.dug-panel__title").TextContent.Trim(), "The panel title must be the user name or the fallback");
        }
    }

    /// <summary>
    /// Verify a pending load shows the table skeleton with the panel title, and neither table nor empty state
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task MyImagesRenderLoadingShowsSkeletonWithPanelTitle()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var pending = new TaskCompletionSource<IReadOnlyList<ObservedImageListItemData>>();
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetDiscoveryObservedImagesAsync(Arg.Any<CancellationToken>())
                       .Returns(pending.Task);
            RegisterServices(testContext, viewService, "acme");

            var page = testContext.Render<MyImages>();

            Assert.AreEqual("acme", page.FindComponent<TableSkeleton>().Instance.Title, "The skeleton must carry the same title as the loaded panel");
            Assert.IsNotEmpty(page.FindAll(".dug-panel__header .mud-skeleton"), "The skeleton must show a title placeholder");
            Assert.IsNotEmpty(page.FindAll(".dug-panel__body .mud-skeleton"), "The skeleton must show row placeholders");
            Assert.IsEmpty(page.FindAll("table"), "The table must not be shown while loading");
            Assert.IsEmpty(page.FindAll(".empty-state-panel"), "The empty state must not be shown while loading");

            pending.SetResult([]);
            await page.WaitForAssertionAsync(() => Assert.IsEmpty(page.FindAll(".mud-skeleton"), "The skeleton must disappear after the load"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify the table has the seven column heads in order
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task MyImagesRenderShowsColumnHeadsInOrder()
    {
        var testContext = CreateContext([CreateImage("web", 0)], "acme");

        await using (testContext)
        {
            var page = testContext.Render<MyImages>();

            Assert.AreSequenceEqual(_columnHeads, ListPageAssert.GetHeads(page), "The heads must be the seven columns in order");
        }
    }

    /// <summary>
    /// Verify the running cell shows the count wording as plain text or Not running in muted text, and no chip
    /// </summary>
    /// <param name="runningCount">Linked running containers</param>
    /// <param name="expectedText">Expected cell text</param>
    /// <param name="expectedMuted">Whether the text is muted</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow(0, "Not running", true)]
    [DataRow(1, "1 container", false)]
    [DataRow(2, "2 containers", false)]
    public async Task MyImagesRenderRunningCellShowsWordingWithoutChip(int runningCount, string expectedText, bool expectedMuted)
    {
        var testContext = CreateContext([CreateImage("web", runningCount)], "acme");

        await using (testContext)
        {
            var page = testContext.Render<MyImages>();
            var cell = ListPageAssert.FindCell(page, 0, "Running");
            var muted = cell.QuerySelectorAll("span.table-secondary").Count(element => element.TextContent.Trim() == expectedText);

            Assert.AreEqual(expectedText, cell.TextContent.Trim(), "The cell must show the count wording");
            Assert.AreEqual(expectedMuted ? 1 : 0, muted, "Only the Not running text must be muted");
            Assert.IsEmpty(cell.QuerySelectorAll(".mud-chip, .dug-chip"), "The cell must show no chip");
        }
    }

    /// <summary>
    /// Verify the base runtime cell shows the alert summary as plain text, or the muted No runtime warning, and no chip
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task MyImagesRenderBaseRuntimeCellWithAndWithoutWarning()
    {
        var warned = CreateImage("warned", 0);
        var clean = CreateImage("clean", 0);

        warned.BaseRuntimeAlertSummary = "Base image debian:12 is running with an outdated tag";

        var testContext = CreateContext([warned, clean], "acme");

        await using (testContext)
        {
            var page = testContext.Render<MyImages>();
            var warnedCell = ListPageAssert.FindCell(page, 0, "Base runtime");
            var cleanCell = ListPageAssert.FindCell(page, 1, "Base runtime");

            Assert.AreEqual("Base image debian:12 is running with an outdated tag", warnedCell.TextContent.Trim(), "The alert summary must be the only text of the cell");
            Assert.IsEmpty(warnedCell.QuerySelectorAll("span.table-secondary"), "The alert summary must not be muted");
            Assert.AreEqual("No runtime warning", cleanCell.TextContent.Trim(), "Without a warning the cell must say so");
            Assert.AreEqual(1, cleanCell.QuerySelectorAll("span.table-secondary").Length, "Without a warning the text must be muted");
            Assert.IsEmpty(page.FindAll("td[data-label='Base runtime'] .mud-chip, td[data-label='Base runtime'] .dug-chip"), "The cell must show no chip");
        }
    }

    /// <summary>
    /// Verify the latest scan cell shows the scan message in a muted line only when there is one
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task MyImagesRenderLatestScanCellShowsMessageLineOnlyWhenNotEmpty()
    {
        var withMessage = CreateImage("with", 0);
        var withoutMessage = CreateImage("without", 0);

        withMessage.LatestScanMessage = "Registry answered with 2 tags";
        withoutMessage.LatestScanMessage = null;

        var testContext = CreateContext([withMessage, withoutMessage], "acme");

        await using (testContext)
        {
            var page = testContext.Render<MyImages>();
            var withCell = ListPageAssert.FindCell(page, 0, "Latest scan");
            var withoutCell = ListPageAssert.FindCell(page, 1, "Latest scan");

            Assert.AreEqual("Registry answered with 2 tags", withCell.QuerySelector("span.table-secondary")?.TextContent.Trim(), "The message must be muted below the indicator");
            Assert.IsEmpty(withoutCell.QuerySelectorAll("span.table-secondary"), "Without a message no muted line must follow the indicator");
        }
    }

    /// <summary>
    /// Verify every row renders its vulnerability cell with the shared component and the values of the row
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task MyImagesRenderVulnerabilityCellUsesSharedComponent()
    {
        var first = CreateImage("first", 0);
        var second = CreateImage("second", 0);

        first.VulnerabilityStatus = "Failed";
        first.VulnerabilitySeveritySummary = new VulnerabilitySeveritySummaryViewData
                                             {
                                                 HighCount = 2
                                             };
        first.ActiveBaseImageVulnerabilityFindingCount = 3;
        first.BaseImageVulnerabilitySummary = "3 active finding(s) across 1 base image";

        var testContext = CreateContext([first, second], "acme");

        await using (testContext)
        {
            var page = testContext.Render<MyImages>();
            var cells = page.FindComponents<VulnerabilityListCell>();

            Assert.HasCount(2, cells, "Every row must render the shared vulnerability cell");
            Assert.AreEqual(first.CurrentImageVersionId, cells[0].Instance.ImageVersionId, "The cell must rescan the current image version of its row");
            Assert.AreEqual("Failed", cells[0].Instance.Status, "The cell must receive the status of its row");
            Assert.AreEqual(2, cells[0].Instance.SeveritySummary?.HighCount, "The cell must receive the severity summary of its row");
            Assert.AreEqual(3, cells[0].Instance.ActiveBaseImageFindingCount, "The cell must receive the base image finding count of its row");
            Assert.AreEqual(first.BaseImageVulnerabilitySummary, cells[0].Instance.BaseImageSummary, "The cell must receive the base image summary of its row");
            Assert.IsEmpty(page.FindAll("td[data-label='Vulnerabilities'] .mud-chip"), "The old MudBlazor chips must be gone");
        }
    }

    /// <summary>
    /// Verify the table switches to cards below 960 px and labels every cell with its head
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task MyImagesRenderTableSwitchesToCardsBelow960Px()
    {
        var testContext = CreateContext([CreateImage("web", 1)], "acme");

        await using (testContext)
        {
            var page = testContext.Render<MyImages>();

            ListPageAssert.AssertCardLayout(page, TableClass, _columnHeads, "Name", "Latest scan", "Base runtime", "Vulnerabilities");
        }
    }

    /// <summary>
    /// Verify an empty list shows the empty state in a panel of its own, without table and meta
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task MyImagesRenderEmptyListShowsEmptyStateWithoutTable()
    {
        var testContext = CreateContext([], "acme");

        await using (testContext)
        {
            var page = testContext.Render<MyImages>();

            Assert.AreEqual("No own images from the Docker account are currently available.", page.Find(".empty-state-panel").TextContent.Trim(), "The empty state must show today's text");
            Assert.IsEmpty(page.FindAll("table"), "The table must not be shown for an empty list");
            Assert.IsEmpty(page.FindAll(".dug-panel__meta"), "The meta text must not be shown for an empty list");
        }
    }

    /// <summary>
    /// Verify the name cell shows the link only when the image has no description, and the description below it otherwise
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task MyImagesRenderNameCellWithoutDescriptionShowsLinkOnly()
    {
        var described = CreateImage("described", 0);
        var plain = CreateImage("plain", 0);
        var blank = CreateImage("blank", 0);
        var empty = CreateImage("empty", 0);

        described.Description = "Frontend of the shop";
        plain.Description = null;
        blank.Description = "   ";
        empty.Description = string.Empty;

        var testContext = CreateContext([described, plain, blank, empty], "acme");

        await using (testContext)
        {
            var page = testContext.Render<MyImages>();
            var describedCell = ListPageAssert.FindCell(page, 0, "Name");
            var plainCell = ListPageAssert.FindCell(page, 1, "Name");
            var blankCell = ListPageAssert.FindCell(page, 2, "Name");

            Assert.AreEqual("Frontend of the shop", describedCell.QuerySelector("span.table-secondary")?.TextContent.Trim(), "The description must stand muted below the link");
            Assert.AreEqual($"/my-images/{plain.Id}", plainCell.QuerySelector("a")?.GetAttribute("href"), "The link must lead to the detail page");
            Assert.AreEqual("plain", plainCell.TextContent.Trim(), "Without a description the cell must show the name only");
            Assert.IsEmpty(plainCell.QuerySelectorAll("span.table-secondary"), "Without a description no muted line must follow the link");
            Assert.IsEmpty(blankCell.QuerySelectorAll("span.table-secondary"), "A blank description must show no muted line");
            Assert.IsEmpty(ListPageAssert.FindCell(page, 3, "Name").QuerySelectorAll("span.table-secondary"), "An empty description must show no muted line");
        }
    }

    /// <summary>
    /// Verify the name link renders the default color class, so the project class decides its color
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task MyImagesNameLinkUsesDefaultLinkColor()
    {
        var testContext = CreateContext([CreateImage("plain", 0)], "acme");

        await using (testContext)
        {
            var page = testContext.Render<MyImages>();

            LinkColorAssert.AssertUsesDefaultColor(ListPageAssert.FindCell(page, 0, "Name").QuerySelector("a.table-link"), "name link");
        }
    }

    /// <summary>
    /// Verify the latest scan message and the base runtime alert carry the shared message class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task MyImagesRenderMessagesCarryMessageClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var image = CreateImage("web", 0);

            image.LatestScanMessage = "Scan finished with warnings";
            image.BaseRuntimeAlertSummary = "The base runtime is outdated";

            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetDiscoveryObservedImagesAsync(Arg.Any<CancellationToken>())
                       .Returns([image]);
            RegisterServices(testContext, viewService, "acme");

            var page = testContext.Render<MyImages>();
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
    public async Task MyImagesRenderStatusColumnShowsStateAndActions()
    {
        var images = ObservedImageActionAssert.CreateRowsOfEveryListedState(name => CreateImage(name, 0));
        var testContext = CreateContext(images, "acme");

        await using (testContext)
        {
            var page = testContext.Render<MyImages>();

            ObservedImageActionAssert.AssertStatusColumn(page);
        }
    }

    /// <summary>
    /// Verify the collapsed section lists the ignored repositories with their time and a Restore button that restores and reloads, also next to an empty list
    /// </summary>
    /// <param name="imageCount">Number of listed images</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC15")]
    [DataRow(0)]
    [DataRow(1)]
    public async Task MyImagesRenderIgnoredSectionListsRepositories(int imageCount)
    {
        var images = Enumerable.Range(0, imageCount).Select(index => CreateImage($"image-{index}", 0)).ToList();
        var testContext = CreateContext(images, "acme");

        await using (testContext)
        {
            var managementService = testContext.AddManagementService();
            var viewService = testContext.Services.GetRequiredService<IApplicationViewService>();
            var ignoredId = Guid.NewGuid();
            IReadOnlyList<IgnoredObservedImageData> ignored = [
                                                                  new IgnoredObservedImageData
                                                                  {
                                                                      Id = ignoredId,
                                                                      Name = "alpha",
                                                                      Repository = "docker.io/acme/alpha",
                                                                      IgnoredAtUtc = new DateTimeOffset(2026, 3, 5, 14, 0, 0, TimeSpan.FromHours(2)),
                                                                  },
                                                                  new IgnoredObservedImageData
                                                                  {
                                                                      Id = Guid.NewGuid(),
                                                                      Name = "beta",
                                                                      Repository = "docker.io/acme/beta",
                                                                  },
                                                              ];

            viewService.GetIgnoredObservedImagesAsync(Arg.Any<CancellationToken>())
                       .Returns(ignored);

            var page = testContext.Render<MyImages>();
            var section = page.Find("details");
            var rows = section.QuerySelectorAll("tbody tr").ToList();
            var heads = section.QuerySelectorAll("thead th").Select(head => head.TextContent.Trim()).Take(3).ToList();
            var firstCells = rows[0].QuerySelectorAll("td").Select(cell => cell.TextContent.Trim()).Take(3).ToList();

            Assert.AreEqual("Ignored repositories (2)", section.QuerySelector("summary")?.TextContent.Trim(), "The section must count the repositories");
            Assert.IsFalse(section.HasAttribute("open"), "The section must be collapsed");
            Assert.AreSequenceEqual(["Name", "Repository", "Ignored"], heads, "The table must carry its heads");
            Assert.HasCount(2, rows, "Every ignored repository must have a row");
            Assert.AreSequenceEqual(["alpha", "docker.io/acme/alpha", "2026-03-05 12:00 UTC"], firstCells, "The row must show name, repository and the time in UTC");

            await ObservedImageActionAssert.ClickAsync(page, "Restore alpha").ConfigureAwait(false);
            await page.WaitForAssertionAsync(() => Assert.HasCount(2, viewService.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(IApplicationViewService.GetIgnoredObservedImagesAsync)).ToList(), "The restore must reload the ignored images"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            await managementService.Received(1).RestoreAsync(ignoredId, Arg.Any<CancellationToken>()).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify no ignored section is shown when no repository is ignored
    /// </summary>
    /// <param name="imageCount">Number of listed images</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC15")]
    [DataRow(0)]
    [DataRow(1)]
    public async Task MyImagesRenderWithoutIgnoredImagesHidesSection(int imageCount)
    {
        var images = Enumerable.Range(0, imageCount).Select(index => CreateImage($"image-{index}", 0)).ToList();
        var testContext = CreateContext(images, "acme");

        await using (testContext)
        {
            var viewService = testContext.Services.GetRequiredService<IApplicationViewService>();

            viewService.GetIgnoredObservedImagesAsync(Arg.Any<CancellationToken>())
                       .Returns([]);

            var page = testContext.Render<MyImages>();

            Assert.IsEmpty(page.FindAll("details"), "Without ignored repositories no section may be shown");
        }
    }

    #endregion // Methods

    #region Helper methods

    /// <summary>
    /// Create a test context with the page's services and a list the view service returns
    /// </summary>
    /// <param name="images">Listed images</param>
    /// <param name="userName">Configured Docker Hub user name</param>
    /// <returns>Test context</returns>
    private static BunitContext CreateContext(IReadOnlyList<ObservedImageListItemData> images, string? userName)
    {
        var testContext = BlazorTestContextFactory.Create();
        var viewService = Substitute.For<IApplicationViewService>();

        viewService.GetDiscoveryObservedImagesAsync(Arg.Any<CancellationToken>())
                   .Returns(images);
        RegisterServices(testContext, viewService, userName);

        return testContext;
    }

    /// <summary>
    /// Register the services of the page
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="viewService">View service</param>
    /// <param name="userName">Configured Docker Hub user name</param>
    private static void RegisterServices(BunitContext testContext, IApplicationViewService viewService, string? userName)
    {
        var options = new DockerUpdateGuardOptions();

        options.DockerHub.UserName = userName;

        testContext.Services.AddSingleton(viewService);
        testContext.Services.AddSingleton(Substitute.For<IVulnerabilityEnrichmentService>());
        testContext.Services.AddSingleton(new DashboardRefreshState());
        testContext.Services.AddSingleton(Options.Create(options));
        testContext.Services.AddSingleton<ILogger<MyImages>>(new TestLogger<MyImages>());
    }

    /// <summary>
    /// Create an image row without findings
    /// </summary>
    /// <param name="name">Image name</param>
    /// <param name="runningCount">Linked running containers</param>
    /// <returns>Image row</returns>
    private static ObservedImageListItemData CreateImage(string name, int runningCount)
    {
        return new ObservedImageListItemData
               {
                   Id = Guid.NewGuid(),
                   Name = name,
                   CurrentImageVersionId = Guid.NewGuid(),
                   ImageReference = $"docker.io/acme/{name}:1.0",
                   LatestScanStatus = "Succeeded",
                   LinkedRuntimeContainerCount = runningCount,
                   VulnerabilityStatus = "No findings",
               };
    }

    #endregion // Helper methods
}