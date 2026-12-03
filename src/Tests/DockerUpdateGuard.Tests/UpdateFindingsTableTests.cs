using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="UpdateFindingsTable"/>
/// </summary>
[TestClass]
public class UpdateFindingsTableTests
{
    #region Methods

    /// <summary>
    /// Verify the table switches to cards below 960 px with MudBlazor's small breakpoint, so it never shows header-less cells between 960 and 1280 px
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task UpdateFindingsTableSwitchesToCardsBelow960Px()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var findings = new List<UpdateFindingViewData>
                           {
                               new()
                               {
                                   Type = "Image update",
                                   Summary = "A newer tag exists",
                               }
                           };

            var component = testContext.Render<UpdateFindingsTable>(parameters => parameters.Add(table => table.Findings, findings)
                                                                                            .Add(table => table.EmptyText, "No findings"));

            DetailPageAssert.AssertSmallCardBreakpoint(component, ".mud-table.section-table");
        }
    }

    /// <summary>
    /// Verify the table shows one row per finding with its columns and tag candidates
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task UpdateFindingsTableWithFindingsShowsRowsAndColumns()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var findings = new List<UpdateFindingViewData>
                           {
                               new()
                               {
                                   Type = "Image update",
                                   Summary = "A newer tag exists",
                                   Details = "Tag 1.3.0 is available",
                                   RecommendedImage = "company/api:1.3.0",
                                   TagCandidates = [
                                                       new TagCandidateViewData
                                                       {
                                                           Tag = "1.3.0",
                                                           ResolvedVersionTag = "1.3.0-alpine",
                                                           Reason = "Newest stable tag",
                                                       },
                                                   ],
                               },
                               new()
                               {
                                   Type = "Base image",
                                   Summary = "Base image is outdated",
                               }
                           };

            var component = testContext.Render<UpdateFindingsTable>(parameters => parameters.Add(table => table.Findings, findings)
                                                                                            .Add(table => table.EmptyText, "No findings"));

            var headers = component.FindAll("thead th")
                                   .Select(header => header.TextContent.Trim());
            var rows = component.FindAll("tbody tr");

            Assert.AreEqual("Type,Summary,Recommended,Tag candidates", string.Join(",", headers), "The table must show the four columns");
            Assert.HasCount(2, rows, "Each finding must render one row");
            Assert.AreEqual("Image update", rows[0].QuerySelector("td[data-label='Type']")!.TextContent.Trim(), "The type column must show the type");
            Assert.Contains("A newer tag exists", rows[0].QuerySelector("td[data-label='Summary']")!.TextContent, "The summary column must show the summary");
            Assert.AreEqual("Tag 1.3.0 is available", rows[0].QuerySelector("td[data-label='Summary'] span.table-secondary")!.TextContent.Trim(), "The details must stand beside the summary");
            Assert.AreEqual("company/api:1.3.0", rows[0].QuerySelector("td[data-label='Recommended']")!.TextContent.Trim(), "The recommended column must show the image");
            Assert.AreEqual("1.3.0", rows[0].QuerySelector("td[data-label='Tag candidates'] .mud-chip")!.TextContent.Trim(), "The candidate tag must be a chip");
            Assert.AreEqual("1.3.0-alpine", rows[0].QuerySelector("td[data-label='Tag candidates'] span.table-secondary")!.TextContent.Trim(), "The resolved version must follow its candidate");
            Assert.IsEmpty(rows[1].QuerySelectorAll("td[data-label='Tag candidates'] .mud-chip"), "A finding without candidates must show no chip");
            Assert.IsEmpty(component.FindAll(".empty-state-panel"), "A table with findings must show no empty note");
        }
    }

    /// <summary>
    /// Verify the table shows the given empty text instead of a table when there are no findings
    /// </summary>
    /// <param name="emptyText">Empty text</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow("No update findings are currently stored for this container.")]
    [DataRow("No update findings are currently stored for this image.")]
    public async Task UpdateFindingsTableWithoutFindingsShowsEmptyText(string emptyText)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<UpdateFindingsTable>(parameters => parameters.Add(table => table.Findings, [])
                                                                                            .Add(table => table.EmptyText, emptyText));

            Assert.AreEqual(emptyText, component.Find(".empty-state-panel").TextContent.Trim(), "The empty note must show the given text");
            Assert.IsEmpty(component.FindAll("table"), "No table must render without findings");
        }
    }

    #endregion // Methods
}