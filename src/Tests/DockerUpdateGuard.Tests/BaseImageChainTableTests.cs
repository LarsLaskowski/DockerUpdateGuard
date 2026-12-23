using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="BaseImageChainTable"/>
/// </summary>
[TestClass]
public class BaseImageChainTableTests
{
    #region Methods

    /// <summary>
    /// Verify the table switches to cards below 960 px with MudBlazor's small breakpoint, so it never shows header-less cells between 960 and 1280 px
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task BaseImageChainTableSwitchesToCardsBelow960Px()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var baseImages = new List<BaseImageRelationshipData>
                             {
                                 new()
                                 {
                                     Depth = 1,
                                     ImageReference = "docker.io/library/alpine:3.20",
                                 }
                             };

            var component = testContext.Render<BaseImageChainTable>(parameters => parameters.Add(table => table.BaseImages, baseImages)
                                                                                            .Add(table => table.EmptyText, "No chain"));

            DetailPageAssert.AssertSmallCardBreakpoint(component, ".mud-table.section-table");
        }
    }

    /// <summary>
    /// Verify the table shows one row per base image with the reference without its digest and the vulnerability cell
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [TestCategory("AC1")]
    [TestCategory("AC2")]
    public async Task BaseImageChainTableWithBaseImagesShowsRowsAndColumns()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var baseImages = new List<BaseImageRelationshipData>
                             {
                                 new()
                                 {
                                     Depth = 1,
                                     ImageReference = "docker.io/library/alpine:3.20@sha256:abc",
                                     SourceReference = "docker.io/company/api:1.0@sha256:def",
                                     VulnerabilityAssessment = new VulnerabilityAssessmentViewData
                                                               {
                                                                   Status = "Findings detected",
                                                                   Source = "Trivy",
                                                                   ActiveFindingCount = 2,
                                                                   SeveritySummary = new VulnerabilitySeveritySummaryViewData
                                                                                     {
                                                                                         HighCount = 2,
                                                                                     },
                                                               },
                                 },
                                 new()
                                 {
                                     Depth = 2,
                                     ImageReference = "scratch",
                                 }
                             };

            var component = testContext.Render<BaseImageChainTable>(parameters => parameters.Add(table => table.BaseImages, baseImages)
                                                                                            .Add(table => table.EmptyText, "No chain"));

            var headers = component.FindAll("thead th")
                                   .Select(header => header.TextContent.Trim());
            var rows = component.FindAll("tbody tr");

            Assert.AreEqual("Depth,Base image,Source,Vulnerabilities", string.Join(",", headers), "The table must show the four columns");
            Assert.HasCount(2, rows, "Each base image must render one row");
            Assert.AreEqual("1", rows[0].QuerySelector("td[data-label='Depth']")!.TextContent.Trim(), "The depth column must show the depth");
            Assert.AreEqual("docker.io/library/alpine:3.20", rows[0].QuerySelector("td[data-label='Base image']")!.TextContent.Trim(), "The base image must show without its digest");
            Assert.AreEqual("docker.io/company/api:1.0", rows[0].QuerySelector("td[data-label='Source']")!.TextContent.Trim(), "The source must show without its digest");

            var vulnerabilities = rows[0].QuerySelector("td[data-label='Vulnerabilities']")!;

            Assert.Contains("Findings detected", vulnerabilities.TextContent, "The cell must show the vulnerability status");
            Assert.Contains("2 High", vulnerabilities.TextContent, "The cell must show the severity chips");
            Assert.AreEqual("2 active · Trivy", vulnerabilities.QuerySelector("span.table-secondary")!.TextContent.Trim(), "The cell must show the active count and source");
            Assert.HasCount(1, vulnerabilities.Children, "The cell must hold one block as its only child element");
            Assert.AreEqual("Findings detected,2 High", string.Join(",", vulnerabilities.QuerySelectorAll("div > .dug-vulnerability-cell__chips > .dug-chip").Select(chip => chip.TextContent.Trim())), "The status and severity chips must stand in the chip row");
            Assert.Contains("flex-wrap", vulnerabilities.ClassList, "The cell must wrap its content in the card");
            Assert.AreEqual(string.Empty, rows[1].QuerySelector("td[data-label='Source']")!.TextContent.Trim(), "A missing source must render empty");
            Assert.IsEmpty(component.FindAll(".empty-state-panel"), "A table with base images must show no empty note");
        }
    }

    /// <summary>
    /// Verify the table shows the given empty text instead of a table when there are no base images
    /// </summary>
    /// <param name="emptyText">Empty text</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow("No base image chain is currently stored for this runtime image.")]
    [DataRow("No base image chain is currently stored for this image.")]
    public async Task BaseImageChainTableWithoutBaseImagesShowsEmptyText(string emptyText)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<BaseImageChainTable>(parameters => parameters.Add(table => table.BaseImages, [])
                                                                                            .Add(table => table.EmptyText, emptyText));

            Assert.AreEqual(emptyText, component.Find(".empty-state-panel").TextContent.Trim(), "The empty note must show the given text");
            Assert.IsEmpty(component.FindAll("table"), "No table must render without base images");
        }
    }

    /// <summary>
    /// Verify only the reference cells of the chain may break inside a word
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task BaseImageChainTableOnlyReferenceCellsCarryReferenceClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var baseImages = new List<BaseImageRelationshipData>
                             {
                                 new()
                                 {
                                     Depth = 1,
                                     ImageReference = "docker.io/library/alpine:3.20",
                                     SourceReference = "docker.io/company/api:1.0",
                                 }
                             };

            var component = testContext.Render<BaseImageChainTable>(parameters => parameters.Add(table => table.BaseImages, baseImages)
                                                                                            .Add(table => table.EmptyText, "No chain"));

            DetailPageAssert.AssertCellsCarryingClass(component.Find(".mud-table"), "dug-reference-text", "Base image", "Source");
        }
    }

    #endregion // Methods
}