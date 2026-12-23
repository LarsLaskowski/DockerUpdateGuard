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
    /// Verify a candidate's reason is not hidden in a tooltip: the row renders no tooltip, shows the finding's summary as text and each candidate's tag as a chip
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task UpdateFindingsTableShowsReasonAsSummaryWithoutTooltip()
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
                                   TagCandidates = [
                                                       new TagCandidateViewData
                                                       {
                                                           Tag = "1.3.0",
                                                           Reason = "A newer tag exists",
                                                       },
                                                       new TagCandidateViewData
                                                       {
                                                           Tag = "1.4.0",
                                                           Reason = "A newer tag exists",
                                                       },
                                                   ],
                               }
                           };

            var component = testContext.Render<UpdateFindingsTable>(parameters => parameters.Add(table => table.Findings, findings)
                                                                                            .Add(table => table.EmptyText, "No findings"));

            var chips = component.FindAll("td[data-label='Tag candidates'] .mud-chip")
                                 .Select(chip => chip.TextContent.Trim())
                                 .ToList();

            Assert.IsEmpty(component.FindAll(".mud-tooltip-root"), "The table must render no tooltip wrapper");
            Assert.IsEmpty(component.FindAll("[aria-describedby]"), "No element may point to a tooltip");
            Assert.Contains("A newer tag exists", component.Find("td[data-label='Summary']").TextContent, "The summary cell must show the finding's summary as text");
            Assert.AreSequenceEqual(["1.3.0", "1.4.0"], chips, "Each candidate's tag must be a chip");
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

    /// <summary>
    /// Verify the summary and the details of a finding carry the shared message class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task UpdateFindingsTableSummaryAndDetailsCarryMessageClass()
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
                               }
                           };

            var component = testContext.Render<UpdateFindingsTable>(parameters => parameters.Add(table => table.Findings, findings)
                                                                                            .Add(table => table.EmptyText, "No findings"));
            var messages = component.FindAll("td[data-label='Summary'] .dug-message-text")
                                    .Select(element => element.TextContent.Trim())
                                    .ToList();

            Assert.AreSequenceEqual(["A newer tag exists", "Tag 1.3.0 is available"], messages, "The summary and the details must carry the message class");
        }
    }

    /// <summary>
    /// Verify only the recommended image cell of a finding may break inside a word
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task UpdateFindingsTableOnlyRecommendedCellCarriesReferenceClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = RenderFindings(testContext,
                                           new TagCandidateViewData
                                           {
                                               Tag = "1.3.0",
                                               ResolvedVersionTag = "1.3.0-alpine",
                                           });

            DetailPageAssert.AssertCellsCarryingClass(component.Find(".mud-table"), "dug-reference-text", "Recommended");
        }
    }

    /// <summary>
    /// Verify the tag candidates wrap onto further lines, as a whole and within each candidate
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task UpdateFindingsTableTagCandidatesWrapOntoFurtherLines()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = RenderFindings(testContext,
                                           new TagCandidateViewData
                                           {
                                               Tag = "1.3.0",
                                               ResolvedVersionTag = "1.3.0-alpine",
                                           },
                                           new TagCandidateViewData
                                           {
                                               Tag = "1.4.0",
                                           });

            var cell = component.Find("td[data-label='Tag candidates']");
            var outer = cell.Children.Single();
            var classes = outer.Children.Prepend(outer)
                                        .Select(element => string.Join(' ', element.ClassList.Where(name => name is "flex-row" or "flex-wrap").Order(StringComparer.Ordinal)));

            Assert.AreSequenceEqual(["flex-row flex-wrap", "flex-row flex-wrap", "flex-row flex-wrap"], classes, "The element around the candidates and each candidate's own element must be wrapping rows");
        }
    }

    /// <summary>
    /// Verify each candidate has an element of its own holding its chip and resolved version, so a line never starts with another candidate's version
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task UpdateFindingsTableResolvedVersionSharesElementWithItsChip()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = RenderFindings(testContext,
                                           new TagCandidateViewData
                                           {
                                               Tag = "2.14",
                                               ResolvedVersionTag = "2.14.3",
                                           },
                                           new TagCandidateViewData
                                           {
                                               Tag = "stable",
                                           },
                                           new TagCandidateViewData
                                           {
                                               Tag = "latest",
                                               ResolvedVersionTag = "3.0.1",
                                           });

            var lines = component.FindAll("td[data-label='Tag candidates'] .mud-chip-container")
                                 .Select(chip => string.Join('|', chip.ParentElement!.Children.Select(child => child.TextContent.Trim())))
                                 .ToList();

            Assert.AreSequenceEqual(["2.14|2.14.3", "stable", "latest|3.0.1"], lines, "The element of each chip must hold that chip and its own resolved version only");
        }
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Render the table for one finding with a recommended image and tag candidates
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="candidates">Tag candidates</param>
    /// <returns>Rendered table</returns>
    private static IRenderedComponent<UpdateFindingsTable> RenderFindings(BunitContext testContext, params TagCandidateViewData[] candidates)
    {
        var findings = new List<UpdateFindingViewData>
                       {
                           new()
                           {
                               Type = "Image update",
                               Summary = "A newer tag exists",
                               RecommendedImage = "company/api:1.3.0",
                               TagCandidates = [.. candidates],
                           }
                       };

        return testContext.Render<UpdateFindingsTable>(parameters => parameters.Add(table => table.Findings, findings)
                                                                               .Add(table => table.EmptyText, "No findings"));
    }

    #endregion // Static methods
}