using System.Globalization;
using System.Text.RegularExpressions;

using AngleSharp.Dom;

using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="ResourceHistoryChart"/>
/// </summary>
[TestClass]
public partial class ResourceHistoryChartTests
{
    #region Constants

    /// <summary>
    /// Time limit of the coordinate pattern in milliseconds
    /// </summary>
    private const int RegexTimeoutMilliseconds = 5000;

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify a line chart renders a labelled image with an area fill and a line that keep their stroke width
    /// </summary>
    /// <param name="kind">Chart kind</param>
    /// <param name="expectedLabel">Expected accessible name</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow(ResourceHistoryChartKind.Cpu, "CPU history, last 24 hours")]
    [DataRow(ResourceHistoryChartKind.Memory, "Memory history, last 24 hours")]
    public async Task ResourceHistoryChartLineKindRendersLabelledImageWithLineAndArea(ResourceHistoryChartKind kind, string expectedLabel)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = Render(testContext, kind, [CreateSample(0, 10m, 1048576L, 1024m, 512m), CreateSample(1, 50m, 3145728L, 2048m, 256m), CreateSample(2, 30m, 2097152L, 512m, 128m)]);
            var svg = component.Find(".dug-history-chart svg");
            var paths = component.FindAll(".dug-history-chart svg path");

            Assert.AreEqual("img", svg.GetAttribute("role"), "The chart must be announced as an image");
            Assert.AreEqual(expectedLabel, svg.GetAttribute("aria-label"), "The chart must carry its accessible name");
            Assert.AreEqual("0 0 100 72", svg.GetAttribute("viewBox"), "The chart must use a 100 by 72 view box");
            Assert.AreEqual("none", svg.GetAttribute("preserveAspectRatio"), "The chart must stretch to its box");
            Assert.HasCount(2, paths, "A line chart must draw an area and a line");
            Assert.IsTrue(paths.All(path => path.GetAttribute("vector-effect") == "non-scaling-stroke"), "Every path must keep its stroke width");
            Assert.HasCount(1, paths.Where(path => ReadPath(path).EndsWith('Z')).ToList(), "Exactly one path must be the closed area");

            var line = paths.Single(path => ReadPath(path).EndsWith('Z') == false);
            var area = paths.Single(path => ReadPath(path).EndsWith('Z'));

            Assert.StartsWith(ReadPath(line), ReadPath(area), "The area must follow the line");
        }
    }

    /// <summary>
    /// Verify a network chart draws received and sent traffic as two lines on one scale
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task ResourceHistoryChartNetworkDrawsTwoLinesOnOneScale()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = Render(testContext, ResourceHistoryChartKind.Network, [CreateSample(0, 1m, 1L, 0m, 0m), CreateSample(1, 1m, 1L, 100m, 50m)]);
            var svg = component.Find(".dug-history-chart svg");
            var paths = component.FindAll(".dug-history-chart svg path");

            Assert.AreEqual("Network history, last 24 hours", svg.GetAttribute("aria-label"), "The chart must carry its accessible name");
            Assert.AreEqual("img", svg.GetAttribute("role"), "The chart must be announced as an image");
            Assert.HasCount(2, paths, "A network chart must draw two lines");
            Assert.IsTrue(paths.All(path => path.GetAttribute("vector-effect") == "non-scaling-stroke"), "Every path must keep its stroke width");
            Assert.DoesNotContain(path => ReadPath(path).EndsWith('Z'), paths, "A network chart must draw no area");

            var received = ReadCoordinates(ReadPath(paths[0]));
            var sent = ReadCoordinates(ReadPath(paths[1]));

            Assert.AreEqual(received[0].Y, sent[0].Y, "Both lines must start at the bottom of the shared scale");
            Assert.IsLessThan(sent[^1].Y, received[^1].Y, "The received line (100) must end above the sent line (50)");
            Assert.IsTrue(sent[^1].Y > received[^1].Y && sent[^1].Y < sent[0].Y, "The sent line must end between the top and the bottom of the shared scale, not at the top");
        }
    }

    /// <summary>
    /// Verify a single network sample draws each line at its scaled height instead of both at mid-height
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task ResourceHistoryChartNetworkSingleSampleDrawsLinesAtScaledHeights()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = Render(testContext, ResourceHistoryChartKind.Network, [CreateSample(0, 1m, 1L, 100m, 50m)]);
            var paths = component.FindAll(".dug-history-chart svg path");

            Assert.HasCount(2, paths, "A network chart must draw two lines");

            var received = ReadCoordinates(ReadPath(paths[0]));
            var sent = ReadCoordinates(ReadPath(paths[1]));

            Assert.IsLessThan(sent[0].Y, received[0].Y, "The larger received rate must be drawn above the smaller sent rate");
            Assert.AreEqual(0d, received[0].X, "A single sample must start at the left edge");
            Assert.AreEqual(100d, received[^1].X, "A single sample must reach the right edge");
        }
    }

    /// <summary>
    /// Verify a network chart renders a legend after the range line with a received and a sent item, each starting with a decorative swatch
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task ResourceHistoryChartNetworkRendersLegendWithSwatches()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = Render(testContext, ResourceHistoryChartKind.Network, [CreateSample(0, 1m, 1L, 100m, 50m), CreateSample(1, 1m, 1L, 200m, 25m)]);
            var legend = component.Find("span.dug-history-chart__legend");
            var items = legend.QuerySelectorAll("span.dug-history-chart__legend-item");
            var range = component.Find("span.dug-history-chart__range");

            var next = range.NextElementSibling;

            Assert.IsNotNull(next, "The range line must have a following element");
            Assert.IsTrue(next.Matches("span.dug-history-chart__legend"), "The legend must follow the range line");
            Assert.HasCount(2, items, "The legend must hold two items");
            Assert.AreEqual("↓ received", items[0].TextContent.Trim(), "The first item must name the received line");
            Assert.AreEqual("↑ sent", items[1].TextContent.Trim(), "The second item must name the sent line");

            var received = items[0].FirstElementChild!;
            var sent = items[1].FirstElementChild!;

            Assert.AreEqual("dug-history-chart__swatch dug-history-chart__swatch--network-rx", received.GetAttribute("class"), "The first swatch must be the received one");
            Assert.AreEqual("dug-history-chart__swatch dug-history-chart__swatch--network-tx", sent.GetAttribute("class"), "The second swatch must be the sent one");
            Assert.AreEqual("span", received.LocalName, "The received swatch must be a span");
            Assert.AreEqual("span", sent.LocalName, "The sent swatch must be a span");
            Assert.AreEqual(0, received.ChildNodes.Length + sent.ChildNodes.Length, "Both swatches must be empty");
            Assert.AreEqual("true", received.GetAttribute("aria-hidden"), "The received swatch must be hidden from assistive technology");
            Assert.AreEqual("true", sent.GetAttribute("aria-hidden"), "The sent swatch must be hidden from assistive technology");
            Assert.AreEqual(NodeType.Element, items[0].FirstChild!.NodeType, "The swatch must come first in the item");
        }
    }

    /// <summary>
    /// Verify a CPU or memory chart renders no legend
    /// </summary>
    /// <param name="kind">Chart kind</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow(ResourceHistoryChartKind.Cpu)]
    [DataRow(ResourceHistoryChartKind.Memory)]
    public async Task ResourceHistoryChartCpuAndMemoryRenderNoLegend(ResourceHistoryChartKind kind)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = Render(testContext, kind, [CreateSample(0, 1m, 1L, 100m, 50m), CreateSample(1, 2m, 2L, 200m, 25m)]);

            Assert.HasCount(1, component.FindAll("span.dug-history-chart__range"), "The range line must be rendered");
            Assert.IsEmpty(component.FindAll(".dug-history-chart__legend"), $"A {kind} chart must render no legend");
            Assert.IsEmpty(component.FindAll(".dug-history-chart__swatch"), $"A {kind} chart must render no swatch");
        }
    }

    /// <summary>
    /// Verify one sample or equal samples draw a flat line at mid-height
    /// </summary>
    /// <param name="kind">Chart kind</param>
    /// <param name="sampleCount">Number of equal samples</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow(ResourceHistoryChartKind.Cpu, 1)]
    [DataRow(ResourceHistoryChartKind.Cpu, 3)]
    [DataRow(ResourceHistoryChartKind.Memory, 1)]
    [DataRow(ResourceHistoryChartKind.Memory, 3)]
    [DataRow(ResourceHistoryChartKind.Network, 1)]
    [DataRow(ResourceHistoryChartKind.Network, 3)]
    public async Task ResourceHistoryChartEqualValuesDrawFlatLineAtMidHeight(ResourceHistoryChartKind kind, int sampleCount)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var samples = Enumerable.Range(0, sampleCount)
                                    .Select(minute => CreateSample(minute, 5m, 1048576L, 1024m, 1024m))
                                    .ToList();

            var component = Render(testContext, kind, samples);
            var lines = component.FindAll(".dug-history-chart svg path").Where(path => ReadPath(path).EndsWith('Z') == false).ToList();

            Assert.IsNotEmpty(lines, "The chart must draw at least one line");

            foreach (var line in lines)
            {
                var ordinates = ReadCoordinates(ReadPath(line)).Select(coordinate => coordinate.Y).Distinct().ToList();

                Assert.HasCount(1, ordinates, $"A {kind} line of equal values must be flat");
                Assert.AreEqual(36d, ordinates[0], $"A {kind} line of equal values must be drawn at mid-height of the 72 px chart");
            }
        }
    }

    /// <summary>
    /// Verify samples of zeros draw every line on the bottom line (72 px chart, padding 2: ordinate 70), both network lines included
    /// </summary>
    /// <param name="kind">Chart kind</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow(ResourceHistoryChartKind.Cpu)]
    [DataRow(ResourceHistoryChartKind.Network)]
    public async Task ResourceHistoryChartZeroValuesDrawLinesOnBottomLine(ResourceHistoryChartKind kind)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var samples = Enumerable.Range(0, 3)
                                    .Select(minute => CreateSample(minute, 0m, 0L, 0m, 0m))
                                    .ToList();

            var component = Render(testContext, kind, samples);
            var lines = component.FindAll(".dug-history-chart svg path").Where(path => ReadPath(path).EndsWith('Z') == false).ToList();

            Assert.HasCount(kind == ResourceHistoryChartKind.Network ? 2 : 1, lines, $"A {kind} chart must draw its lines");

            foreach (var line in lines)
            {
                var ordinates = ReadCoordinates(ReadPath(line)).Select(coordinate => coordinate.Y).Distinct().ToList();

                Assert.HasCount(1, ordinates, $"A {kind} line of zeros must be flat");
                Assert.AreEqual(70d, ordinates[0], $"A {kind} line of zeros must be drawn on the bottom line of the 72 px chart");
            }
        }
    }

    /// <summary>
    /// Verify the chart draws the samples oldest first whatever order they arrive in
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task ResourceHistoryChartDrawsSamplesOldestFirst()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            // Chronological CPU values 10, 50, 30; delivered newest first with the middle sample last
            var component = Render(testContext, ResourceHistoryChartKind.Cpu, [CreateSample(2, 30m, 1L, 0m, 0m), CreateSample(0, 10m, 1L, 0m, 0m), CreateSample(1, 50m, 1L, 0m, 0m)]);
            var line = component.FindAll(".dug-history-chart svg path").Single(path => ReadPath(path).EndsWith('Z') == false);
            var points = ReadCoordinates(ReadPath(line));

            Assert.IsGreaterThan(points[^1].Y, points[0].Y, "The oldest sample (10) must be drawn at the left, below the newest sample (30) at the right");
            Assert.IsGreaterThan(points[0].X, points[^1].X, "The path must run from the left to the right");
        }
    }

    /// <summary>
    /// Verify the range line under the chart names the minimum and maximum of the period in the formats of the current values
    /// </summary>
    /// <param name="kind">Chart kind</param>
    /// <param name="expectedText">Expected range text</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow(ResourceHistoryChartKind.Cpu, "Min 10.0 % · max 50.0 %")]
    [DataRow(ResourceHistoryChartKind.Memory, "Min 1.0 MB · max 3.0 MB")]
    [DataRow(ResourceHistoryChartKind.Network, "Max 2.0 KB/s ↓ / 512.0 B/s ↑")]
    public async Task ResourceHistoryChartShowsRangeLine(ResourceHistoryChartKind kind, string expectedText)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            // CPU 10, 50, 30 %; memory 1, 3, 2 MB; received 1024, 2048, 512 B/s; sent 512, 256, 128 B/s
            var component = Render(testContext, kind, [CreateSample(0, 10m, 1048576L, 1024m, 512m), CreateSample(1, 50m, 3145728L, 2048m, 256m), CreateSample(2, 30m, 2097152L, 512m, 128m)]);
            var ranges = component.FindAll(".dug-history-chart span.dug-history-chart__range");

            Assert.HasCount(1, ranges, "The chart must render one range line");
            Assert.AreEqual(expectedText, ranges[0].TextContent.Trim(), "The range line must show the extremes of the period");
        }
    }

    /// <summary>
    /// Verify equal samples show the same value as minimum and maximum
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task ResourceHistoryChartEqualValuesShowSameMinimumAndMaximum()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = Render(testContext, ResourceHistoryChartKind.Cpu, [CreateSample(0, 0m, 1L, 0m, 0m)]);

            Assert.AreEqual("Min 0.0 % · max 0.0 %", component.Find(".dug-history-chart__range").TextContent.Trim(), "One sample must show its value as minimum and maximum");
        }
    }

    /// <summary>
    /// Verify a chart without samples, or without a kind, renders nothing
    /// </summary>
    /// <param name="kind">Chart kind</param>
    /// <param name="sampleCount">Number of samples</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow(ResourceHistoryChartKind.Cpu, 0)]
    [DataRow(ResourceHistoryChartKind.Memory, 0)]
    [DataRow(ResourceHistoryChartKind.Network, 0)]
    [DataRow(ResourceHistoryChartKind.NotSet, 0)]
    [DataRow(ResourceHistoryChartKind.NotSet, 2)]
    public async Task ResourceHistoryChartWithoutSamplesRendersNothing(ResourceHistoryChartKind kind, int sampleCount)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var samples = Enumerable.Range(0, sampleCount)
                                    .Select(minute => CreateSample(minute, 5m, 1048576L, 1024m, 512m))
                                    .ToList();

            var component = Render(testContext, kind, samples);

            Assert.IsEmpty(component.Markup.Trim(), $"A {kind} chart with {sampleCount} samples must render nothing");
            Assert.IsEmpty(component.FindAll("svg"), "No chart image must be rendered");
        }
    }

    /// <summary>
    /// Verify a chart whose history was never supplied renders nothing
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task ResourceHistoryChartNullHistoryRendersNothing()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = Render(testContext, ResourceHistoryChartKind.Cpu, null!);

            Assert.IsEmpty(component.FindAll("svg"), "A chart without a history must render no chart image");
        }
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Match a coordinate pair of path data
    /// </summary>
    /// <returns>Regular expression</returns>
    [GeneratedRegex(@"(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?)", RegexOptions.None, RegexTimeoutMilliseconds)]
    private static partial Regex CreateCoordinatePattern();

    /// <summary>
    /// Create a usage sample
    /// </summary>
    /// <param name="minutes">Minutes after the base time</param>
    /// <param name="cpuPercent">CPU percentage</param>
    /// <param name="memoryUsageBytes">Memory usage in bytes</param>
    /// <param name="receivedBytesPerSecond">Received bytes per second</param>
    /// <param name="sentBytesPerSecond">Sent bytes per second</param>
    /// <returns>Sample</returns>
    private static ResourceUsagePointViewData CreateSample(int minutes, decimal cpuPercent, long memoryUsageBytes, decimal receivedBytesPerSecond, decimal sentBytesPerSecond)
    {
        return new ResourceUsagePointViewData
               {
                   CpuPercent = cpuPercent,
                   MemoryUsageBytes = memoryUsageBytes,
                   MemoryLimitBytes = 1073741824L,
                   NetworkRxBytesPerSecond = receivedBytesPerSecond,
                   NetworkTxBytesPerSecond = sentBytesPerSecond,
                   RecordedAtUtc = new DateTimeOffset(2026, 11, 23, 21, 0, 0, TimeSpan.Zero).AddMinutes(minutes),
               };
    }

    /// <summary>
    /// Render the chart
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="kind">Chart kind</param>
    /// <param name="history">Samples</param>
    /// <returns>Rendered chart</returns>
    private static IRenderedComponent<ResourceHistoryChart> Render(BunitContext testContext, ResourceHistoryChartKind kind, IReadOnlyList<ResourceUsagePointViewData> history)
    {
        return testContext.Render<ResourceHistoryChart>(parameters => parameters.Add(chart => chart.Kind, kind)
                                                                                .Add(chart => chart.History, history));
    }

    /// <summary>
    /// Read the path data of a path element
    /// </summary>
    /// <param name="path">Path element</param>
    /// <returns>Path data</returns>
    private static string ReadPath(IElement path)
    {
        return (path.GetAttribute("d") ?? string.Empty).Trim();
    }

    /// <summary>
    /// Read every coordinate pair of path data
    /// </summary>
    /// <param name="path">Path data</param>
    /// <returns>Coordinates</returns>
    private static List<(double X, double Y)> ReadCoordinates(string path)
    {
        return [
                   .. CreateCoordinatePattern().Matches(path)
                                               .Select(match => (X: double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
                                                                 Y: double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture)))
               ];
    }

    #endregion // Static methods
}