using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Components.Pages;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Render tests for the list of <see cref="RuntimeContainers"/>
/// </summary>
[TestClass]
public class RuntimeContainersRenderTests
{
    #region Constants

    /// <summary>
    /// Selector of the Vulnerabilities cell
    /// </summary>
    private const string VulnerabilitiesCell = "td.runtime-containers-table__vulnerabilities";

    /// <summary>
    /// Selector of the details part of the rescan control
    /// </summary>
    private const string DetailsPart = "div.vulnerability-rescan-control__details";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Column heads in order
    /// </summary>
    private static readonly string[] _columnHeads = ["Container", "Instance", "CPU", "Memory", "Network", "Update", "Vulnerabilities"];

    /// <summary>
    /// Class suffixes of the resource columns
    /// </summary>
    private static readonly string[] _resourceColumns = ["cpu", "memory", "network"];

    /// <summary>
    /// Lines of the details part in their expected order
    /// </summary>
    private static readonly string[] _detailLines = [">High<", "3 active · 3 high", "Checked 2026-11-23 21:27 UTC", "Base images affected", "4 active finding(s) across 1 base image"];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify the page shows one header with its action and the inventory panel with the meta text and no old header parts
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task RuntimeContainersRenderShowsHeaderWithActionAndInventoryPanel()
    {
        var instanceId = Guid.NewGuid();
        var testContext = CreateContext([CreateContainer(instanceId, "web"), CreateContainer(instanceId, "db")]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();

            Assert.AreEqual("Runtime Containers", page.Find("h1.dug-page-header__title").TextContent.Trim(), "The header must carry the page title");
            Assert.AreEqual("Active containers with their images, update state, vulnerabilities and live resource usage.", page.Find("p.dug-page-header__description").TextContent.Trim(), "The header must carry the description");
            Assert.AreEqual("Check image updates", page.Find("div.dug-page-header__actions button").TextContent.Trim(), "The action must stand in the header");
            Assert.AreEqual("Container inventory", page.Find("h2.dug-panel__title").TextContent.Trim(), "The list must sit in the inventory panel");
            Assert.AreEqual("2 containers on 1 Docker instance", page.Find("span.dug-panel__meta").TextContent.Trim(), "The panel must show the inventory meta text");
            Assert.IsEmpty(page.FindAll(".page-eyebrow"), "The eyebrow label must be gone");
            Assert.IsEmpty(page.FindAll(".section-description"), "The section description must be gone");
        }
    }

    /// <summary>
    /// Verify the table has the seven column heads in order and no Update State head
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task RuntimeContainersRenderShowsSevenColumnHeadsInOrder()
    {
        var testContext = CreateContext([CreateContainer(Guid.NewGuid(), "web")]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var heads = page.FindAll("th").Select(head => head.TextContent.Trim()).ToList();

            Assert.AreSequenceEqual(_columnHeads, heads, "The heads must be the seven columns in order");
            Assert.DoesNotContain("Update State", page.Markup, "The Update State head must no longer exist");
        }
    }

    /// <summary>
    /// Verify the Container cell shows the name link, the tag with the resolved version and the own image link
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task RuntimeContainersRenderContainerCellWithAliasAndOwnImageShowsOwnImageLink()
    {
        var instanceId = Guid.NewGuid();
        var imageId = Guid.NewGuid();
        var container = CreateContainer(instanceId, "web");

        container.ContainerId = "abc123";
        container.CurrentTag = "16";
        container.ResolvedVersionTag = "16.3";
        container.LinkedObservedImageId = imageId;
        container.LinkedObservedImageName = "my/web";

        var testContext = CreateContext([container]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var cell = page.Find("td.runtime-containers-table__container");
            var nameLink = cell.QuerySelector($"a[href='/runtime-containers/{instanceId}/abc123']");
            var imageLink = cell.QuerySelector($"a[href='/observed-images/{imageId}']");

            Assert.IsNotNull(nameLink, "The name must link to the detail route");
            Assert.AreEqual("web", nameLink.TextContent.Trim(), "The link text must be the container name");
            Assert.IsNotNull(imageLink, "An own image must be linked");
            Assert.AreEqual("Own image · my/web", imageLink.TextContent.Trim(), "The own image line must read 'Own image · {name}'");
            Assert.Contains("16 (16.3)", cell.TextContent, "The tag must show the resolved version in parentheses");
        }
    }

    /// <summary>
    /// Verify a container without an own image shows only name and tag: no own image line, no snapshot time, no icon link
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task RuntimeContainersRenderContainerCellWithoutOwnImageShowsNameAndTagOnly()
    {
        var container = CreateContainer(Guid.NewGuid(), "web");

        container.CurrentTag = "16";
        container.RecordedAtUtc = new DateTimeOffset(2026, 11, 23, 21, 27, 0, TimeSpan.Zero);

        var testContext = CreateContext([container]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var cell = page.Find("td.runtime-containers-table__container");

            Assert.DoesNotContain("Own image", cell.TextContent, "Without an own image there must be no own image line");
            Assert.DoesNotContain("2026-11-23", cell.TextContent, "The snapshot time must no longer be shown");
            Assert.IsEmpty(cell.QuerySelectorAll("a[href^='/observed-images/']"), "There must be no link to an observed image");
            Assert.IsEmpty(cell.QuerySelectorAll("svg"), "There must be no icon link");

            var tags = cell.QuerySelectorAll("span.table-secondary");

            Assert.HasCount(1, tags, "The cell must hold exactly one tag element");
            Assert.AreEqual("16", tags[0].TextContent, "The tag must be shown exactly");
        }
    }

    /// <summary>
    /// Verify the update state chip carries the tone of the shared mapping
    /// </summary>
    /// <param name="state">Update state</param>
    /// <param name="tone">Expected tone CSS name</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("Update available", "warning")]
    [DataRow("Up to date", "success")]
    [DataRow("Manual review required", "info")]
    [DataRow("Failed", "danger")]
    [DataRow("No tag data", "neutral")]
    [DataRow("Not evaluated", "neutral")]
    [DataRow("Unsupported", "neutral")]
    public async Task RuntimeContainersRenderUpdateCellShowsStateChipInItsTone(string state, string tone)
    {
        var container = CreateContainer(Guid.NewGuid(), "web");

        container.UpdateState = state;

        var testContext = CreateContext([container]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var chip = page.Find("td.runtime-containers-table__update span.dug-chip");

            Assert.AreEqual(state, chip.TextContent.Trim(), "The chip must show the update state");
            Assert.IsTrue(chip.ClassList.Contains($"dug-chip--{tone}"), $"The state '{state}' must be shown in the {tone} tone");
        }
    }

    /// <summary>
    /// Verify the available version shows whatever the state, and only when one is known
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task RuntimeContainersRenderUpdateCellShowsAvailableVersionOnlyWhenKnown()
    {
        var known = CreateContainer(Guid.NewGuid(), "known");
        var unknown = CreateContainer(Guid.NewGuid(), "unknown");

        known.UpdateState = "Failed";
        known.AvailableUpdateVersionTag = "17.1";
        unknown.AvailableUpdateVersionTag = null;

        var testContext = CreateContext([known, unknown]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var cells = page.FindAll("td.runtime-containers-table__update");

            Assert.AreEqual("17.1", cells[0].QuerySelector("span.runtime-containers-table__version")?.TextContent.Trim(), "A known version must be shown below the chip");
            Assert.IsNull(cells[1].QuerySelector("span.runtime-containers-table__version"), "Without a known version nothing must be shown");
        }
    }

    /// <summary>
    /// Verify pinned containers carry the Pinned marker between the status chip and the version, and others none
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC14")]
    public async Task RuntimeContainersRenderShowsPinnedMarkerForPinnedContainersOnly()
    {
        var pinned = CreateContainer(Guid.NewGuid(), "pinned");
        var unpinned = CreateContainer(Guid.NewGuid(), "unpinned");

        pinned.IsPinned = true;
        pinned.AvailableUpdateVersionTag = "17.1";

        var testContext = CreateContext([pinned, unpinned]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var cells = page.FindAll("td.runtime-containers-table__update");
            var parts = cells[0].Children.Select(element => element.TextContent.Trim()).ToList();

            Assert.AreSequenceEqual(["Up to date", "Pinned", "17.1"], parts, "The marker must follow the status chip");
            Assert.Contains("dug-chip--info", cells[0].Children[1].ClassName ?? string.Empty, "The marker must be a chip in the info tone");
            Assert.DoesNotContain("Pinned", cells[1].TextContent, "A container without a pin must have no marker");
        }
    }

    /// <summary>
    /// Verify findings show the highest severity chip and the count line, without the old chips
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task RuntimeContainersRenderFindingsShowHighestSeverityChipAndCountLine()
    {
        var container = CreateContainer(Guid.NewGuid(), "web");

        SetFindings(container, "Findings detected", 1, 2, 0, 0, 0);

        var testContext = CreateContext([container]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var cell = page.Find(VulnerabilitiesCell);
            var chips = cell.QuerySelectorAll("span.dug-chip").ToList();

            Assert.HasCount(1, chips, "Findings with the status Findings detected must show one chip");
            Assert.AreEqual("Critical", chips[0].TextContent.Trim(), "The chip must name the highest severity");
            Assert.IsTrue(chips[0].ClassList.Contains("dug-chip--critical"), "The chip must be in the severity's tone");
            Assert.Contains("3 active · 1 critical, 2 high", cell.TextContent, "The count line must list the breakdown");
            Assert.DoesNotContain("Runtime vulnerabilities", page.Markup, "The Runtime vulnerabilities chip must be gone");
            Assert.IsEmpty(page.FindAll(".mud-chip"), "The compact severity chips must be gone");
        }
    }

    /// <summary>
    /// Verify findings of unknown severity only show an Unknown chip in the low tone
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task RuntimeContainersRenderUnknownSeverityFindingsShowUnknownChipInLowTone()
    {
        var container = CreateContainer(Guid.NewGuid(), "web");

        SetFindings(container, "Findings detected", 0, 0, 0, 0, 4);

        var testContext = CreateContext([container]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var cell = page.Find(VulnerabilitiesCell);
            var chip = cell.QuerySelector("span.dug-chip");

            Assert.IsNotNull(chip, "A chip must be shown");
            Assert.AreEqual("Unknown", chip.TextContent.Trim(), "The chip must read Unknown");
            Assert.IsTrue(chip.ClassList.Contains("dug-chip--low"), "The chip must be in the low tone");
            Assert.Contains("4 active · 4 unknown", cell.TextContent, "The count line must list the unknown findings");
        }
    }

    /// <summary>
    /// Verify a failed check with earlier findings shows the status chip beside the severity chip
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task RuntimeContainersRenderFailedCheckWithFindingsShowsStatusChipBesideSeverity()
    {
        var container = CreateContainer(Guid.NewGuid(), "web");

        SetFindings(container, "Failed", 0, 2, 0, 0, 0);

        var testContext = CreateContext([container]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var cell = page.Find(VulnerabilitiesCell);
            var chips = cell.QuerySelectorAll("span.dug-chip").ToList();

            Assert.HasCount(2, chips, "The severity chip and the status chip must both be shown");
            Assert.AreEqual("High", chips[0].TextContent.Trim(), "The severity chip must come first");
            Assert.AreEqual("Failed", chips[1].TextContent.Trim(), "The status chip must stand beside it");
            Assert.IsTrue(chips[1].ClassList.Contains("dug-chip--danger"), "The failed status must be in the danger tone");
            Assert.Contains("2 active · 2 high", cell.TextContent, "The count line must still be shown");
        }
    }

    /// <summary>
    /// Verify without active findings the status chip shows in its tone and no count line follows
    /// </summary>
    /// <param name="status">Vulnerability status</param>
    /// <param name="tone">Expected tone CSS name</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow("No findings", "success")]
    [DataRow("Failed", "danger")]
    [DataRow("Not scanned", "neutral")]
    [DataRow("Not configured", "neutral")]
    [DataRow("Unsupported", "neutral")]
    [DataRow("Unavailable", "neutral")]
    [DataRow("Findings detected", "low")]
    public async Task RuntimeContainersRenderWithoutFindingsShowsStatusChipInItsTone(string status, string tone)
    {
        var container = CreateContainer(Guid.NewGuid(), "web");

        container.VulnerabilityStatus = status;

        var testContext = CreateContext([container]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var cell = page.Find(VulnerabilitiesCell);
            var chips = cell.QuerySelectorAll("span.dug-chip").ToList();

            Assert.HasCount(1, chips, "Without findings only the status chip must be shown");
            Assert.AreEqual(status, chips[0].TextContent.Trim(), "The chip must show the status");
            Assert.IsTrue(chips[0].ClassList.Contains($"dug-chip--{tone}"), $"The status '{status}' must be shown in the {tone} tone");
            Assert.DoesNotContain(" active", cell.TextContent, "Without findings there must be no count line");
        }
    }

    /// <summary>
    /// Verify the lines of the Vulnerabilities cell come in the specified order and the button stays outside the details part
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task RuntimeContainersRenderVulnerabilityCellOrdersItsLines()
    {
        var container = CreateContainer(Guid.NewGuid(), "web");

        SetFindings(container, "Findings detected", 0, 3, 0, 0, 0);
        container.VulnerabilityCheckedAtUtc = new DateTimeOffset(2026, 11, 23, 21, 27, 0, TimeSpan.Zero);
        container.ActiveBaseImageVulnerabilityFindingCount = 4;
        container.BaseImageVulnerabilitySummary = "4 active finding(s) across 1 base image";

        var testContext = CreateContext([container]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var cell = page.Find(VulnerabilitiesCell);
            var details = cell.QuerySelector(DetailsPart);

            Assert.IsNotNull(details, "The left part must be the details part of the split rescan control");
            Assert.IsNull(details.QuerySelector("button"), "The rescan button must be outside the details part");
            Assert.IsNotNull(cell.QuerySelector("button[aria-label='Rescan vulnerabilities']"), "The rescan button must stay in the cell");

            var markup = details.InnerHtml;
            var positions = _detailLines.Select(text => markup.IndexOf(text, StringComparison.Ordinal))
                                        .ToList();

            Assert.DoesNotContain(-1, positions, "Every line must be inside the details part");
            Assert.AreSequenceEqual(positions.Order().ToList(), positions, "The lines must come in the order chip, count, check time, base image chip, base image summary");
        }
    }

    /// <summary>
    /// Verify the base image warning shows only when base images have active findings
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task RuntimeContainersRenderBaseImageWarningOnlyWithAffectedBaseImages()
    {
        var affected = CreateContainer(Guid.NewGuid(), "affected");
        var clean = CreateContainer(Guid.NewGuid(), "clean");

        affected.ActiveBaseImageVulnerabilityFindingCount = 1;
        affected.BaseImageVulnerabilitySummary = "1 active finding(s) across 1 base image";
        clean.BaseImageVulnerabilitySummary = "must not be shown";

        var testContext = CreateContext([affected, clean]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var cells = page.FindAll(VulnerabilitiesCell);
            var affectedDetails = cells[0].QuerySelector(DetailsPart);
            var cleanDetails = cells[1].QuerySelector(DetailsPart);

            Assert.IsNotNull(affectedDetails, "The affected row must use the split layout");
            Assert.IsNotNull(cleanDetails, "The clean row must use the split layout");
            Assert.Contains("Base images affected", affectedDetails.TextContent, "The warning must show in the details part");
            Assert.Contains("1 active finding(s) across 1 base image", affectedDetails.TextContent, "The base image summary must show");
            Assert.DoesNotContain("Base images affected", cleanDetails.TextContent, "Without affected base images there must be no warning");
            Assert.DoesNotContain("must not be shown", cells[1].TextContent, "Without affected base images there must be no summary");
        }
    }

    /// <summary>
    /// Verify an image that was never scanned shows Never scanned in the details part
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task RuntimeContainersRenderNeverScannedImageShowsNeverScanned()
    {
        var container = CreateContainer(Guid.NewGuid(), "web");

        container.VulnerabilityCheckedAtUtc = null;

        var testContext = CreateContext([container]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var details = page.Find($"{VulnerabilitiesCell} {DetailsPart}");

            Assert.Contains("Never scanned", details.TextContent, "An image never checked must show Never scanned");
        }
    }

    /// <summary>
    /// Verify the resource cells show n/a without a current usage and no sparkline
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task RuntimeContainersRenderResourceCellsShowNotAvailableWithoutUsage()
    {
        var container = CreateContainer(Guid.NewGuid(), "web");

        container.CurrentResourceUsage = null;

        var testContext = CreateContext([container]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();

            foreach (var column in _resourceColumns)
            {
                var cell = page.Find($"td.runtime-containers-table__{column}");

                Assert.AreEqual("n/a", cell.TextContent.Trim(), $"The {column} cell must show n/a");
                Assert.IsEmpty(cell.QuerySelectorAll("svg"), $"The {column} cell must show no sparkline");
            }
        }
    }

    /// <summary>
    /// Verify a sparkline needs two samples and the network cell draws two lines
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task RuntimeContainersRenderSparklinesNeedTwoSamples()
    {
        var single = CreateContainer(Guid.NewGuid(), "single");
        var pair = CreateContainer(Guid.NewGuid(), "double");

        single.ResourceUsageHistory = [CreateUsage(0)];
        pair.ResourceUsageHistory = [CreateUsage(0), CreateUsage(1)];

        var testContext = CreateContext([single, pair]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var rows = page.FindAll("tbody tr");

            foreach (var column in _resourceColumns)
            {
                Assert.IsEmpty(rows[0].QuerySelectorAll($"td.runtime-containers-table__{column} svg"), $"One sample must not draw a {column} sparkline");
            }

            Assert.HasCount(1, rows[1].QuerySelectorAll("td.runtime-containers-table__cpu svg path"), "Two samples must draw one CPU line");
            Assert.HasCount(1, rows[1].QuerySelectorAll("td.runtime-containers-table__memory svg path"), "Two samples must draw one memory line");
            Assert.HasCount(2, rows[1].QuerySelectorAll("td.runtime-containers-table__network svg path"), "Two samples must draw a received and a sent line");
        }
    }

    /// <summary>
    /// Verify the network value is a single element so that it can stay on one line
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task RuntimeContainersRenderNetworkValueIsOneElement()
    {
        var container = CreateContainer(Guid.NewGuid(), "web");
        var usage = container.CurrentResourceUsage!;
        var expected = $"{ResourceUsageFormatter.FormatBytesPerSecond(usage.NetworkRxBytesPerSecond)} ↓ / {ResourceUsageFormatter.FormatBytesPerSecond(usage.NetworkTxBytesPerSecond)} ↑";
        var testContext = CreateContext([container]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var cell = page.Find("td.runtime-containers-table__network");
            var valueElements = cell.QuerySelectorAll("*").Where(element => element.ChildElementCount == 0 && element.TextContent.Trim() == expected).ToList();

            Assert.HasCount(1, valueElements, "The whole network value must be the text of one element");
        }
    }

    /// <summary>
    /// Verify the table switches to cards below 960 px, which is the small-screen breakpoint of MudBlazor, and every cell carries its label
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task RuntimeContainersRenderTableSwitchesToCardsBelow960Px()
    {
        var testContext = CreateContext([CreateContainer(Guid.NewGuid(), "web")]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var cells = page.FindAll("tbody td");
            var labels = cells.Select(cell => cell.GetAttribute("data-label")).ToList();

            Assert.IsNotEmpty(page.FindAll(".mud-sm-table"), "The table must use the small-screen card breakpoint (class mud-sm-table)");
            Assert.IsEmpty(page.FindAll(".mud-md-table"), "The table must not use the medium breakpoint");
            Assert.AreSequenceEqual(_columnHeads, labels, "Every cell must carry the label of its head");
        }
    }

    /// <summary>
    /// Verify a whitespace-only resolved version is not shown in parentheses
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task RuntimeContainersRenderWhitespaceResolvedVersionShowsTagOnly()
    {
        var container = CreateContainer(Guid.NewGuid(), "web");

        container.CurrentTag = "16";
        container.ResolvedVersionTag = "   ";

        var testContext = CreateContext([container]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();

            Assert.DoesNotContain("(", page.Find("td.runtime-containers-table__container").TextContent, "A blank resolved version must not be shown in parentheses");
        }
    }

    /// <summary>
    /// Verify an own image without a name falls back to the generic link text
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task RuntimeContainersRenderOwnImageWithoutNameShowsFallbackText()
    {
        var container = CreateContainer(Guid.NewGuid(), "web");

        container.LinkedObservedImageId = Guid.NewGuid();
        container.LinkedObservedImageName = null;

        var testContext = CreateContext([container]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var imageLink = page.Find("td.runtime-containers-table__container a[href^='/observed-images/']");

            Assert.AreEqual("Own image · linked image", imageLink.TextContent.Trim(), "An own image without a name must read 'Own image · linked image'");
        }
    }

    /// <summary>
    /// Verify an empty list shows the empty state and neither the inventory panel nor the skeleton
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task RuntimeContainersRenderEmptyListShowsEmptyState()
    {
        var testContext = CreateContext([]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();

            Assert.AreEqual("No runtime containers have been observed yet.", page.Find(".empty-state-panel").TextContent.Trim(), "The empty state text must be shown");
            Assert.IsEmpty(page.FindAll("h2.dug-panel__title"), "The inventory panel must not be shown for an empty list");
            Assert.IsEmpty(page.FindAll("table"), "The table must not be shown for an empty list");
            Assert.IsEmpty(page.FindAll(".mud-skeleton"), "The skeleton must not be shown for a loaded list");
        }
    }

    /// <summary>
    /// Verify a pending load shows the table skeleton with its title placeholder and neither table nor empty state
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task RuntimeContainersRenderLoadingShowsTableSkeletonWithTitle()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();
            var pending = new TaskCompletionSource<IReadOnlyList<RuntimeContainerListItemData>>();

            viewService.GetRuntimeContainersAsync(Arg.Any<CancellationToken>())
                       .Returns(pending.Task);

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(Substitute.For<IRuntimeContainerScanOrchestrator>());
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton<ILogger<RuntimeContainers>>(new TestLogger<RuntimeContainers>());

            var page = testContext.Render<RuntimeContainers>();

            Assert.IsNotEmpty(page.FindAll(".dug-panel__header .mud-skeleton"), "The skeleton must show a title placeholder");
            Assert.IsNotEmpty(page.FindAll(".dug-panel__body .mud-skeleton"), "The skeleton must show row placeholders");
            Assert.IsEmpty(page.FindAll("table"), "The table must not be shown while loading");
            Assert.IsEmpty(page.FindAll(".empty-state-panel"), "The empty state must not be shown while loading");

            pending.SetResult([]);
            await page.WaitForAssertionAsync(() => Assert.IsEmpty(page.FindAll(".mud-skeleton"), "The skeleton must disappear after the load"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify externally supplied texts are rendered as text, not as markup
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task RuntimeContainersRenderEncodesExternalTexts()
    {
        var container = CreateContainer(Guid.NewGuid(), "<b>evil</b>");

        container.DockerInstanceName = "<i>host</i>";
        container.LinkedObservedImageId = Guid.NewGuid();
        container.LinkedObservedImageName = "<u>img</u>";

        var testContext = CreateContext([container]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();

            Assert.IsEmpty(page.FindAll("td b, td i, td u"), "External texts must not create elements");
            Assert.Contains("<b>evil</b>", page.Find("td.runtime-containers-table__container a.table-link").TextContent, "The container name must be shown as text");
            Assert.Contains("<i>host</i>", page.Find("td.runtime-containers-table__instance").TextContent, "The instance name must be shown as text");
            Assert.Contains("<u>img</u>", page.Find("td.runtime-containers-table__container a[href^='/observed-images/']").TextContent, "The own image name must be shown as text");
        }
    }

    /// <summary>
    /// Verify every row renders its vulnerability cell with the shared component and the values of the row
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task RuntimeContainersRenderVulnerabilityCellUsesSharedComponent()
    {
        var first = CreateContainer(Guid.NewGuid(), "first");
        var second = CreateContainer(Guid.NewGuid(), "second");

        SetFindings(first, "Failed", 0, 2, 0, 0, 0);
        first.ActiveBaseImageVulnerabilityFindingCount = 3;
        first.BaseImageVulnerabilitySummary = "3 active finding(s) across 1 base image";

        var testContext = CreateContext([first, second]);

        await using (testContext)
        {
            var page = testContext.Render<RuntimeContainers>();
            var cells = page.FindComponents<VulnerabilityListCell>();

            Assert.HasCount(2, cells, "Every row must render the shared vulnerability cell");
            Assert.AreEqual(first.ImageVersionId, cells[0].Instance.ImageVersionId, "The cell must rescan the image version of its row");
            Assert.AreEqual("Failed", cells[0].Instance.Status, "The cell must receive the status of its row");
            Assert.AreEqual(2, cells[0].Instance.SeveritySummary?.HighCount, "The cell must receive the severity summary of its row");
            Assert.AreEqual(first.VulnerabilityCheckedAtUtc, cells[0].Instance.CheckedAtUtc, "The cell must receive the check time of its row");
            Assert.AreEqual(3, cells[0].Instance.ActiveBaseImageFindingCount, "The cell must receive the base image finding count of its row");
            Assert.AreEqual(first.BaseImageVulnerabilitySummary, cells[0].Instance.BaseImageSummary, "The cell must receive the base image summary of its row");
            Assert.AreEqual(second.ImageVersionId, cells[1].Instance.ImageVersionId, "The second row must pass its own image version");
            Assert.IsNotEmpty(page.FindAll(".dug-vulnerability-cell__chips"), "The cell must use the shared chip class");
            Assert.IsEmpty(page.FindAll(".runtime-containers-table__chips"), "The old inline chip class must be gone");
        }
    }

    #endregion // Methods

    #region Helper methods

    /// <summary>
    /// Create a test context with the page's services and a list the view service returns
    /// </summary>
    /// <param name="containers">Listed containers</param>
    /// <returns>Test context</returns>
    private static BunitContext CreateContext(IReadOnlyList<RuntimeContainerListItemData> containers)
    {
        var testContext = BlazorTestContextFactory.Create();
        var viewService = Substitute.For<IApplicationViewService>();

        viewService.GetRuntimeContainersAsync(Arg.Any<CancellationToken>())
                   .Returns(containers);

        testContext.Services.AddSingleton(viewService);
        testContext.Services.AddSingleton(Substitute.For<IRuntimeContainerScanOrchestrator>());
        testContext.Services.AddSingleton(new DashboardRefreshState());
        testContext.Services.AddSingleton<ILogger<RuntimeContainers>>(new TestLogger<RuntimeContainers>());

        return testContext;
    }

    /// <summary>
    /// Create a container with a status without findings and a current resource usage
    /// </summary>
    /// <param name="instanceId">Docker instance identifier</param>
    /// <param name="name">Container name</param>
    /// <returns>Container</returns>
    private static RuntimeContainerListItemData CreateContainer(Guid instanceId, string name)
    {
        return new RuntimeContainerListItemData
               {
                   DockerInstanceId = instanceId,
                   ContainerId = $"id-{name}",
                   ContainerName = name,
                   DockerInstanceName = "Production",
                   ImageVersionId = Guid.NewGuid(),
                   CurrentTag = "latest",
                   UpdateState = "Up to date",
                   VulnerabilityStatus = "No findings",
                   VulnerabilityCheckedAtUtc = new DateTimeOffset(2026, 11, 23, 21, 27, 0, TimeSpan.Zero),
                   CurrentResourceUsage = CreateUsage(0),
               };
    }

    /// <summary>
    /// Set a vulnerability status and the active finding counts of a container
    /// </summary>
    /// <param name="container">Container</param>
    /// <param name="status">Vulnerability status</param>
    /// <param name="critical">Critical count</param>
    /// <param name="high">High count</param>
    /// <param name="medium">Medium count</param>
    /// <param name="low">Low count</param>
    /// <param name="other">Unknown count</param>
    private static void SetFindings(RuntimeContainerListItemData container, string status, int critical, int high, int medium, int low, int other)
    {
        var summary = new VulnerabilitySeveritySummaryViewData
                      {
                          CriticalCount = critical,
                          HighCount = high,
                          MediumCount = medium,
                          LowCount = low,
                          OtherCount = other,
                      };

        container.VulnerabilityStatus = status;
        container.VulnerabilitySeveritySummary = summary;
        container.ActiveVulnerabilityFindingCount = summary.TotalCount;
    }

    /// <summary>
    /// Create a resource usage sample
    /// </summary>
    /// <param name="minutes">Minutes after the base time</param>
    /// <returns>Sample</returns>
    private static ResourceUsagePointViewData CreateUsage(int minutes)
    {
        return new ResourceUsagePointViewData
               {
                   CpuPercent = 12.5m + minutes,
                   MemoryUsageBytes = 1048576L * (100 + minutes),
                   MemoryLimitBytes = 1048576L * 512,
                   NetworkRxBytesPerSecond = 2048m + minutes,
                   NetworkTxBytesPerSecond = 1024m + minutes,
                   RecordedAtUtc = new DateTimeOffset(2026, 11, 23, 21, 0, 0, TimeSpan.Zero).AddMinutes(minutes),
               };
    }

    #endregion // Helper methods
}