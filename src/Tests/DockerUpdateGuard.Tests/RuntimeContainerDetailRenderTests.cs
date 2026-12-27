using System.Security.Claims;
using System.Text.RegularExpressions;

using AngleSharp.Dom;

using Bunit;

using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images.Enums;
using DockerUpdateGuard.Portainer.Data;
using DockerUpdateGuard.Portainer.Interfaces;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using RuntimeContainerDetailPage = DockerUpdateGuard.Components.Pages.RuntimeContainerDetail;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Rendering tests for <see cref="RuntimeContainerDetailPage"/>
/// </summary>
[TestClass]
public class RuntimeContainerDetailRenderTests
{
    #region Constants

    /// <summary>
    /// Container identifier used by the tests
    /// </summary>
    private const string ContainerId = "abc123";

    /// <summary>
    /// Digest of the runtime image
    /// </summary>
    private const string FullDigest = "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Time the detail was observed
    /// </summary>
    private static readonly DateTimeOffset _observedAtUtc = new(2026, 11, 23, 21, 27, 0, TimeSpan.Zero);

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify the usage panel shows the current values and a chart with a range line per cell
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task RuntimeContainerDetailUsageCellsShowValuesAndCharts()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.CurrentResourceUsage = CreateUsagePoint(0);
            detail.ResourceUsageHistory = [CreateUsagePoint(1), CreateUsagePoint(0)];

            var component = Render(testContext, detail);
            var panel = FindPanel(component, "Resource usage");
            var cells = panel.QuerySelectorAll(".dug-usage > *").ToList();
            var expected = new[]
                           {
                               ("CPU", "12.5 %", "CPU history, last 24 hours"),
                               ("Memory", "256.0 MB / 1.0 GB", "Memory history, last 24 hours"),
                               ("Network", "1.0 KB/s ↓ / 512.0 B/s ↑", "Network history, last 24 hours")
                           };

            Assert.AreEqual("Current value and the last 24 hours", panel.QuerySelector(".dug-panel__meta")?.TextContent.Trim(), "The panel must carry its meta text");
            Assert.HasCount(3, cells, "The panel must show three usage cells");

            for (var index = 0; index < expected.Length; index++)
            {
                var (label, value, chartLabel) = expected[index];

                var text = Normalize(cells[index].TextContent);

                Assert.StartsWith(label, text, $"The {label} cell must start with its label");
                Assert.Contains(value, text, $"The {label} cell must show the current value");
                Assert.AreEqual(chartLabel, cells[index].QuerySelector("svg[role='img']")?.GetAttribute("aria-label"), $"The {label} cell must show its chart as a labelled image");
                Assert.IsNotNull(cells[index].QuerySelector(".dug-history-chart__range"), $"The {label} cell must show its range line");
            }

            Assert.DoesNotContain("No resource history is currently stored for this container.", component.Markup, "The empty-state text must stay hidden with samples");
            Assert.DoesNotContain("dug-chart\"", component.Markup, "The old chart wrapper must be gone");
        }
    }

    /// <summary>
    /// Verify the usage panel without samples shows the current values or n/a, no chart and the empty text
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task RuntimeContainerDetailUsageWithoutSamplesShowsNoChartAndEmptyText()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = Render(testContext, CreateDetail());
            var panel = FindPanel(component, "Resource usage");
            var cells = panel.QuerySelectorAll(".dug-usage > *").ToList();

            Assert.HasCount(3, cells, "The panel must still show its three cells");
            Assert.IsTrue(cells.All(cell => Normalize(cell.TextContent).Contains("n/a", StringComparison.Ordinal)), "Every cell must show n/a without a current sample");
            Assert.IsEmpty(panel.QuerySelectorAll("svg"), "No chart must render without samples");
            Assert.IsEmpty(panel.QuerySelectorAll(".dug-history-chart__range"), "No range line must render without samples");
            Assert.Contains("No resource history is currently stored for this container.", panel.TextContent, "The panel must show the empty-state text");
        }
    }

    /// <summary>
    /// Verify the header shows the breadcrumb, the status chips and the line with the instance link
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task RuntimeContainerDetailHeaderShowsBreadcrumbChipsAndInstanceLink()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.UpdateStatus = "Update available";
            detail.AvailableUpdateVersionTag = "v3.2.0";

            var component = Render(testContext, detail);
            var breadcrumb = component.Find(".dug-page-header__breadcrumb");
            var chips = component.FindAll(".dug-page-header__title-row .dug-chip").ToList();
            var description = component.Find("p.dug-page-header__description");
            var instanceLink = description.QuerySelector("a");
            var breadcrumbLink = breadcrumb.QuerySelector("a");

            Assert.AreEqual("api", component.Find("h1").TextContent.Trim(), "The title must be the container name");
            Assert.AreEqual("Runtime Containers", breadcrumbLink?.TextContent.Trim(), "The breadcrumb must start with the list link");
            Assert.AreEqual("/runtime-containers", breadcrumbLink?.GetAttribute("href"), "The breadcrumb link must point to the list");
            Assert.Contains("api", Normalize(breadcrumb.TextContent), "The breadcrumb must end with the container name");
            Assert.HasCount(2, chips, "The title row must show the runtime status and the update chip");
            Assert.AreEqual("Running", chips[0].TextContent.Trim(), "The first chip must show the runtime status");
            Assert.Contains("dug-chip--info", chips[0].ClassName ?? string.Empty, "A running container must have the info tone");
            Assert.AreEqual("Update available · v3.2.0", chips[1].TextContent.Trim(), "The second chip must show the update state and the available version");
            Assert.Contains("dug-chip--warning", chips[1].ClassName ?? string.Empty, "An available update must have the warning tone");
            Assert.AreEqual("Production · observed 2026-11-23 21:27 UTC", Normalize(description.TextContent), "The description must show the instance and the observation time");
            Assert.AreEqual($"/docker-instances/{detail.DockerInstanceId}", instanceLink?.GetAttribute("href"), "The instance name must link to its page");
            Assert.AreEqual("Production", instanceLink?.TextContent.Trim(), "The link must carry the instance name");
        }
    }

    /// <summary>
    /// Verify the header shows the update state alone without an available version and neutral chips for states without a tone
    /// </summary>
    /// <param name="runtimeStatus">Runtime status</param>
    /// <param name="updateStatus">Update state</param>
    /// <param name="runtimeTone">Expected tone of the runtime chip</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("Exited", "Not evaluated", "neutral")]
    [DataRow("Running", "Unsupported", "info")]
    public async Task RuntimeContainerDetailHeaderWithoutVersionShowsStateOnly(string runtimeStatus, string updateStatus, string runtimeTone)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.RuntimeStatus = runtimeStatus;
            detail.UpdateStatus = updateStatus;

            var component = Render(testContext, detail);
            var chips = component.FindAll(".dug-page-header__title-row .dug-chip").ToList();

            Assert.HasCount(2, chips, "The title row must show two chips");
            Assert.AreEqual(runtimeStatus, chips[0].TextContent.Trim(), "The first chip must show the runtime status");
            Assert.Contains($"dug-chip--{runtimeTone}", chips[0].ClassName ?? string.Empty, "The runtime chip must take its tone from the shared mapping");
            Assert.AreEqual(updateStatus, chips[1].TextContent.Trim(), "The update chip must show the state alone");
            Assert.Contains("dug-chip--neutral", chips[1].ClassName ?? string.Empty, "A state without a tone must show a neutral chip");
        }
    }

    /// <summary>
    /// Verify the details panel lists its seven entries in order with today's contents
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task RuntimeContainerDetailDetailsPanelListsEntriesInOrder()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var observedImageId = Guid.NewGuid();
            var detail = CreateDetail();

            detail.ImageReference = $"ghcr.io/acme/api:latest@{FullDigest}";
            detail.CurrentTag = "latest";
            detail.ResolvedVersionTag = "1.0.5";
            detail.ComposeProject = "shop";
            detail.ServiceName = "web";
            detail.LinkedObservedImageId = observedImageId;
            detail.LinkedObservedImageName = "acme/api-own";
            detail.UpdateStatus = "Update available";
            detail.AvailableUpdateVersionTag = "v3.2.0";
            detail.UpdateMessage = "A newer tag exists";
            detail.BaseRuntimeAlertSummary = "The base runtime is outdated";
            detail.BaseRuntimeAlertDetails = "Rebuild the own image";
            detail.ActiveBaseImageVulnerabilityFindingCount = 2;
            detail.BaseImageVulnerabilitySummary = "2 base image findings";
            detail.VulnerabilityAssessment = CreateAssessment();

            var component = Render(testContext, detail);
            var entries = GetEntries(component);

            Assert.AreSequenceEqual(["Runtime image", "Compose project and service", "Observed own image", "Update assessment", "Base runtime", "Vulnerabilities", "Base image vulnerabilities"],
                                    entries.Select(entry => entry.Label).ToList(),
                                    "The details panel must list its entries in order");

            var runtimeImage = entries[0].Value;
            var digest = runtimeImage.QuerySelector("[title]");

            Assert.Contains("ghcr.io/acme/api:latest", Normalize(runtimeImage.TextContent), "The runtime image entry must show the image reference");
            Assert.Contains("latest · 1.0.5", Normalize(runtimeImage.TextContent), "An alias tag must show its resolved version");
            Assert.AreEqual(FullDigest, digest?.GetAttribute("title"), "The full digest must be the tooltip");
            Assert.StartsWith("@sha256:", digest?.TextContent.Trim() ?? string.Empty, "The short digest must start with @sha256:");
            Assert.Contains("shop · web", Normalize(entries[1].Value.TextContent), "The compose entry must show the project and the service");
            Assert.AreEqual($"/observed-images/{observedImageId}", entries[2].Value.QuerySelector("a")?.GetAttribute("href"), "The own image must link to its page");
            Assert.Contains("acme/api-own", entries[2].Value.TextContent, "The own image link must carry its name");
            Assert.Contains("Update available · v3.2.0", Normalize(entries[3].Value.TextContent), "The update entry must show the state and the version");
            Assert.Contains("A newer tag exists", entries[3].Value.TextContent, "The update entry must show the update message");

            var baseRuntime = Normalize(entries[4].Value.TextContent);

            Assert.Contains("Runtime warning", baseRuntime, "The base runtime entry must show its chip");
            Assert.Contains("The base runtime is outdated", baseRuntime, "The base runtime entry must show the summary");
            Assert.Contains("Rebuild the own image", baseRuntime, "The base runtime entry must show the details");

            var vulnerabilities = Normalize(entries[5].Value.TextContent);

            Assert.Contains("Findings detected", vulnerabilities, "The vulnerabilities entry must show the assessment status");
            Assert.Contains("Trivy · 6 active", vulnerabilities, "The vulnerabilities entry must show the source and the active count");
            Assert.Contains("Checked 2026-03-14 10:30 UTC", vulnerabilities, "The vulnerabilities entry must show the check time");
            Assert.IsNotNull(FindButton(entries[5].Value, "Rescan"), "The vulnerabilities entry must offer the rescan");
            Assert.Contains("2 base image findings", entries[6].Value.TextContent, "The base image entry must show the summary");
        }
    }

    /// <summary>
    /// Verify the conditional entries are hidden under their conditions
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task RuntimeContainerDetailDetailsPanelHidesConditionalEntries()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = Render(testContext, CreateDetail());
            var entries = GetEntries(component);

            Assert.AreSequenceEqual(["Runtime image", "Observed own image", "Update assessment", "Vulnerabilities"],
                                    entries.Select(entry => entry.Label).ToList(),
                                    "Without a compose label, a base runtime alert and base image findings only four entries must show");
            Assert.Contains("No linked own image", entries[1].Value.TextContent, "An unlinked container must say so");
        }
    }

    /// <summary>
    /// Verify the base runtime entry takes its chip and tone from the link to an own image
    /// </summary>
    /// <param name="linked">Whether the container is linked to an own image</param>
    /// <param name="expectedText">Expected chip text</param>
    /// <param name="expectedTone">Expected tone</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow(true, "Runtime warning", "warning")]
    [DataRow(false, "Runtime hint", "info")]
    public async Task RuntimeContainerDetailBaseRuntimeEntryChipTone(bool linked, string expectedText, string expectedTone)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.BaseRuntimeAlertSummary = "The base runtime is outdated";
            detail.LinkedObservedImageId = linked ? Guid.NewGuid() : null;
            detail.LinkedObservedImageName = linked ? "acme/api-own" : null;

            var component = Render(testContext, detail);
            var chip = GetEntries(component).Single(entry => entry.Label == "Base runtime").Value.QuerySelector(".dug-chip");

            Assert.AreEqual(expectedText, chip?.TextContent.Trim(), "The chip must name the alert kind");
            Assert.Contains($"dug-chip--{expectedTone}", chip?.ClassName ?? string.Empty, "The chip must have the tone of the alert kind");
        }
    }

    /// <summary>
    /// Verify the base image findings chip has the fixed warning tone, not the tone of an empty severity summary
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task RuntimeContainerDetailBaseImageVulnerabilitiesChipHasFixedWarningTone()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.ActiveBaseImageVulnerabilityFindingCount = 3;
            detail.BaseImageVulnerabilitySummary = "3 base image findings";

            var component = Render(testContext, detail);
            var chip = GetEntries(component).Single(entry => entry.Label == "Base image vulnerabilities").Value.QuerySelector(".dug-chip");

            Assert.AreEqual("Findings detected", chip?.TextContent.Trim(), "The chip must say that findings are detected");
            Assert.Contains("dug-chip--warning", chip?.ClassName ?? string.Empty, "The chip must have the fixed warning tone");
        }
    }

    /// <summary>
    /// Verify the assessment sits in the rescan control's leading content, with one check line and the button at its right
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task RuntimeContainerDetailVulnerabilitiesEntryPlacesCardInRescanControlLeadingContent()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.VulnerabilityAssessment = CreateAssessment();

            var component = Render(testContext, detail);
            var entry = GetEntries(component).Single(item => item.Label == "Vulnerabilities").Value;
            var control = entry.QuerySelector(".vulnerability-rescan-control--split");
            var details = control?.QuerySelector(".vulnerability-rescan-control__details");

            Assert.IsNotNull(control, "The entry must use the split layout of the rescan control");
            Assert.Contains("Findings detected", details?.TextContent ?? string.Empty, "The assessment must sit in the control's leading content");
            Assert.IsEmpty(entry.QuerySelectorAll(".summary-card"), "The assessment must have no card frame");
            Assert.IsEmpty(entry.QuerySelectorAll(".summary-label"), "The assessment must have no label");
            Assert.AreEqual(1, Regex.Count(entry.TextContent, "Checked ", RegexOptions.None, TimeSpan.FromSeconds(1)), "The entry must show exactly one check line");
            Assert.DoesNotContain("Never scanned", entry.TextContent, "The entry must not show the never-scanned hint");
            Assert.IsNull(details?.QuerySelector("button[aria-label='Rescan vulnerabilities']"), "The button must stand beside the details, not inside them");
            Assert.AreEqual("Rescan", entry.QuerySelector("button[aria-label='Rescan vulnerabilities']")?.TextContent.Trim(), "The text button must be announced as 'Rescan vulnerabilities'");
        }
    }

    /// <summary>
    /// Verify a never checked image shows no check line and no never-scanned hint but still offers the rescan
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task RuntimeContainerDetailNeverCheckedVulnerabilitiesShowNoCheckLineButRescan()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.VulnerabilityAssessment = new VulnerabilityAssessmentViewData
                                             {
                                                 Status = "Not scanned",
                                                 Source = "Trivy",
                                                 ActiveFindingCount = 0,
                                             };

            var component = Render(testContext, detail);
            var entry = GetEntries(component).Single(item => item.Label == "Vulnerabilities").Value;

            Assert.DoesNotContain("Checked", entry.TextContent, "A never checked image must show no check line");
            Assert.DoesNotContain("Never scanned", entry.TextContent, "The entry must not show the never-scanned hint");
            Assert.IsNotNull(FindButton(entry, "Rescan"), "The rescan must still be offered");
        }
    }

    /// <summary>
    /// Verify the candidates panel without a stored preference shows the none line, the explanation and no clear button
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task RuntimeContainerDetailCandidatesWithoutPreferenceShowNoneLine()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = Render(testContext, CreateDetail());
            var panel = FindPanel(component, "Available tag candidates");
            var lead = Normalize(panel.QuerySelector(".dug-panel__lead")?.TextContent ?? string.Empty);

            Assert.Contains("Pinned target: none.", lead, "The lead must say that no tag is pinned");
            Assert.Contains("Pinning a tag takes effect with the next runtime scan; it does not change or redeploy the container.", lead, "The lead must explain what pinning does");
            Assert.IsNull(FindButton(panel, "Clear pin"), "No clear button must show without a pin");
            Assert.IsNull(FindButton(panel, "Pin current tag"), "The running tag must not be offered when it cannot be pinned");
            Assert.IsEmpty(component.FindAll(".dug-panel__title").Where(title => title.TextContent.Trim() == "Manual tag preference"), "The separate preference section must be gone");
        }
    }

    /// <summary>
    /// Verify the tag candidates table switches to cards below 960 px with MudBlazor's small breakpoint, so it never shows header-less cells between 960 and 1280 px
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task RuntimeContainerDetailCandidatesTableSwitchesToCardsBelow960Px()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.AvailableTagCandidates = [CreateCandidate("2.0.0")];

            var component = Render(testContext, detail);

            DetailPageAssert.AssertSmallCardBreakpoint(component, ".dug-panel__lead ~ .mud-table.section-table");
        }
    }

    /// <summary>
    /// Verify a stored preference shows its line with the save time, the selected chip, the saved button and the clear button in the header
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task RuntimeContainerDetailCandidatesWithPreferenceShowSelectedChipAndClearButton()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.ManualSelectionImage = "docker.io/company/api:2.0.0";
            detail.ManualSelectionAtUtc = new DateTimeOffset(2026, 11, 23, 23, 27, 0, TimeSpan.FromHours(2));
            detail.PinState = ContainerPinState.Applies;
            detail.AvailableTagCandidates = [CreateCandidate("2.0.0", isSelected: true), CreateCandidate("2.1.0")];

            var component = Render(testContext, detail);
            var panel = FindPanel(component, "Available tag candidates");
            var rows = panel.QuerySelectorAll("tbody tr").ToList();
            var selectedChip = rows[0].QuerySelectorAll("[data-label='Tag'] .dug-chip").SingleOrDefault(chip => chip.TextContent.Trim() == "Pinned");

            Assert.Contains("Pinned target: docker.io/company/api:2.0.0, pinned 2026-11-23 21:27 UTC.", Normalize(panel.QuerySelector(".dug-panel__lead")?.TextContent ?? string.Empty), "The lead must name the pinned target and when it was pinned");
            Assert.AreEqual("Clear pin", panel.QuerySelector(".dug-panel__header button")?.TextContent.Trim(), "The header button must clear the pin");
            Assert.HasCount(2, rows, "Both candidates must show");
            Assert.IsNotNull(selectedChip, "The pinned candidate must carry the pinned chip");
            Assert.Contains("dug-chip--info", selectedChip.ClassName ?? string.Empty, "The pinned chip must have the info tone");
            Assert.IsNull(rows[1].QuerySelectorAll("[data-label='Tag'] .dug-chip").FirstOrDefault(chip => chip.TextContent.Trim() == "Pinned"), "Only the pinned candidate must carry the chip");
            Assert.AreEqual("Pinned", rows[0].QuerySelector("[data-label='Action'] button")?.TextContent.Trim(), "The pinned candidate must read Pinned");
            Assert.AreEqual("Pin", rows[1].QuerySelector("[data-label='Action'] button")?.TextContent.Trim(), "Another candidate must offer Pin");
        }
    }

    /// <summary>
    /// Verify a stored preference outside the shown candidates appears only in the lead line
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task RuntimeContainerDetailCandidatesPreferenceOutsideCandidatesAppearsOnlyInLead()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.ManualSelectionImage = "docker.io/company/api:9.9.9";
            detail.PinState = ContainerPinState.Applies;
            detail.AvailableTagCandidates = [CreateCandidate("2.1.0")];

            var component = Render(testContext, detail);
            var panel = FindPanel(component, "Available tag candidates");

            Assert.Contains("docker.io/company/api:9.9.9", panel.QuerySelector(".dug-panel__lead")?.TextContent ?? string.Empty, "The lead must name the stored preference");
            Assert.IsEmpty(panel.QuerySelectorAll("tbody .dug-chip").Where(chip => chip.TextContent.Trim() == "Pinned"), "No candidate must carry the pinned chip");
        }
    }

    /// <summary>
    /// Verify the candidates panel shows the pinned target, the note on the next scan and the chip of each pin state
    /// </summary>
    /// <param name="state">State of the pin</param>
    /// <param name="chipText">Text of the state chip, null without one</param>
    /// <param name="tone">Tone of the state chip</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC11")]
    [DataRow(ContainerPinState.Applies, "Pin applies", "info")]
    [DataRow(ContainerPinState.TagMoved, "Pinned tag moved", "warning")]
    [DataRow(ContainerPinState.TagMissing, "Pinned tag missing", "warning")]
    [DataRow(ContainerPinState.OtherRepository, "Pin does not apply", "neutral")]
    [DataRow(ContainerPinState.NotChecked, "Pin not checked yet", "neutral")]
    public async Task RuntimeContainerDetailRenderShowsPinLineAndStateChip(ContainerPinState state, string chipText, string tone)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.ManualSelectionImage = "ghcr.io/acme/other:2.0.0";
            detail.ManualSelectionAtUtc = new DateTimeOffset(2026, 11, 23, 21, 27, 0, TimeSpan.Zero);
            detail.PinnedRepository = "ghcr.io/acme/other";
            detail.PinState = state;

            var panel = FindPanel(Render(testContext, detail), "Available tag candidates");
            var text = Normalize(panel.TextContent);
            var chip = panel.QuerySelectorAll(".dug-chip").SingleOrDefault(element => element.TextContent.Trim() == chipText);

            Assert.Contains("Pinned target: ghcr.io/acme/other:2.0.0, pinned 2026-11-23 21:27 UTC.", text, "The pinned target must be named");
            Assert.Contains("Pinning a tag takes effect with the next runtime scan; it does not change or redeploy the container.", text, "The note on the next scan must show");
            Assert.IsNotNull(chip, $"The state chip must show: {chipText}");
            Assert.Contains($"dug-chip--{tone}", chip.ClassName ?? string.Empty, "The state chip must have its tone");
            Assert.AreEqual(state == ContainerPinState.OtherRepository,
                            text.Contains("Pin for ghcr.io/acme/other does not apply to the current image", StringComparison.Ordinal),
                            "Only a pin of another repository must say that it does not apply");
        }
    }

    /// <summary>
    /// Verify the candidates panel offers to pin the running tag, to clear the pin and to pin each candidate
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC12")]
    public async Task RuntimeContainerDetailRenderShowsPinButtons()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.ManualSelectionImage = "docker.io/company/api:2.0.0";
            detail.PinState = ContainerPinState.Applies;
            detail.CanPinCurrentTag = true;
            detail.AvailableTagCandidates = [CreateCandidate("2.0.0", isSelected: true), CreateCandidate("2.1.0")];

            var panel = FindPanel(Render(testContext, detail), "Available tag candidates");
            var headerButtons = panel.QuerySelectorAll(".dug-panel__header button").Select(button => button.TextContent.Trim()).ToList();
            var rowButtons = panel.QuerySelectorAll("tbody [data-label='Action'] button").Select(button => button.TextContent.Trim()).ToList();

            Assert.AreSequenceEqual(["Pin current tag", "Clear pin"], headerButtons, "The header must offer pinning the running tag and clearing the pin");
            Assert.AreSequenceEqual(["Pinned", "Pin"], rowButtons, "Each candidate must read Pinned or offer Pin");
        }
    }

    /// <summary>
    /// Verify an empty candidate list names Clear pin only while the pin belongs to the current image
    /// </summary>
    /// <param name="state">State of the pin</param>
    /// <param name="expected">Text of the empty list</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC12")]
    [DataRow(ContainerPinState.Applies, "No tag candidates are currently stored for this container. Clear the pin to see newer tags after the next runtime scan.")]
    [DataRow(ContainerPinState.TagMissing, "No tag candidates are currently stored for this container. Clear the pin to see newer tags after the next runtime scan.")]
    [DataRow(ContainerPinState.OtherRepository, "No tag candidates are currently stored for this container.")]
    [DataRow(ContainerPinState.None, "No tag candidates are currently stored for this container.")]
    public async Task RuntimeContainerDetailRenderWithPinWithoutCandidatesNamesClearPin(ContainerPinState state, string expected)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.PinState = state;
            detail.ManualSelectionImage = state == ContainerPinState.None ? null : "docker.io/company/api:2.0.0";

            var panel = FindPanel(Render(testContext, detail), "Available tag candidates");

            Assert.AreEqual(expected, Normalize(panel.QuerySelector(".empty-state-panel")?.TextContent ?? string.Empty), "The empty list text must follow the pin state");
        }
    }

    /// <summary>
    /// Verify the recommended candidates carry the success chip and the others do not
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task RuntimeContainerDetailCandidatesMarkRecommendedCandidate()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.AvailableTagCandidates = [CreateCandidate("2.1.0", isRecommended: true), CreateCandidate("2.0.0")];

            var component = Render(testContext, detail);
            var rows = FindPanel(component, "Available tag candidates").QuerySelectorAll("tbody tr").ToList();
            var recommended = rows[0].QuerySelectorAll("[data-label='Tag'] .dug-chip").SingleOrDefault(chip => chip.TextContent.Trim() == "Recommended");

            Assert.IsNotNull(recommended, "The recommended candidate must carry the recommended chip");
            Assert.Contains("dug-chip--success", recommended.ClassName ?? string.Empty, "The recommended chip must have the success tone");
            Assert.Contains("2.1.0", rows[0].QuerySelector("[data-label='Tag']")?.TextContent ?? string.Empty, "The tag must be shown as text");
            Assert.IsEmpty(rows[1].QuerySelectorAll(".dug-chip"), "A candidate that is neither recommended nor selected must carry no chip");
        }
    }

    /// <summary>
    /// Verify the published cell shows the time of a known date and a dash for an unknown one
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task RuntimeContainerDetailCandidatePublishedShowsTimeOrDash()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();
            var known = CreateCandidate("2.1.0");
            var unknown = CreateCandidate("2.0.0");

            known.PublishedAtUtc = new DateTimeOffset(2026, 11, 20, 8, 5, 0, TimeSpan.Zero);
            unknown.PublishedAtUtc = null;
            detail.AvailableTagCandidates = [known, unknown];

            var component = Render(testContext, detail);
            var rows = FindPanel(component, "Available tag candidates").QuerySelectorAll("tbody tr").ToList();

            Assert.AreEqual("2026-11-20 08:05 UTC", rows[0].QuerySelector("[data-label='Published']")?.TextContent.Trim(), "A known publish date must be shown in the timestamp format");
            Assert.AreEqual("—", rows[1].QuerySelector("[data-label='Published']")?.TextContent.Trim(), "An unknown publish date must be shown as a dash");
        }
    }

    /// <summary>
    /// Verify the main column shows its panels in the order of the spec, the container actions only when shown
    /// </summary>
    /// <param name="withActions">Whether the container actions are shown</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task RuntimeContainerDetailMainColumnShowsPanelsInOrder(bool withActions)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();
            var detail = CreateDetail();

            viewService.GetRuntimeContainerDetailAsync(detail.DockerInstanceId, ContainerId, Arg.Any<CancellationToken>())
                       .Returns(detail);
            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(Substitute.For<IRuntimeContainerTagSelectionService>());

            var containerActionService = Substitute.For<IContainerActionService>();

            containerActionService.GetAvailabilityAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<ClaimsPrincipal?>(), Arg.Any<CancellationToken>())
                                  .Returns(withActions
                                               ? new ContainerActionAvailabilityData
                                                 {
                                                     IsShown = true,
                                                     IsCurrent = true,
                                                     IsSupported = true,
                                                     OfferedActions = [ContainerActionType.StopContainer],
                                                 }
                                               : new ContainerActionAvailabilityData());
            testContext.Services.AddSingleton(containerActionService);
            testContext.SetRendererInfo(new RendererInfo("Server", true));

            var component = testContext.Render<RuntimeContainerDetailPage>(parameters => parameters.Add(page => page.DockerInstanceId, detail.DockerInstanceId)
                                                                                                   .Add(page => page.ContainerId, ContainerId));
            List<string> expected = ["Resource usage", "Available tag candidates", "Update findings", "Vulnerability findings", "Base image chain", "Check history"];

            if (withActions)
            {
                expected.Insert(0, "Container actions");

                await component.WaitForAssertionAsync(() => Assert.IsNotEmpty(component.FindAll(".dug-detail__main .dug-panel"), "The page must render its panels"), TimeSpan.FromSeconds(2)).ConfigureAwait(false);
                await component.WaitForAssertionAsync(() => Assert.Contains("Container actions", component.Find(".dug-detail__main").TextContent, "The actions panel must render once the availability is known"), TimeSpan.FromSeconds(2)).ConfigureAwait(false);
            }

            var titles = component.FindAll(".dug-detail__main > .dug-panel .dug-panel__title").Select(title => title.TextContent.Trim()).ToList();

            Assert.AreSequenceEqual(expected, titles, "The main column must show its panels in order");
            Assert.IsEmpty(component.FindAll(".section-description"), "No panel may carry a description line of the old style");

            var leads = component.FindAll(".dug-detail__main .dug-panel__lead")
                                 .Select(GetPanelTitle)
                                 .Distinct()
                                 .ToList();

            Assert.IsTrue(leads.All(title => title is "Container actions" or "Available tag candidates"), "Only the actions and candidates panels may carry a lead line");
        }
    }

    /// <summary>
    /// Verify the findings panel shows the active count and the check time, or the count alone when never checked
    /// </summary>
    /// <param name="isChecked">Whether the image was checked</param>
    /// <param name="expectedMeta">Expected meta text</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    [DataRow(true, "6 active · checked 2026-03-14 10:30 UTC")]
    [DataRow(false, "6 active")]
    public async Task RuntimeContainerDetailVulnerabilityFindingsMetaText(bool isChecked, string expectedMeta)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.VulnerabilityAssessment = CreateAssessment();
            detail.VulnerabilityAssessment.CheckedAtUtc = isChecked ? detail.VulnerabilityAssessment.CheckedAtUtc : null;

            var component = Render(testContext, detail);
            var panel = FindPanel(component, "Vulnerability findings");

            Assert.AreEqual(expectedMeta, panel.QuerySelector(".dug-panel__meta")?.TextContent.Trim(), "The panel must carry its meta text");
            Assert.Contains("dug-panel--flush", panel.ClassName ?? string.Empty, "The findings table must sit flush in its panel");
        }
    }

    /// <summary>
    /// Verify the details panel precedes the main column in the markup and the page header precedes both
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task RuntimeContainerDetailDetailsPanelPrecedesMainColumn()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = Render(testContext, CreateDetail());
            var grid = component.Find(".dug-detail");
            var children = grid.Children.ToList();

            Assert.HasCount(2, children, "The grid must hold the aside and the main column");
            Assert.AreEqual("ASIDE", children[0].TagName, "The details aside must come first");
            Assert.Contains("dug-detail__aside", children[0].ClassName ?? string.Empty, "The first child must be the aside column");
            Assert.Contains("dug-detail__main", children[1].ClassName ?? string.Empty, "The second child must be the main column");
            Assert.AreEqual("Details", children[0].QuerySelector(".dug-panel__title")?.TextContent.Trim(), "The aside must hold the details panel");
            Assert.IsLessThan(component.Markup.IndexOf("dug-detail__aside", StringComparison.Ordinal), component.Markup.IndexOf("dug-page-header", StringComparison.Ordinal), "The header must precede the details panel");
        }
    }

    /// <summary>
    /// Verify the base image chain shows its columns and the status in a chip of the shared tone
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC11")]
    public async Task RuntimeContainerDetailBaseImageChainShowsStatusChipInSharedTone()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.BaseImages = [
                                    new BaseImageRelationshipData
                                    {
                                        Depth = 1,
                                        ImageReference = "docker.io/library/alpine:3.20",
                                        SourceReference = "label",
                                        VulnerabilityAssessment = new VulnerabilityAssessmentViewData
                                                                  {
                                                                      Status = "No findings",
                                                                      Source = "Trivy",
                                                                      ActiveFindingCount = 0,
                                                                  },
                                    }
                                ];

            var component = Render(testContext, detail);
            var panel = FindPanel(component, "Base image chain");
            var headers = panel.QuerySelectorAll("thead th").Select(header => header.TextContent.Trim()).ToList();
            var cell = panel.QuerySelector("td[data-label='Vulnerabilities']");

            Assert.AreSequenceEqual(["Depth", "Base image", "Source", "Vulnerabilities"], headers, "The chain table must show its columns");
            Assert.AreEqual("No findings", cell?.QuerySelector(".dug-chip")?.TextContent.Trim(), "The status must be a status chip");
            Assert.Contains("dug-chip--success", cell?.QuerySelector(".dug-chip")?.ClassName ?? string.Empty, "The chip must take its tone from the shared mapping");
            Assert.Contains("0 active · Trivy", Normalize(cell?.TextContent ?? string.Empty), "The cell must show the active count and the source");
        }
    }

    /// <summary>
    /// Verify the saved tag selection time and the check history recording time are shown in UTC
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task RuntimeContainerDetailWithSelectionAndCheckHistoryRendersUtcTimestampsAsync()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.ImageReference = "docker.io/company/api:1.0.0";
            detail.ManualSelectionImage = "docker.io/company/api:2.0.0";
            detail.ManualSelectionAtUtc = new DateTimeOffset(2026, 11, 23, 23, 27, 0, TimeSpan.FromHours(2));
            detail.CheckHistory = [
                                      new ContainerCheckViewData
                                      {
                                          RecordedAtUtc = new DateTimeOffset(2026, 11, 23, 10, 5, 0, TimeSpan.FromHours(2)),
                                      },
                                  ];

            var component = Render(testContext, detail);
            var markup = component.Markup;

            Assert.Contains("pinned 2026-11-23 21:27 UTC", markup, "The pin time must be shown in UTC");
            Assert.Contains("2026-11-23 08:05 UTC", markup, "The check history recording time must be shown in UTC");
        }
    }

    /// <summary>
    /// Verify the check history shows the columns Recorded, Update status, Trigger and Message with the row values and no scan status indicator
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task RuntimeContainerDetailCheckHistoryShowsAssessmentColumns()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.CheckHistory = [
                                      new ContainerCheckViewData
                                      {
                                          RecordedAtUtc = new DateTimeOffset(2026, 11, 23, 10, 5, 0, TimeSpan.Zero),
                                          UpdateStatus = "Update available",
                                          UpdateMessage = "Tag 1.1.0 is available",
                                          TriggerSource = "Manual",
                                      },
                                  ];

            var component = Render(testContext, detail);
            var panel = FindPanel(component, "Check history");
            var headers = panel.QuerySelectorAll("thead th").Select(header => header.TextContent.Trim()).ToList();
            var row = panel.QuerySelector("tbody tr");

            Assert.AreSequenceEqual(["Recorded", "Update status", "Trigger", "Message"], headers, "The check history must show exactly its four columns");
            Assert.AreEqual("2026-11-23 10:05 UTC", row?.QuerySelector("td[data-label='Recorded']")?.TextContent.Trim(), "The recording time must be shown in UTC");
            Assert.AreEqual("Update available", row?.QuerySelector("td[data-label='Update status'] .dug-chip")?.TextContent.Trim(), "The update status must be a status chip");
            Assert.AreEqual("Manual", row?.QuerySelector("td[data-label='Trigger']")?.TextContent.Trim(), "The trigger must be the stored trigger source");
            Assert.AreEqual("Tag 1.1.0 is available", row?.QuerySelector("td[data-label='Message']")?.TextContent.Trim(), "The message must be the stored update message");
            Assert.IsEmpty(panel.QuerySelectorAll(".dug-status"), "The check history must show no scan status indicator");
        }
    }

    /// <summary>
    /// Verify a check without a stored scan run shows a dash as its trigger
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task RuntimeContainerDetailCheckHistoryWithoutRunShowsDash()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.CheckHistory = [
                                      new ContainerCheckViewData
                                      {
                                          RecordedAtUtc = new DateTimeOffset(2026, 11, 23, 10, 5, 0, TimeSpan.Zero),
                                          TriggerSource = null,
                                      },
                                  ];

            var component = Render(testContext, detail);
            var cell = FindPanel(component, "Check history").QuerySelector("tbody td[data-label='Trigger']");

            Assert.AreEqual("\u2014", cell?.TextContent.Trim(), "A check without a stored run must show a dash as its trigger");
        }
    }

    /// <summary>
    /// Verify the observed own image link falls back to the fixed name when the linked image name is null, empty or white space
    /// </summary>
    /// <param name="name">Linked image name</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public async Task RuntimeContainerDetailOwnImageWithBlankNameShowsLinkedImage(string? name)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.LinkedObservedImageId = Guid.NewGuid();
            detail.LinkedObservedImageName = name;

            var component = Render(testContext, detail);
            var entry = GetEntries(component).First(item => item.Label == "Observed own image");
            var link = entry.Value.QuerySelector("a");

            Assert.IsNotNull(link, "A linked own image must render a link");
            Assert.AreEqual("linked image", link.TextContent.Trim(), "A blank linked image name must show the fallback name");
        }
    }

    /// <summary>
    /// Verify the check history message cell carries the shared message class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task RuntimeContainerDetailCheckHistoryMessageCarriesMessageClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.CheckHistory = [CreateCheck()];

            var component = Render(testContext, detail);
            var cell = FindPanel(component, "Check history").QuerySelector("tbody td[data-label='Message']");

            Assert.Contains("dug-message-text", cell?.ClassList.ToList() ?? [], "The check history message cell must carry the message class");
        }
    }

    /// <summary>
    /// Verify the action history message cell carries the shared message class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task RuntimeContainerDetailActionHistoryMessageCarriesMessageClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.ActionHistory = [
                                       new ContainerActionRunViewData
                                       {
                                           Action = "Stop",
                                           Status = "Failed",
                                           RequestedAtUtc = _observedAtUtc,
                                           Message = "Portainer refused the action",
                                       },
                                   ];

            var component = await RenderWithAvailabilityAsync(testContext,
                                                              detail,
                                                              new ContainerActionAvailabilityData
                                                              {
                                                                  IsShown = true,
                                                                  IsCurrent = true,
                                                                  IsSupported = true,
                                                              }).ConfigureAwait(false);
            var cell = FindPanel(component, "Container actions").QuerySelector("tbody td[data-label='Message']");

            Assert.Contains("dug-message-text", cell?.ClassList.ToList() ?? [], "The action history message cell must carry the message class");
        }
    }

    /// <summary>
    /// Verify the action history has five columns and names the requester in a muted line below the request time, both in one block of the cell
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task RuntimeContainerDetailActionHistoryShowsRequesterBelowRequestTime()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = await RenderActionHistoryAsync(testContext, "UI").ConfigureAwait(false);
            var panel = FindPanel(component, "Container actions");
            var heads = panel.QuerySelectorAll("thead th").Select(head => head.TextContent.Trim()).ToList();
            var labels = panel.QuerySelectorAll("tbody td").Select(cell => cell.GetAttribute("data-label")).ToList();
            var blocks = panel.QuerySelector("tbody td[data-label='Requested']")?.Children.ToList() ?? [];

            Assert.AreSequenceEqual(["Action", "Status", "Requested", "Completed", "Message"], heads, "The action history must show five columns without a requester column");
            Assert.AreSequenceEqual(["Action", "Status", "Requested", "Completed", "Message"], labels, "The cards must label the same five values");
            Assert.HasCount(1, blocks, "The request cell must hold one block, so the requester stands below the time in the cards too");
            Assert.AreEqual("DIV", blocks[0].TagName, "Time and requester must stand in one block element");
            Assert.AreEqual("by UI", blocks[0].QuerySelector(".table-secondary")?.TextContent.Trim(), "The requester must stand in a muted line");
            Assert.AreEqual("2026-11-23 21:27 UTC", blocks[0].FirstChild?.TextContent.Trim(), "The request time must stand before the requester");
        }
    }

    /// <summary>
    /// Verify the requester carries the class whose text breaks inside a word, so that a long name stays inside its cell
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task RuntimeContainerDetailActionHistoryRequesterBreaksAnywhereAsync()
    {
        var requester = new string('W', 100);
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = await RenderActionHistoryAsync(testContext, requester).ConfigureAwait(false);
            var line = FindPanel(component, "Container actions").QuerySelector("tbody td[data-label='Requested'] .table-secondary");

            Assert.AreEqual($"by {requester}", line?.TextContent.Trim(), "The whole name must be shown");
            Assert.Contains("dug-message-text", line?.ClassList.ToList() ?? [], "A name without spaces must break inside its cell");
        }
    }

    /// <summary>
    /// Verify the request cell of the action history shows the time alone when the requester is null, empty or white space
    /// </summary>
    /// <param name="requestedBy">Requester of the action</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public async Task RuntimeContainerDetailActionHistoryWithoutRequesterShowsTimeOnly(string? requestedBy)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = await RenderActionHistoryAsync(testContext, requestedBy).ConfigureAwait(false);
            var cell = FindPanel(component, "Container actions").QuerySelector("tbody td[data-label='Requested']");

            Assert.IsNotNull(cell, "The action history must show a request cell");
            Assert.IsNull(cell.QuerySelector(".table-secondary"), "Without a requester there must be no muted line");
            Assert.AreEqual("2026-11-23 21:27 UTC", cell.TextContent.Trim(), "Without a requester the request cell must show the time alone");
        }
    }

    /// <summary>
    /// Verify exactly the request and completion time cells of the action history carry the date column class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task RuntimeContainerDetailActionHistoryDatesCarryDateColumnClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = await RenderActionHistoryAsync(testContext, "UI").ConfigureAwait(false);

            DetailPageAssert.AssertCellsCarryingClass(FindPanel(component, "Container actions"), "dug-date-column", "Requested", "Completed");
        }
    }

    /// <summary>
    /// Verify the update message, the base runtime texts and the base image vulnerability summary carry the shared message class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task RuntimeContainerDetailAssessmentTextsCarryMessageClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.UpdateMessage = "The registry answered with an error";
            detail.BaseRuntimeAlertSummary = "The base runtime is outdated";
            detail.BaseRuntimeAlertDetails = "Rebuild the image";
            detail.ActiveBaseImageVulnerabilityFindingCount = 2;
            detail.BaseImageVulnerabilitySummary = "2 base image findings";

            var component = Render(testContext, detail);
            var messages = component.FindAll(".dug-detail__aside .dug-message-text")
                                    .Select(element => element.TextContent.Trim())
                                    .ToList();

            Assert.AreSequenceEqual(["The registry answered with an error", "The base runtime is outdated", "Rebuild the image", "2 base image findings"],
                                    messages,
                                    "The update message, base runtime texts and base image summary must carry the message class");
        }
    }

    /// <summary>
    /// Verify the reason cell of a tag candidate carries the shared message class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task RuntimeContainerDetailCandidateReasonCarriesMessageClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.AvailableTagCandidates = [CreateCandidate("2.1.0")];

            var component = Render(testContext, detail);
            var cell = FindPanel(component, "Available tag candidates").QuerySelector("tbody td[data-label='Reason']");

            Assert.Contains("dug-message-text", cell?.ClassList.ToList() ?? [], "The reason cell must carry the message class");
        }
    }

    /// <summary>
    /// Verify the text of an alert stands in MudBlazor's alert message element, which the shared wrap rule names
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task RuntimeContainerDetailAlertTextStandsInAlertMessage()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = await RenderWithAvailabilityAsync(testContext,
                                                              CreateDetail(),
                                                              new ContainerActionAvailabilityData
                                                              {
                                                                  IsShown = true,
                                                                  IsCurrent = true,
                                                                  Message = "Actions are not supported for this container",
                                                              }).ConfigureAwait(false);
            var message = component.Find(".mud-alert .mud-alert-message");

            Assert.AreEqual("Actions are not supported for this container", message.TextContent.Trim(), "The alert text must stand in the alert message element");
        }
    }

    /// <summary>
    /// Verify the recording time cell of the check history carries the timestamp column class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task RuntimeContainerDetailCheckHistoryRecordedCellCarriesTimestampColumnClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.CheckHistory = [CreateCheck()];

            var component = Render(testContext, detail);
            var cell = FindPanel(component, "Check history").QuerySelector("tbody td[data-label='Recorded']");

            Assert.Contains("dug-timestamp-column", cell?.ClassList.ToList() ?? [], "The recording time cell must carry the timestamp column class");
        }
    }

    /// <summary>
    /// Verify only the tag cell of the tag candidates may break inside a word
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task RuntimeContainerDetailCandidatesTableOnlyTagCarriesReferenceClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.AvailableTagCandidates = [CreateCandidate("2.0.0", true)];

            var component = Render(testContext, detail);

            DetailPageAssert.AssertCellsCarryingClass(FindPanel(component, "Available tag candidates"), "dug-reference-text", "Tag");
        }
    }

    /// <summary>
    /// Verify the publication and recording time cells carry the date column class and the recording time keeps the timestamp column class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task RuntimeContainerDetailPublishedAndRecordedCellsCarryDateColumnClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var detail = CreateDetail();

            detail.AvailableTagCandidates = [CreateCandidate("2.0.0")];
            detail.CheckHistory = [CreateCheck()];

            var component = Render(testContext, detail);
            var page = component.Find(".dug-detail__main");

            DetailPageAssert.AssertCellsCarryingClass(page, "dug-date-column", "Published", "Recorded");
            DetailPageAssert.AssertCellsCarryingClass(page, "dug-timestamp-column", "Recorded");
        }
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Collapse the white space of a text
    /// </summary>
    /// <param name="text">Text</param>
    /// <returns>Text with single spaces</returns>
    private static string Normalize(string text)
    {
        return Regex.Replace(text, @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(1)).Trim();
    }

    /// <summary>
    /// Create a detail of a running container observed at a fixed time
    /// </summary>
    /// <returns>Detail</returns>
    private static RuntimeContainerDetailViewData CreateDetail()
    {
        return new RuntimeContainerDetailViewData
               {
                   DockerInstanceId = Guid.Parse("11111111-2222-3333-4444-555555555555"),
                   ImageVersionId = Guid.NewGuid(),
                   ContainerId = ContainerId,
                   ContainerName = "api",
                   DockerInstanceName = "Production",
                   ImageReference = "ghcr.io/acme/api:1.0.0",
                   CurrentTag = "1.0.0",
                   RuntimeStatus = "Running",
                   RecordedAtUtc = _observedAtUtc,
                   UpdateStatus = "Not evaluated",
                   VulnerabilityAssessment = new VulnerabilityAssessmentViewData
                                             {
                                                 Status = "No findings",
                                             },
               };
    }

    /// <summary>
    /// Create a vulnerability assessment with findings, checked at a fixed time
    /// </summary>
    /// <returns>Assessment</returns>
    private static VulnerabilityAssessmentViewData CreateAssessment()
    {
        return new VulnerabilityAssessmentViewData
               {
                   Status = "Findings detected",
                   Source = "Trivy",
                   ActiveFindingCount = 6,
                   FixableFindingCount = 4,
                   CheckedAtUtc = new DateTimeOffset(2026, 3, 14, 10, 30, 0, TimeSpan.Zero),
                   SeveritySummary = new VulnerabilitySeveritySummaryViewData
                                     {
                                         CriticalCount = 1,
                                         HighCount = 2,
                                     },
               };
    }

    /// <summary>
    /// Create a tag candidate
    /// </summary>
    /// <param name="tag">Tag</param>
    /// <param name="isRecommended">Whether the update assessment recommends the candidate</param>
    /// <param name="isSelected">Whether the candidate is the stored preference</param>
    /// <returns>Candidate</returns>
    private static TagCandidateViewData CreateCandidate(string tag, bool isRecommended = false, bool isSelected = false)
    {
        return new TagCandidateViewData
               {
                   Tag = tag,
                   Digest = $"sha256:{tag.Replace(".", string.Empty, StringComparison.Ordinal)}aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
                   Reason = "Newer release",
                   IsRecommended = isRecommended,
                   IsSelected = isSelected,
               };
    }

    /// <summary>
    /// Create a resource usage point
    /// </summary>
    /// <param name="minutes">Minutes after the base time</param>
    /// <returns>Resource usage point</returns>
    private static ResourceUsagePointViewData CreateUsagePoint(int minutes)
    {
        return new ResourceUsagePointViewData
               {
                   CpuPercent = 12.5m,
                   MemoryUsageBytes = 256 * 1024 * 1024,
                   MemoryLimitBytes = 1024 * 1024 * 1024,
                   NetworkRxBytesPerSecond = 1024,
                   NetworkTxBytesPerSecond = 512,
                   RecordedAtUtc = _observedAtUtc.AddMinutes(minutes),
               };
    }

    /// <summary>
    /// Render the page for a detail with hidden container actions
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="detail">Detail the view service answers</param>
    /// <returns>Rendered page</returns>
    private static IRenderedComponent<RuntimeContainerDetailPage> Render(BunitContext testContext, RuntimeContainerDetailViewData detail)
    {
        var viewService = Substitute.For<IApplicationViewService>();

        viewService.GetRuntimeContainerDetailAsync(detail.DockerInstanceId, ContainerId, Arg.Any<CancellationToken>())
                   .Returns(detail);
        testContext.Services.AddSingleton(viewService);
        testContext.Services.AddSingleton(Substitute.For<IRuntimeContainerTagSelectionService>());
        testContext.AddHiddenContainerActions();

        return testContext.Render<RuntimeContainerDetailPage>(parameters => parameters.Add(page => page.DockerInstanceId, detail.DockerInstanceId)
                                                                                      .Add(page => page.ContainerId, ContainerId));
    }

    /// <summary>
    /// Create a check history entry with a message
    /// </summary>
    /// <returns>Check</returns>
    private static ContainerCheckViewData CreateCheck()
    {
        return new ContainerCheckViewData
               {
                   RecordedAtUtc = _observedAtUtc,
                   UpdateStatus = "Failed",
                   UpdateMessage = "The registry answered with an error",
               };
    }

    /// <summary>
    /// Render the page for a detail with the container actions of an availability, once the actions panel shows
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="detail">Detail the view service answers</param>
    /// <param name="availability">Availability the action service answers</param>
    /// <returns>Rendered page</returns>
    private static async Task<IRenderedComponent<RuntimeContainerDetailPage>> RenderWithAvailabilityAsync(BunitContext testContext,
                                                                                                          RuntimeContainerDetailViewData detail,
                                                                                                          ContainerActionAvailabilityData availability)
    {
        var viewService = Substitute.For<IApplicationViewService>();
        var containerActionService = Substitute.For<IContainerActionService>();

        viewService.GetRuntimeContainerDetailAsync(detail.DockerInstanceId, ContainerId, Arg.Any<CancellationToken>())
                   .Returns(detail);
        containerActionService.GetAvailabilityAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<ClaimsPrincipal?>(), Arg.Any<CancellationToken>())
                              .Returns(availability);
        testContext.Services.AddSingleton(viewService);
        testContext.Services.AddSingleton(Substitute.For<IRuntimeContainerTagSelectionService>());
        testContext.Services.AddSingleton(containerActionService);
        testContext.SetRendererInfo(new RendererInfo("Server", true));

        var component = testContext.Render<RuntimeContainerDetailPage>(parameters => parameters.Add(page => page.DockerInstanceId, detail.DockerInstanceId)
                                                                                               .Add(page => page.ContainerId, ContainerId));

        await component.WaitForAssertionAsync(() => Assert.Contains("Container actions", component.Markup, "The actions panel must render once the availability is known"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

        return component;
    }

    /// <summary>
    /// Render the page for a detail with one completed action in its history, once the actions panel shows
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="requestedBy">Requester of the action</param>
    /// <returns>Rendered page</returns>
    private static Task<IRenderedComponent<RuntimeContainerDetailPage>> RenderActionHistoryAsync(BunitContext testContext, string? requestedBy)
    {
        var detail = CreateDetail();

        detail.ActionHistory = [
                                   new ContainerActionRunViewData
                                   {
                                       Action = "Redeploy stack",
                                       Status = "Succeeded",
                                       RequestedAtUtc = _observedAtUtc,
                                       CompletedAtUtc = _observedAtUtc.AddMinutes(1),
                                       RequestedBy = requestedBy,
                                   },
                               ];

        return RenderWithAvailabilityAsync(testContext,
                                           detail,
                                           new ContainerActionAvailabilityData
                                           {
                                               IsShown = true,
                                               IsCurrent = true,
                                               IsSupported = true,
                                           });
    }

    /// <summary>
    /// Find the panel with a title
    /// </summary>
    /// <param name="component">Rendered page</param>
    /// <param name="title">Panel title</param>
    /// <returns>Panel element</returns>
    private static IElement FindPanel(IRenderedComponent<RuntimeContainerDetailPage> component, string title)
    {
        return component.FindAll("section.dug-panel")
                        .Single(panel => panel.QuerySelector(".dug-panel__title")?.TextContent.Trim() == title);
    }

    /// <summary>
    /// Read the entries of the details panel
    /// </summary>
    /// <param name="component">Rendered page</param>
    /// <returns>Label and value element of each entry, in order</returns>
    private static List<(string Label, IElement Value)> GetEntries(IRenderedComponent<RuntimeContainerDetailPage> component)
    {
        return [
                   .. component.FindAll(".dug-detail__aside dl .dug-detail-list__entry")
                               .Select(entry => (Label: entry.QuerySelector("dt")?.TextContent.Trim() ?? string.Empty, Value: entry.QuerySelector("dd") ?? entry))
               ];
    }

    /// <summary>
    /// Find the button with the given text below an element
    /// </summary>
    /// <param name="root">Element to search</param>
    /// <param name="text">Button text</param>
    /// <returns>Button, or <c>null</c> when there is none</returns>
    private static IElement? FindButton(IElement root, string text)
    {
        return root.QuerySelectorAll("button")
                   .FirstOrDefault(button => button.TextContent.Trim() == text);
    }

    /// <summary>
    /// Read the title of the panel an element sits in
    /// </summary>
    /// <param name="element">Element</param>
    /// <returns>Panel title</returns>
    private static string? GetPanelTitle(IElement element)
    {
        return element.Closest("section.dug-panel")?.QuerySelector(".dug-panel__title")?.TextContent.Trim();
    }

    #endregion // Static methods
}