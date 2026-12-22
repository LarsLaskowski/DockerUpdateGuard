using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Components.Pages;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Rendering tests for <see cref="SharedBaseImages"/>
/// </summary>
[TestClass]
public class SharedBaseImagesRenderTests
{
    #region Constants

    /// <summary>
    /// Class of the page's table
    /// </summary>
    private const string TableClass = "base-images-table";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Column heads in order
    /// </summary>
    private static readonly string[] _columnHeads = ["Base image", "Parent images", "Runtime containers", "Observed images", "Vulnerabilities"];

    /// <summary>
    /// Expected parent reference lines without digests
    /// </summary>
    private static readonly string[] _parentLines = ["docker.io/acme/api:1.0", "docker.io/acme/web:2.0"];

    /// <summary>
    /// Expected instance names beside the container links
    /// </summary>
    private static readonly string[] _instanceNames = ["prod", "stage"];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify the page shows the Base Images header and tab title without eyebrow and the overview panel with the meta text
    /// </summary>
    /// <param name="itemCount">Number of listed base images</param>
    /// <param name="expectedMeta">Expected meta text</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow(1, "1 base image")]
    [DataRow(2, "2 base images")]
    public async Task SharedBaseImagesRendersSharedBaseImagesHeadingAsync(int itemCount, string expectedMeta)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            RegisterViewService(testContext, [.. Enumerable.Range(0, itemCount).Select(index => CreateItem($"docker.io/library/debian:{index}"))]);

            var headOutlet = testContext.Render<HeadOutlet>();
            var component = testContext.Render<SharedBaseImages>();

            await component.WaitForAssertionAsync(() => Assert.Contains("Base image overview", component.Markup, "The page must render the overview once loaded"));

            ListPageAssert.AssertHeader(component,
                                        "Base Images",
                                        "Base images shared by two or more enabled images or containers, with the images built on them, the containers that run them and their vulnerability status.");
            ListPageAssert.AssertPanel(component, "Base image overview", expectedMeta);
            Assert.Contains("<title>Base Images</title>", headOutlet.Markup, "The browser tab title must read Base Images");
        }
    }

    /// <summary>
    /// Verify the table has the five column heads in order
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task SharedBaseImagesRenderShowsColumnHeadsInOrder()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, [CreateItem("docker.io/library/debian:12")]);

            Assert.AreSequenceEqual(_columnHeads, ListPageAssert.GetHeads(page), "The heads must be the five columns in order");
        }
    }

    /// <summary>
    /// Verify the parent and container cells show plain lines, or the muted fallback without entries
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task SharedBaseImagesRenderParentAndContainerCellsShowFallbacks()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var withEntries = CreateItem("docker.io/library/debian:12");
            var without = CreateItem("docker.io/library/alpine:3");

            withEntries.ParentImageReferences = ["docker.io/acme/api:1.0@sha256:0123456789abcdef", "docker.io/acme/web:2.0"];
            withEntries.RuntimeContainers = [CreateContainer("api-1", "prod")];

            var page = RenderPage(testContext, [withEntries, without]);
            var parents = ListPageAssert.FindCell(page, 0, "Parent images");
            var noParents = ListPageAssert.FindCell(page, 1, "Parent images");
            var noContainers = ListPageAssert.FindCell(page, 1, "Runtime containers");

            Assert.AreSequenceEqual(_parentLines,
                                    parents.QuerySelectorAll("span").Select(element => element.TextContent.Trim()).ToList(),
                                    "The parents must be one plain reference per line without digests");
            Assert.AreEqual("No parent image recorded", noParents.TextContent.Trim(), "Without parents the cell must say so");
            Assert.AreEqual(1, noParents.QuerySelectorAll("span.table-secondary").Length, "The fallback must be muted");
            Assert.AreEqual("No linked container", noContainers.TextContent.Trim(), "Without containers the cell must say so");
            Assert.AreEqual(1, noContainers.QuerySelectorAll("span.table-secondary").Length, "The fallback must be muted");
        }
    }

    /// <summary>
    /// Verify the container cell links each container to its detail page with the instance name muted beside it
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task SharedBaseImagesRenderContainerCellLinksToDetailWithInstance()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var item = CreateItem("docker.io/library/debian:12");
            var first = CreateContainer("api-1", "prod");
            var second = CreateContainer("web-1", "stage");

            item.RuntimeContainers = [first, second];

            var page = RenderPage(testContext, [item]);
            var cell = ListPageAssert.FindCell(page, 0, "Runtime containers");
            var links = cell.QuerySelectorAll("a").ToList();
            var instances = cell.QuerySelectorAll("span.table-secondary").Select(element => element.TextContent.Trim()).ToList();

            Assert.HasCount(2, links, "Every container must have one link");
            Assert.AreEqual($"/runtime-containers/{first.DockerInstanceId}/{first.ContainerId}", links[0].GetAttribute("href"), "The link must lead to the container's detail page");
            Assert.AreEqual("api-1", links[0].TextContent.Trim(), "The link must show the container name");
            Assert.AreEqual($"/runtime-containers/{second.DockerInstanceId}/{second.ContainerId}", links[1].GetAttribute("href"), "The second link must lead to its detail page");
            Assert.AreSequenceEqual(_instanceNames, instances, "The instance names must stand muted beside the links");
        }
    }

    /// <summary>
    /// Verify the vulnerability cell shows the severity chip, the count and source line and the assessment message, without per-severity chips
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task SharedBaseImagesRenderVulnerabilityCellShowsChipsCountSourceAndMessage()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var item = CreateItem("docker.io/library/debian:12");

            item.VulnerabilityAssessment = new VulnerabilityAssessmentViewData
                                           {
                                               Status = "Findings detected",
                                               Source = "Trivy",
                                               Message = "Scanned 3 minutes ago",
                                               ActiveFindingCount = 3,
                                               SeveritySummary = new VulnerabilitySeveritySummaryViewData
                                                                 {
                                                                     CriticalCount = 1,
                                                                     HighCount = 2
                                                                 },
                                           };

            var page = RenderPage(testContext, [item]);
            var cell = ListPageAssert.FindCell(page, 0, "Vulnerabilities");
            var chips = cell.QuerySelectorAll("span.dug-chip").ToList();

            Assert.IsNotNull(page.FindComponent<VulnerabilityStatusChips>(), "The cell must use the shared chips");
            Assert.HasCount(1, chips, "Findings detected must show only the severity chip");
            Assert.AreEqual("Critical", chips[0].TextContent.Trim(), "The chip must name the highest severity without a count");
            Assert.IsTrue(chips[0].ClassList.Contains("dug-chip--critical"), "The chip must be in the severity's tone");
            Assert.Contains("3 active · Trivy", cell.TextContent, "The count and source line must be shown");
            Assert.Contains("Scanned 3 minutes ago", cell.TextContent, "The assessment message must be shown");
            Assert.IsEmpty(cell.QuerySelectorAll(".mud-chip"), "The compact per-severity chips must be gone");
        }
    }

    /// <summary>
    /// Verify a failed check with earlier findings shows the status chip beside the severity chip
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task SharedBaseImagesRenderFailedCheckShowsStatusBesideSeverity()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var item = CreateItem("docker.io/library/debian:12");

            item.VulnerabilityAssessment = new VulnerabilityAssessmentViewData
                                           {
                                               Status = "Failed",
                                               ActiveFindingCount = 2,
                                               SeveritySummary = new VulnerabilitySeveritySummaryViewData
                                                                 {
                                                                     HighCount = 2
                                                                 },
                                           };

            var page = RenderPage(testContext, [item]);
            var chips = ListPageAssert.FindCell(page, 0, "Vulnerabilities").QuerySelectorAll("span.dug-chip").ToList();

            Assert.HasCount(2, chips, "The severity chip and the status chip must both be shown");
            Assert.AreEqual("High", chips[0].TextContent.Trim(), "The severity chip must come first");
            Assert.AreEqual("Failed", chips[1].TextContent.Trim(), "The status chip must stand beside it");
            Assert.IsTrue(chips[1].ClassList.Contains("dug-chip--danger"), "The failed status must be in the danger tone");
        }
    }

    /// <summary>
    /// Verify the vulnerability cell of the read-only Base Images list has no rescan button
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task SharedBaseImagesRenderVulnerabilityCellHasNoRescanButton()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var item = CreateItem("docker.io/library/debian:12");

            item.VulnerabilityAssessment = new VulnerabilityAssessmentViewData
                                           {
                                               Status = "Findings detected",
                                               ActiveFindingCount = 1,
                                               SeveritySummary = new VulnerabilitySeveritySummaryViewData
                                                                 {
                                                                     HighCount = 1
                                                                 },
                                           };

            var page = RenderPage(testContext, [item]);
            var cell = ListPageAssert.FindCell(page, 0, "Vulnerabilities");

            Assert.IsEmpty(page.FindComponents<VulnerabilityRescanControl>(), "The page must not render the rescan control");
            Assert.IsEmpty(cell.QuerySelectorAll("button"), "The cell must have no button");
            Assert.IsEmpty(cell.QuerySelectorAll(".vulnerability-rescan-control"), "The cell must have no rescan control markup");
        }
    }

    /// <summary>
    /// Verify the table switches to cards below 960 px and labels every cell with its head
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task SharedBaseImagesRenderTableSwitchesToCardsBelow960Px()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, [CreateItem("docker.io/library/debian:12")]);

            ListPageAssert.AssertCardLayout(page, TableClass, _columnHeads, "Parent images", "Runtime containers", "Vulnerabilities");
        }
    }

    /// <summary>
    /// Verify the page renders the empty state without entries
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task SharedBaseImagesWithoutEntriesRendersEmptyStateAsync()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = RenderPage(testContext, []);

            await component.WaitForAssertionAsync(() => Assert.Contains("No base image is used by two or more enabled images or containers yet.",
                                                                        component.Markup,
                                                                        "The empty state must state the sharing rule"));
        }
    }

    /// <summary>
    /// Verify a failed first load shows the fixed error alert in place of the skeleton and logs the failure once
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [TestCategory("AC2")]
    public async Task SharedBaseImagesLoadFailureShowsFixedErrorAndLogs()
    {
        var exception = new InvalidOperationException("secret text");
        var logger = new TestLogger<SharedBaseImages>();
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetBaseImagesAsync(Arg.Any<CancellationToken>())
                       .Returns(Task.FromException<IReadOnlyList<SharedBaseImageListItemData>>(exception));

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton<ILogger<SharedBaseImages>>(logger);

            var page = testContext.Render<SharedBaseImages>();

            await DetailPageAssert.AssertLoadErrorAsync(page, "Loading the shared base images failed: unexpected error", "secret text").ConfigureAwait(false);
            DetailPageAssert.AssertLoadLoggedOnce(logger, "LoadSharedBaseImages", exception);
        }
    }

    /// <summary>
    /// Verify the container link renders the default color class, so the project class decides its color
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task SharedBaseImagesContainerLinkUsesDefaultLinkColor()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var item = CreateItem("docker.io/library/debian:12");

            item.RuntimeContainers = [CreateContainer("api-1", "prod")];

            var page = RenderPage(testContext, [item]);

            LinkColorAssert.AssertUsesDefaultColor(ListPageAssert.FindCell(page, 0, "Runtime containers").QuerySelector("a.table-link"), "container link");
        }
    }

    /// <summary>
    /// Verify the assessment message carries the shared message class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task SharedBaseImagesRenderAssessmentMessageCarriesMessageClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var item = CreateItem("docker.io/library/debian:12");

            item.VulnerabilityAssessment.Message = "The vulnerability scan timed out";

            var page = RenderPage(testContext, [item]);
            var messages = page.FindAll("tbody .dug-message-text")
                               .Select(element => element.TextContent.Trim())
                               .ToList();

            Assert.AreSequenceEqual(["The vulnerability scan timed out"], messages, "The assessment message must carry the message class");
        }
    }

    /// <summary>
    /// Create a base image entry without parents, containers or findings
    /// </summary>
    /// <param name="imageReference">Base image reference</param>
    /// <returns>Entry</returns>
    private static SharedBaseImageListItemData CreateItem(string imageReference)
    {
        return new SharedBaseImageListItemData
               {
                   BaseImageVersionId = Guid.NewGuid(),
                   ImageReference = imageReference,
               };
    }

    /// <summary>
    /// Create a linked runtime container
    /// </summary>
    /// <param name="name">Container name</param>
    /// <param name="instanceName">Docker instance name</param>
    /// <returns>Linked container</returns>
    private static LinkedRuntimeContainerViewData CreateContainer(string name, string instanceName)
    {
        return new LinkedRuntimeContainerViewData
               {
                   DockerInstanceId = Guid.NewGuid(),
                   ContainerId = $"id-{name}",
                   ContainerName = name,
                   DockerInstanceName = instanceName,
               };
    }

    /// <summary>
    /// Render the page for the entries the view service returns
    /// </summary>
    /// <param name="testContext">bUnit test context</param>
    /// <param name="items">Entries returned by the view service</param>
    /// <returns>Rendered page</returns>
    private static IRenderedComponent<SharedBaseImages> RenderPage(BunitContext testContext, IReadOnlyList<SharedBaseImageListItemData> items)
    {
        RegisterViewService(testContext, items);

        return testContext.Render<SharedBaseImages>();
    }

    /// <summary>
    /// Register a view service that returns the entries
    /// </summary>
    /// <param name="testContext">bUnit test context</param>
    /// <param name="items">Entries returned by the view service</param>
    private static void RegisterViewService(BunitContext testContext, IReadOnlyList<SharedBaseImageListItemData> items)
    {
        var viewService = Substitute.For<IApplicationViewService>();

        viewService.GetBaseImagesAsync(Arg.Any<CancellationToken>())
                   .Returns(items);

        testContext.Services.AddSingleton(viewService);
    }

    #endregion // Methods
}