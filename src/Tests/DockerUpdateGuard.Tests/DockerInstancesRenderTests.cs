using Bunit;

using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using NSubstitute;

using DockerInstancesPage = DockerUpdateGuard.Components.Pages.DockerInstances;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Rendering tests for <see cref="DockerInstancesPage"/>
/// </summary>
[TestClass]
public class DockerInstancesRenderTests
{
    #region Constants

    /// <summary>
    /// Class of the page's table
    /// </summary>
    private const string TableClass = "docker-instances-table";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Column heads of several instances in order
    /// </summary>
    private static readonly string[] _columnHeads = ["Name", "Endpoint", "Connection", "Latest scan", "CPU", "Memory", "Network", "Containers"];

    /// <summary>
    /// Column heads of a single instance in order
    /// </summary>
    private static readonly string[] _singleColumnHeads = ["Name", "Endpoint", "Connection", "Latest scan", "Containers"];

    /// <summary>
    /// Labels of the usage cells in order
    /// </summary>
    private static readonly string[] _usageLabels = ["CPU", "Memory", "Network"];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify the page shows one header without eyebrow and one panel with the instance and container counts as meta
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task DockerInstancesRenderShowsHeaderWithoutEyebrowAndPanelMeta()
    {
        var testContext = CreateContext([CreateInstance("one", 3), CreateInstance("two", 2)]);

        await using (testContext)
        {
            var page = testContext.Render<DockerInstancesPage>();

            ListPageAssert.AssertHeader(page, "Docker Instances", "Configured Docker endpoints with their connection, latest runtime scan and current resource usage.");
            ListPageAssert.AssertPanel(page, "Configured instances", "2 instances · 5 containers");
            Assert.HasCount(1, page.FindAll("section.dug-panel"), "Two instances must show only the list panel");
        }
    }

    /// <summary>
    /// Verify the table of several instances has the eight column heads in order
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task DockerInstancesRenderShowsColumnHeadsInOrder()
    {
        var testContext = CreateContext([CreateInstance("one", 1), CreateInstance("two", 1)]);

        await using (testContext)
        {
            var page = testContext.Render<DockerInstancesPage>();

            Assert.AreSequenceEqual(_columnHeads, ListPageAssert.GetHeads(page), "The heads must be the eight columns in order");
        }
    }

    /// <summary>
    /// Verify an empty list shows the empty state in a panel of its own, without table and meta
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task DockerInstancesRenderEmptyListShowsEmptyStateWithoutTable()
    {
        var testContext = CreateContext([]);

        await using (testContext)
        {
            var page = testContext.Render<DockerInstancesPage>();

            Assert.AreEqual("No docker instances are configured.", page.Find(".empty-state-panel").TextContent.Trim(), "The empty state must show today's text");
            Assert.IsEmpty(page.FindAll("table"), "The table must not be shown for an empty list");
            Assert.IsEmpty(page.FindAll(".dug-panel__meta"), "The meta text must not be shown for an empty list");
        }
    }

    /// <summary>
    /// Verify the latest scan column shows the status as an indicator in its tone
    /// </summary>
    /// <param name="status">Scan status</param>
    /// <param name="tone">Expected tone CSS name</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("Succeeded", "success")]
    [DataRow("Partial", "warning")]
    [DataRow("NotScanned", "neutral")]
    public async Task DockerInstancesRenderLatestScanShowsIndicatorInTone(string status, string tone)
    {
        var instance = CreateInstance("one", 1);

        instance.LatestScanStatus = status;

        var testContext = CreateContext([instance, CreateInstance("two", 1)]);

        await using (testContext)
        {
            var page = testContext.Render<DockerInstancesPage>();

            ListPageAssert.AssertIndicator(ListPageAssert.FindCell(page, 0, "Latest scan"), status, tone);
        }
    }

    /// <summary>
    /// Verify the latest scan column shows the completion in UTC below the indicator and no time line for an instance never scanned
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task DockerInstancesWithAndWithoutScanCompletionRendersUtcOrEmptyAsync()
    {
        var scanned = CreateInstance("scanned", 1);
        var fresh = CreateInstance("fresh", 1);

        scanned.LatestScanStatus = "Succeeded";
        scanned.LatestScanCompletedAtUtc = new DateTimeOffset(2026, 11, 23, 23, 27, 0, TimeSpan.FromHours(2));
        fresh.LatestScanStatus = "NotScanned";

        var testContext = CreateContext([scanned, fresh]);

        await using (testContext)
        {
            var page = testContext.Render<DockerInstancesPage>();
            var scannedCell = ListPageAssert.FindCell(page, 0, "Latest scan");
            var freshCell = ListPageAssert.FindCell(page, 1, "Latest scan");

            Assert.AreEqual("2026-11-23 21:27 UTC", scannedCell.QuerySelector("span.table-secondary")?.TextContent.Trim(), "A completed scan must be shown in UTC with the zone suffix below the indicator");
            Assert.IsEmpty(freshCell.QuerySelectorAll("span.table-secondary"), "An instance without a completed scan must show no time line");
            Assert.IsEmpty(page.FindAll("td[data-label='Name'] span.table-secondary"), "The Name column must no longer carry the scan status");
        }
    }

    /// <summary>
    /// Verify the memory meter stands below the value only when the host memory total is known, and the value stays as today without it
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task DockerInstancesRenderMemoryMeterOnlyWithHostTotal()
    {
        var known = CreateInstance("known", 1);
        var noLimit = CreateInstance("no-limit", 1);
        var noUsage = CreateInstance("no-usage", 1);
        var over = CreateInstance("over", 1);

        known.CurrentResourceUsage = CreateUsagePoint(250, 1000);
        noLimit.CurrentResourceUsage = CreateUsagePoint(250, 0);
        noUsage.CurrentResourceUsage = null;
        over.CurrentResourceUsage = CreateUsagePoint(2000, 1000);

        var testContext = CreateContext([known, noLimit, noUsage, over]);

        await using (testContext)
        {
            var page = testContext.Render<DockerInstancesPage>();
            var knownMeter = ListPageAssert.FindCell(page, 0, "Memory").QuerySelector(".dug-meter");
            var overMeter = ListPageAssert.FindCell(page, 3, "Memory").QuerySelector(".dug-meter");

            Assert.IsNotNull(knownMeter, "A known host total must show the meter");
            Assert.AreEqual("img", knownMeter.GetAttribute("role"), "The meter must be an image for assistive technology");
            Assert.AreEqual("25 percent of host memory", knownMeter.GetAttribute("aria-label"), "The meter must announce the share");
            Assert.Contains("width: 25%", knownMeter.QuerySelector(".dug-meter__fill")?.GetAttribute("style") ?? string.Empty, "The fill must be as wide as the share");
            Assert.Contains(ResourceUsageFormatter.FormatMemory(250, 1000), ListPageAssert.FindCell(page, 0, "Memory").TextContent, "The value must stay as today");
            Assert.IsEmpty(ListPageAssert.FindCell(page, 1, "Memory").QuerySelectorAll(".dug-meter"), "A host total of 0 must show no meter");
            Assert.Contains(ResourceUsageFormatter.FormatMemory(250, 0), ListPageAssert.FindCell(page, 1, "Memory").TextContent, "Without a host total the cell must show the bytes alone");
            Assert.IsEmpty(ListPageAssert.FindCell(page, 2, "Memory").QuerySelectorAll(".dug-meter"), "A missing usage must show no meter");
            Assert.Contains("n/a", ListPageAssert.FindCell(page, 2, "Memory").TextContent, "A missing usage must show n/a");
            Assert.IsNotNull(overMeter, "A usage above the total must still show the meter");
            Assert.AreEqual("200 percent of host memory", overMeter.GetAttribute("aria-label"), "The meter must read the real percentage above 100");
            Assert.Contains("width: 100%", overMeter.QuerySelector(".dug-meter__fill")?.GetAttribute("style") ?? string.Empty, "The fill must stop at the full width");
        }
    }

    /// <summary>
    /// Verify the network cell shows each rate as its own span, with the text of the formatter unchanged
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task DockerInstancesRenderNetworkCellKeepsEachRateTogether()
    {
        var instance = CreateInstance("one", 1);
        var testContext = CreateContext([instance, CreateInstance("two", 1)]);

        await using (testContext)
        {
            var page = testContext.Render<DockerInstancesPage>();
            var cell = ListPageAssert.FindCell(page, 0, "Network");
            var rates = cell.QuerySelectorAll("span.docker-instances-table__rate");

            Assert.HasCount(2, rates, "The cell must show one span per rate");
            Assert.AreEqual($"{ResourceUsageFormatter.FormatBytesPerSecond(1024)} \u2193", rates[0].TextContent.Trim(), "The first span must hold the receive rate and its arrow");
            Assert.AreEqual($"{ResourceUsageFormatter.FormatBytesPerSecond(512)} \u2191", rates[1].TextContent.Trim(), "The second span must hold the transmit rate and its arrow");
            Assert.AreEqual(ResourceUsageFormatter.FormatCurrentNetwork(instance.CurrentResourceUsage), cell.TextContent.Trim(), "The text of the cell must stay that of the formatter");
        }
    }

    /// <summary>
    /// Verify the network cell shows n/a without a rate span when the instance has no resource usage
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task DockerInstancesRenderNetworkCellWithoutUsageShowsNotAvailable()
    {
        var instance = CreateInstance("one", 1);

        instance.CurrentResourceUsage = null;

        var testContext = CreateContext([instance, CreateInstance("two", 1)]);

        await using (testContext)
        {
            var page = testContext.Render<DockerInstancesPage>();
            var cell = ListPageAssert.FindCell(page, 0, "Network");

            Assert.AreEqual("n/a", cell.TextContent.Trim(), "A missing usage must show n/a");
            Assert.IsEmpty(cell.QuerySelectorAll("span.docker-instances-table__rate"), "A missing usage must show no rate span");
        }
    }

    /// <summary>
    /// Verify the meter announces the share rounded to a whole percent, half away from zero
    /// </summary>
    /// <param name="usageBytes">Memory usage bytes</param>
    /// <param name="expectedLabel">Expected aria label</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    [DataRow(614L, "61 percent of host memory")]
    [DataRow(615L, "62 percent of host memory")]
    [DataRow(0L, "0 percent of host memory")]
    public async Task DockerInstancesRenderMemoryMeterAnnouncesShare(long usageBytes, string expectedLabel)
    {
        var instance = CreateInstance("one", 1);

        instance.CurrentResourceUsage = CreateUsagePoint(usageBytes, 1000);

        var testContext = CreateContext([instance, CreateInstance("two", 1)]);

        await using (testContext)
        {
            var page = testContext.Render<DockerInstancesPage>();

            Assert.AreEqual(expectedLabel, ListPageAssert.FindCell(page, 0, "Memory").QuerySelector(".dug-meter")?.GetAttribute("aria-label"), "The meter must announce the rounded share");
        }
    }

    /// <summary>
    /// Verify the single-instance panel shows the three usage cells with their history charts in place of cards and chart section
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task DockerInstancesSingleInstanceWithHistoryRendersResponsiveCharts()
    {
        var testContext = CreateSingleInstanceContext([CreateUsagePoint(256, 1024), CreateUsagePoint(300, 1024)]);

        await using (testContext)
        {
            var page = testContext.Render<DockerInstancesPage>();
            var cells = page.FindAll(".dug-usage__cell");

            ListPageAssert.AssertPanel(page, "local", "unix:///var/run/docker.sock");
            Assert.AreSequenceEqual(_usageLabels, cells.Select(cell => cell.QuerySelector(".dug-usage__label")?.TextContent.Trim()).ToList(), "The panel must show the CPU, Memory and Network cells");
            Assert.HasCount(3, page.FindAll(".dug-history-chart"), "Every usage cell must draw its history chart");
            Assert.DoesNotContain("dug-chart\"", page.Markup, "The old chart wrapper must be gone");
            Assert.IsEmpty(page.FindAll(".summary-card"), "The summary cards must be gone");
            Assert.IsEmpty(page.FindAll(".mud-chart"), "The large MudBlazor charts must be gone");
            Assert.DoesNotContain("Usage history", page.Markup, "The Usage history section must be gone");
            Assert.DoesNotContain("No resource history", page.Markup, "With history there must be no empty-history text");
        }
    }

    /// <summary>
    /// Verify without stored history the usage cells show their current values without a chart and the empty-history text stands below
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task DockerInstancesRenderSingleInstanceWithoutHistoryShowsEmptyHistoryText()
    {
        var testContext = CreateSingleInstanceContext([]);

        await using (testContext)
        {
            var page = testContext.Render<DockerInstancesPage>();

            Assert.HasCount(3, page.FindAll(".dug-usage__cell"), "The three usage cells must stay");
            Assert.AreEqual(ResourceUsageFormatter.FormatCpuPercent(12.5m), page.Find(".dug-usage__cell .dug-usage__value").TextContent.Trim(), "The cells must show their current values");
            Assert.IsEmpty(page.FindAll(".dug-history-chart"), "Without history no chart must be drawn");
            Assert.Contains("No resource history is currently stored for this Docker instance.", page.Find(".dug-panel__body .empty-state-panel").TextContent, "The empty-history text must stand below the cells");
        }
    }

    /// <summary>
    /// Verify with exactly one loaded instance the table hides the usage columns and keeps the latest scan
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task DockerInstancesRenderSingleInstanceHidesUsageColumns()
    {
        var testContext = CreateSingleInstanceContext([CreateUsagePoint(256, 1024)]);

        await using (testContext)
        {
            var page = testContext.Render<DockerInstancesPage>();

            Assert.AreSequenceEqual(_singleColumnHeads, ListPageAssert.GetHeads(page), "The table must keep five columns, with the latest scan");
            Assert.IsNotEmpty(page.FindAll(".docker-instances-table--single"), "The table must carry the single-instance modifier for its column widths");
        }
    }

    /// <summary>
    /// Verify one instance without a loaded detail keeps the usage columns and shows no usage panel
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task DockerInstancesRenderSingleInstanceWithoutDetailKeepsUsageColumns()
    {
        var testContext = CreateContext([CreateInstance("local", 1)]);

        await using (testContext)
        {
            var page = testContext.Render<DockerInstancesPage>();

            Assert.AreSequenceEqual(_columnHeads, ListPageAssert.GetHeads(page), "Without the detail the table must keep its usage columns");
            Assert.IsEmpty(page.FindAll(".dug-usage"), "Without the detail no usage panel must show");
            Assert.IsEmpty(page.FindAll(".docker-instances-table--single"), "Without the detail the table must not use the single-instance widths");
        }
    }

    /// <summary>
    /// Verify the table switches to cards below 960 px and labels every cell with its head
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task DockerInstancesRenderTableSwitchesToCardsBelow960Px()
    {
        var testContext = CreateContext([CreateInstance("one", 1), CreateInstance("two", 1)]);

        await using (testContext)
        {
            var page = testContext.Render<DockerInstancesPage>();

            ListPageAssert.AssertCardLayout(page, TableClass, _columnHeads, "Latest scan", "Memory");
        }
    }

    /// <summary>
    /// Verify a failed first load shows the fixed error alert in place of the skeleton and logs the failure once
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [TestCategory("AC2")]
    public async Task DockerInstancesLoadFailureShowsFixedErrorAndLogs()
    {
        var exception = new InvalidOperationException("secret text");
        var logger = new TestLogger<DockerInstancesPage>();
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetDockerInstancesAsync(Arg.Any<CancellationToken>())
                       .Returns(Task.FromException<IReadOnlyList<DockerInstanceListItemData>>(exception));

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton<ILogger<DockerInstancesPage>>(logger);

            var page = testContext.Render<DockerInstancesPage>();

            await DetailPageAssert.AssertLoadErrorAsync(page, "Loading the Docker instances failed: unexpected error", "secret text").ConfigureAwait(false);
            DetailPageAssert.AssertLoadLoggedOnce(logger, "LoadDockerInstances", exception);
        }
    }

    /// <summary>
    /// Verify a failing instance detail call shows no part of the data: no instance row and no single-instance section
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task DockerInstancesDetailLoadFailureShowsNoInstanceData()
    {
        var exception = new InvalidOperationException("secret text");
        var logger = new TestLogger<DockerInstancesPage>();
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();
            var instanceId = Guid.NewGuid();

            viewService.GetDockerInstancesAsync(Arg.Any<CancellationToken>())
                       .Returns(Task.FromResult<IReadOnlyList<DockerInstanceListItemData>>([
                                                                                               new DockerInstanceListItemData
                                                                                               {
                                                                                                   Id = instanceId,
                                                                                                   Name = "unique-instance-name",
                                                                                                   EndpointUri = "unix:///var/run/docker.sock",
                                                                                               },
                                                                                           ]));
            viewService.GetDockerInstanceDetailAsync(instanceId, Arg.Any<CancellationToken>())
                       .Returns(Task.FromException<DockerInstanceDetailViewData?>(exception));

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton<ILogger<DockerInstancesPage>>(logger);

            var page = testContext.Render<DockerInstancesPage>();

            await DetailPageAssert.AssertLoadErrorAsync(page, "Loading the Docker instances failed: unexpected error", "secret text", "unique-instance-name").ConfigureAwait(false);
            DetailPageAssert.AssertLoadLoggedOnce(logger, "LoadDockerInstances", exception);
        }
    }

    /// <summary>
    /// Verify the name link renders the default color class, so the project class decides its color
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task DockerInstancesNameLinkUsesDefaultLinkColor()
    {
        var testContext = CreateContext([CreateInstance("one", 1), CreateInstance("two", 1)]);

        await using (testContext)
        {
            var page = testContext.Render<DockerInstancesPage>();

            LinkColorAssert.AssertUsesDefaultColor(ListPageAssert.FindCell(page, 0, "Name").QuerySelector("a.table-link"), "name link");
        }
    }

    /// <summary>
    /// Create a test context with the page's services and a list the view service returns
    /// </summary>
    /// <param name="instances">Listed Docker instances</param>
    /// <returns>Test context</returns>
    private static BunitContext CreateContext(IReadOnlyList<DockerInstanceListItemData> instances)
    {
        var testContext = BlazorTestContextFactory.Create();
        var viewService = Substitute.For<IApplicationViewService>();

        viewService.GetDockerInstancesAsync(Arg.Any<CancellationToken>())
                   .Returns(instances);

        testContext.Services.AddSingleton(viewService);

        return testContext;
    }

    /// <summary>
    /// Create a test context with exactly one instance whose detail loads with the history
    /// </summary>
    /// <param name="history">Resource usage history of the instance</param>
    /// <returns>Test context</returns>
    private static BunitContext CreateSingleInstanceContext(IReadOnlyList<ResourceUsagePointViewData> history)
    {
        var instance = CreateInstance("local", 1);
        var testContext = CreateContext([instance]);
        var viewService = testContext.Services.GetRequiredService<IApplicationViewService>();

        viewService.GetDockerInstanceDetailAsync(instance.Id, Arg.Any<CancellationToken>())
                   .Returns(Task.FromResult<DockerInstanceDetailViewData?>(new DockerInstanceDetailViewData
                                                                           {
                                                                               Id = instance.Id,
                                                                               Name = "local",
                                                                               EndpointUri = instance.EndpointUri,
                                                                               CurrentResourceUsage = CreateUsagePoint(256, 1024),
                                                                               ResourceUsageHistory = history,
                                                                           }));

        return testContext;
    }

    /// <summary>
    /// Create an instance row with a current resource usage
    /// </summary>
    /// <param name="name">Instance name</param>
    /// <param name="containerCount">Runtime container count</param>
    /// <returns>Instance row</returns>
    private static DockerInstanceListItemData CreateInstance(string name, int containerCount)
    {
        return new DockerInstanceListItemData
               {
                   Id = Guid.NewGuid(),
                   Name = name,
                   EndpointUri = "unix:///var/run/docker.sock",
                   ConnectionKind = "Socket",
                   LatestScanStatus = "Succeeded",
                   RuntimeContainerCount = containerCount,
                   CurrentResourceUsage = CreateUsagePoint(256, 1024),
               };
    }

    /// <summary>
    /// Create a resource usage point for the tests
    /// </summary>
    /// <param name="memoryUsageBytes">Memory usage bytes</param>
    /// <param name="memoryLimitBytes">Host memory total bytes</param>
    /// <returns>Resource usage point</returns>
    private static ResourceUsagePointViewData CreateUsagePoint(long memoryUsageBytes, long memoryLimitBytes)
    {
        return new ResourceUsagePointViewData
               {
                   CpuPercent = 12.5m,
                   MemoryUsageBytes = memoryUsageBytes,
                   MemoryLimitBytes = memoryLimitBytes,
                   NetworkRxBytesPerSecond = 1024,
                   NetworkTxBytesPerSecond = 512,
                   RecordedAtUtc = new DateTimeOffset(2026, 11, 23, 21, 0, 0, TimeSpan.Zero),
               };
    }

    #endregion // Methods
}