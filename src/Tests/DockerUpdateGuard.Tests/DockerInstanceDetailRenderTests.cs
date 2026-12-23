using Bunit;

using DockerUpdateGuard.Components.Pages;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Rendering tests for <see cref="DockerInstanceDetail"/>
/// </summary>
[TestClass]
public class DockerInstanceDetailRenderTests
{
    #region Constants

    /// <summary>
    /// Endpoint of the instance of the tests
    /// </summary>
    private const string Endpoint = "tcp://10.0.0.5:2375";

    /// <summary>
    /// Connection kind of the instance of the tests
    /// </summary>
    private const string ConnectionKind = "Docker API";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify the header shows the breadcrumb, the instance name as the title and the line with the endpoint and the connection kind, and neither chips nor eyebrow
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task DockerInstanceDetailHeaderShowsBreadcrumbTitleAndEndpointLine()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, CreateDetail([]));
            var breadcrumb = page.Find(".dug-page-header__breadcrumb");
            var link = breadcrumb.QuerySelector("a");

            Assert.AreEqual("Prod Host", page.Find("h1").TextContent.Trim(), "The title must be the instance name");
            Assert.AreEqual("Docker Instances", link?.TextContent.Trim(), "The breadcrumb must start with the list link");
            Assert.AreEqual("/docker-instances", link?.GetAttribute("href"), "The breadcrumb link must point to the list");
            Assert.AreEqual("Docker Instances / Prod Host", ImageDetailPageHelper.Normalize(breadcrumb.TextContent), "The breadcrumb must end with the instance name");
            Assert.AreEqual($"{Endpoint} · {ConnectionKind}", ImageDetailPageHelper.Normalize(page.Find("p.dug-page-header__description").TextContent), "The line must show the endpoint and the connection kind");
            Assert.IsEmpty(page.FindAll(".dug-page-header .dug-chip"), "The header must show no chips");
            Assert.IsEmpty(page.FindAll(".page-eyebrow"), "The page must show no eyebrow");
            Assert.DoesNotContain("Endpoint drilldown", page.Markup, "The page must show no eyebrow text");
            Assert.DoesNotContain("Inspect the current runtime containers", page.Markup, "The page must show no old description");
        }
    }

    /// <summary>
    /// Verify the Containers panel shows the count as its meta, the four columns and a row per container with the tag format of the list, the own image link and the resource usage
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task DockerInstanceDetailContainersPanelShowsMetaAndColumns()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var observedImageId = Guid.NewGuid();
            var containers = Enumerable.Range(1, 15)
                                       .Select(index => CreateContainer($"web{index}", "8.0", null))
                                       .ToList();

            containers[0] = CreateContainer("api", "latest", "1.2.3");
            containers[0].LinkedObservedImageId = observedImageId;
            containers[0].LinkedObservedImageName = "Company API";
            containers[0].CurrentResourceUsage = new ResourceUsagePointViewData
                                                 {
                                                     // 12.5 %; 104857600 B = 100.0 MB of 1073741824 B = 1.0 GB; 2048 B/s = 2.0 KB/s; 512 B/s = 512.0 B/s
                                                     CpuPercent = 12.5m,
                                                     MemoryUsageBytes = 104857600,
                                                     MemoryLimitBytes = 1073741824,
                                                     NetworkRxBytesPerSecond = 2048,
                                                     NetworkTxBytesPerSecond = 512,
                                                 };

            var page = Render(testContext, CreateDetail(containers));
            var panel = ImageDetailPageHelper.FindPanel(page, "Containers");
            var headers = panel.QuerySelectorAll("th")
                               .Select(header => header.TextContent.Trim())
                               .ToList();
            var rows = panel.QuerySelectorAll("tbody tr");
            var container = rows[0].QuerySelector("td[data-label='Container']");
            var link = container?.QuerySelector("a.table-link");
            var ownImage = container?.QuerySelector("a.table-secondary");

            Assert.AreEqual("15 containers", panel.QuerySelector(".dug-panel__meta")?.TextContent.Trim(), "The meta must count the containers");
            Assert.AreEqual("Container|CPU|Memory|Network", string.Join('|', headers), "The table must have the four columns");
            Assert.HasCount(15, rows, "The table must hold a row per container");
            Assert.AreEqual("api", link?.TextContent.Trim(), "The container name must be a link");
            Assert.AreEqual($"/runtime-containers/{containers[0].DockerInstanceId}/abc123", link?.GetAttribute("href"), "The link must point to the container detail");
            Assert.AreEqual("latest (1.2.3)", container?.QuerySelector("span.table-secondary")?.TextContent.Trim(), "The tag must show its resolved version as the list does");
            Assert.AreEqual("Own image · Company API", ownImage?.TextContent.Trim(), "The own image must be shown in the container cell");
            Assert.AreEqual($"/observed-images/{observedImageId}", ownImage?.GetAttribute("href"), "The own image must link to the image");
            Assert.AreEqual("12.5 %", rows[0].QuerySelector("td[data-label='CPU']")?.TextContent.Trim(), "The CPU value must stay");
            Assert.AreEqual("100.0 MB / 1.0 GB", rows[0].QuerySelector("td[data-label='Memory']")?.TextContent.Trim(), "The memory value must stay");
            Assert.AreEqual("2.0 KB/s ↓ / 512.0 B/s ↑", rows[0].QuerySelector("td[data-label='Network']")?.TextContent.Trim(), "The network value must stay");
            Assert.AreEqual("8.0", rows[1].QuerySelector("td[data-label='Container'] span.table-secondary")?.TextContent.Trim(), "A tag without a resolved version must stand alone");
            Assert.AreEqual("n/a", rows[1].QuerySelector("td[data-label='CPU']")?.TextContent.Trim(), "A container without usage must show n/a");
            Assert.IsEmpty(rows[1].QuerySelectorAll("a.table-secondary"), "A container without a linked image must show no own image link");
        }
    }

    /// <summary>
    /// Verify the containers table of the instance switches to cards below 960 px with MudBlazor's small breakpoint, so it never shows header-less cells between 960 and 1280 px
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task DockerInstanceDetailContainersTableSwitchesToCardsBelow960Px()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, CreateDetail([CreateContainer("api", "latest", null)]));

            DetailPageAssert.AssertSmallCardBreakpoint(page, ".mud-table.section-table");
        }
    }

    /// <summary>
    /// Verify one container is counted in the singular
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task DockerInstanceDetailSingleContainerUsesSingularMeta()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, CreateDetail([CreateContainer("api", "latest", null)]));

            Assert.AreEqual("1 container", ImageDetailPageHelper.FindPanel(page, "Containers").QuerySelector(".dug-panel__meta")?.TextContent.Trim(), "One container must be counted in the singular");
        }
    }

    /// <summary>
    /// Verify an instance without containers shows the zero count and the note instead of a table
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task DockerInstanceDetailWithoutContainersShowsEmptyNote()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, CreateDetail([]));
            var panel = ImageDetailPageHelper.FindPanel(page, "Containers");

            Assert.AreEqual("0 containers", panel.QuerySelector(".dug-panel__meta")?.TextContent.Trim(), "The meta must show the zero count");
            Assert.AreEqual("No containers are currently observed on this Docker instance.", panel.QuerySelector(".empty-state-panel")?.TextContent.Trim(), "The panel must show the empty note");
            Assert.IsEmpty(panel.QuerySelectorAll("table"), "The panel must show no table without containers");
        }
    }

    /// <summary>
    /// Verify the page shows the Resource usage and Containers panels in this order and no details column
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task DockerInstanceDetailShowsNoDetailsColumn()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail([CreateContainer("api", "latest", null)]);
            var usage = CreateUsagePoint(0);

            detail.CurrentResourceUsage = usage;
            detail.ResourceUsageHistory = [usage];

            var page = Render(testContext, detail);

            Assert.AreEqual("Resource usage|Containers", string.Join('|', page.FindAll("section.dug-panel .dug-panel__title").Select(title => title.TextContent.Trim())), "The page must show the Resource usage and Containers panels in this order");
            Assert.IsEmpty(page.FindAll(".dug-detail"), "The page must show no details column grid");
            Assert.IsEmpty(page.FindAll(".dug-detail__aside"), "The page must show no details column");
            Assert.DoesNotContain("section-paper", page.Markup, "The page must not use the old panel");
        }
    }

    /// <summary>
    /// Verify the Resource usage panel precedes the Containers panel and shows the meta, the three cells with their current values and a chart per cell
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task DockerInstanceDetailShowsResourceUsagePanelBeforeContainers()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail([CreateContainer("api", "latest", null)]);

            detail.CurrentResourceUsage = CreateUsagePoint(0);
            detail.ResourceUsageHistory = [CreateUsagePoint(1), CreateUsagePoint(0)];

            var page = Render(testContext, detail);
            var panel = ImageDetailPageHelper.FindPanel(page, "Resource usage");
            var cells = panel.QuerySelectorAll(".dug-usage > *").ToList();
            var expected = new[]
                           {
                               ("CPU", "12.5 %", "CPU history, last 24 hours"),
                               ("Memory", "256.0 MB / 1.0 GB", "Memory history, last 24 hours"),
                               ("Network", "1.0 KB/s ↓ / 512.0 B/s ↑", "Network history, last 24 hours")
                           };

            Assert.AreEqual("Resource usage|Containers", string.Join('|', page.FindAll("section.dug-panel .dug-panel__title").Select(title => title.TextContent.Trim())), "The Resource usage panel must come before the Containers panel");
            Assert.AreEqual("Current value and the last 24 hours", panel.QuerySelector(".dug-panel__meta")?.TextContent.Trim(), "The panel must carry its meta text");
            Assert.HasCount(3, cells, "The panel must show three usage cells");

            for (var index = 0; index < expected.Length; index++)
            {
                var (label, value, chartLabel) = expected[index];

                var text = ImageDetailPageHelper.Normalize(cells[index].TextContent);

                Assert.StartsWith(label, text, $"The {label} cell must start with its label");
                Assert.Contains(value, text, $"The {label} cell must show the current value");
                Assert.AreEqual(chartLabel, cells[index].QuerySelector("svg[role='img']")?.GetAttribute("aria-label"), $"The {label} cell must show its chart");
            }

            Assert.DoesNotContain("No resource history is currently stored for this Docker instance.", page.Markup, "The empty note must stay hidden with samples");
        }
    }

    /// <summary>
    /// Verify the Resource usage panel without samples shows n/a in every cell, no chart and the empty note
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task DockerInstanceDetailResourceUsageWithoutSamplesShowsNotAvailableAndEmptyNote()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, CreateDetail([CreateContainer("api", "latest", null)]));
            var panel = ImageDetailPageHelper.FindPanel(page, "Resource usage");
            var cells = panel.QuerySelectorAll(".dug-usage > *").ToList();

            Assert.HasCount(3, cells, "The panel must still show its three cells");
            Assert.IsTrue(cells.All(cell => ImageDetailPageHelper.Normalize(cell.TextContent).Contains("n/a", StringComparison.Ordinal)), "Every cell must show n/a without a current sample");
            Assert.IsEmpty(panel.QuerySelectorAll("svg"), "No chart must render without samples");
            Assert.Contains("No resource history is currently stored for this Docker instance.", panel.TextContent, "The panel must show the empty note");
        }
    }

    /// <summary>
    /// Verify only the container cell of the containers table may break inside a word
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task DockerInstanceDetailContainersTableOnlyContainerCarriesReferenceClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = Render(testContext, CreateDetail([CreateContainer("api", "latest", null)]));
            var panel = ImageDetailPageHelper.FindPanel(page, "Containers");

            DetailPageAssert.AssertCellsCarryingClass(panel, "dug-reference-text", "Container");
        }
    }

    /// <summary>
    /// Create a runtime container list item
    /// </summary>
    /// <param name="name">Container name</param>
    /// <param name="currentTag">Current tag</param>
    /// <param name="resolvedVersionTag">Resolved version tag</param>
    /// <returns>Container</returns>
    private static RuntimeContainerListItemData CreateContainer(string name, string currentTag, string? resolvedVersionTag)
    {
        return new RuntimeContainerListItemData
               {
                   DockerInstanceId = Guid.NewGuid(),
                   ContainerId = "abc123",
                   ContainerName = name,
                   CurrentTag = currentTag,
                   ResolvedVersionTag = resolvedVersionTag,
               };
    }

    /// <summary>
    /// Create a usage point of the instance
    /// </summary>
    /// <param name="minutes">Minutes after the base time</param>
    /// <returns>Usage point</returns>
    private static ResourceUsagePointViewData CreateUsagePoint(int minutes)
    {
        // 12.5 %; 268435456 B = 256.0 MB of 1073741824 B = 1.0 GB; 1024 B/s = 1.0 KB/s; 512 B/s = 512.0 B/s
        return new ResourceUsagePointViewData
               {
                   CpuPercent = 12.5m,
                   MemoryUsageBytes = 256 * 1024 * 1024,
                   MemoryLimitBytes = 1024 * 1024 * 1024,
                   NetworkRxBytesPerSecond = 1024,
                   NetworkTxBytesPerSecond = 512,
                   RecordedAtUtc = new DateTimeOffset(2026, 3, 5, 12, 0, 0, TimeSpan.Zero).AddMinutes(minutes),
               };
    }

    /// <summary>
    /// Create the detail of the instance of the tests with containers
    /// </summary>
    /// <param name="containers">Containers</param>
    /// <returns>Detail</returns>
    private static DockerInstanceDetailViewData CreateDetail(List<RuntimeContainerListItemData> containers)
    {
        return new DockerInstanceDetailViewData
               {
                   Id = Guid.NewGuid(),
                   Name = "Prod Host",
                   EndpointUri = Endpoint,
                   ConnectionKind = ConnectionKind,
                   RuntimeContainerCount = containers.Count,
                   RuntimeContainers = containers,
               };
    }

    /// <summary>
    /// Render the page for a detail
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="detail">Detail</param>
    /// <returns>Rendered page</returns>
    private static IRenderedComponent<DockerInstanceDetail> Render(BunitContext testContext, DockerInstanceDetailViewData detail)
    {
        var viewService = Substitute.For<IApplicationViewService>();

        viewService.GetDockerInstanceDetailAsync(detail.Id, Arg.Any<CancellationToken>())
                   .Returns(detail);
        ImageDetailPageHelper.RegisterServices(testContext, viewService, null, null);

        return testContext.Render<DockerInstanceDetail>(parameters => parameters.Add(page => page.DockerInstanceId, detail.Id));
    }

    #endregion // Methods
}