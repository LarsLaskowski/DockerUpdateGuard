using AngleSharp.Dom;
using AngleSharp.Html.Dom;

using Bunit;

using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.Extensions.DependencyInjection;

using MudBlazor;

using NSubstitute;

using VulnerabilitiesPage = DockerUpdateGuard.Components.Pages.Vulnerabilities;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Rendering tests for <see cref="VulnerabilitiesPage"/>
/// </summary>
[TestClass]
public class VulnerabilitiesRenderTests
{
    #region Constants

    /// <summary>
    /// Selector of the free-text filter input
    /// </summary>
    private const string FilterInput = "input[placeholder='Advisory, title or package']";

    /// <summary>
    /// Selector of the expand button of a row
    /// </summary>
    private const string ExpandButton = ".vulnerabilities-table__expand";

    /// <summary>
    /// Selector of the next-page button
    /// </summary>
    private const string NextButton = ".dug-pager button[aria-label='Next page']";

    /// <summary>
    /// Selector of the previous-page button
    /// </summary>
    private const string PreviousButton = ".dug-pager button[aria-label='Previous page']";

    /// <summary>
    /// Selector of the page-size select
    /// </summary>
    private const string PageSizeSelect = "select.dug-pager__select";

    /// <summary>
    /// Selector of the pager
    /// </summary>
    private const string Pager = ".dug-pager";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify a stored hostile reference URL renders the advisory id as plain text, never as an anchor
    /// </summary>
    /// <param name="referenceUrl">Reference URL stored on the finding</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("javascript:alert(1)")]
    [DataRow("JavaScript:alert(1)")]
    [DataRow(" javascript:alert(1)")]
    [DataRow("java\tscript:alert(1)")]
    [DataRow("data:text/html,<script>alert(1)</script>")]
    [DataRow("vbscript:msgbox(1)")]
    [DataRow("//evil.example/x")]
    [DataRow("/relative/path")]
    [DataRow("file:///etc/passwd")]
    public async Task VulnerabilitiesRenderUnsafeReferenceUrlShowsPlainIdentifier(string referenceUrl)
    {
        AdvisoryReferenceTestData.AssertTabFormIntact(referenceUrl);

        var dbContext = AdvisoryReferenceTestData.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            await AdvisoryReferenceTestData.SeedAsync(dbContext, referenceUrl).ConfigureAwait(false);

            var testContext = BlazorTestContextFactory.Create();

            await using (testContext)
            {
                testContext.Services.AddSingleton<IApplicationViewService>(AdvisoryReferenceTestData.CreateService(dbContext));

                var page = testContext.Render<VulnerabilitiesPage>();

                await page.WaitForAssertionAsync(() => Assert.HasCount(1, page.FindAll("td[data-label='Advisory']"), "The stored advisory must be listed"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

                var cell = page.Find("td[data-label='Advisory']");

                Assert.IsEmpty(cell.QuerySelectorAll("a"), $"The reference URL '{referenceUrl}' must not render an anchor");
                Assert.Contains(AdvisoryReferenceTestData.AdvisoryId, cell.TextContent, "The advisory id must stay visible as plain text");
            }
        }
    }

    /// <summary>
    /// Verify a stored https reference URL renders the advisory id as a link to it
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task VulnerabilitiesRenderHttpsReferenceUrlShowsLink()
    {
        var dbContext = AdvisoryReferenceTestData.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            await AdvisoryReferenceTestData.SeedAsync(dbContext, AdvisoryReferenceTestData.SafeReferenceUrl).ConfigureAwait(false);

            var testContext = BlazorTestContextFactory.Create();

            await using (testContext)
            {
                testContext.Services.AddSingleton<IApplicationViewService>(AdvisoryReferenceTestData.CreateService(dbContext));

                var page = testContext.Render<VulnerabilitiesPage>();

                await page.WaitForAssertionAsync(() => Assert.HasCount(1, page.FindAll("td[data-label='Advisory'] a"), "The advisory id must render as a link"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

                var link = page.Find("td[data-label='Advisory'] a");

                Assert.AreEqual(AdvisoryReferenceTestData.SafeReferenceUrl, link.GetAttribute("href"), "The link must point to the stored https URL");
                Assert.AreEqual(AdvisoryReferenceTestData.AdvisoryId, link.TextContent.Trim(), "The link text must be the advisory id");
            }
        }
    }

    /// <summary>
    /// Verify the page shows the page header without eyebrow, one panel and the labelled filters in the panel header
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task VulnerabilitiesRendersPageHeaderAndOnePanelWithFilters()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(31));

            Assert.AreEqual("Vulnerabilities", page.Find("h1.dug-page-header__title").TextContent.Trim(), "The page header must show the title");
            Assert.AreEqual("Active advisories across all images, with the images and running containers each one affects.",
                            page.Find("p.dug-page-header__description").TextContent.Trim(),
                            "The page header must show the description");
            Assert.DoesNotContain("Fleet-wide security posture", page.Markup, "The eyebrow must be gone");
            Assert.IsEmpty(page.FindAll(".page-eyebrow"), "No eyebrow element must render");
            Assert.HasCount(1, page.FindAll("section.dug-panel"), "The page must show one panel");
            Assert.AreEqual("Active advisories", page.Find("section.dug-panel h2.dug-panel__title").TextContent.Trim(), "The heading must name the panel only");
            Assert.DoesNotContain("One row per CVE", page.Markup, "The panel must have no description line");
            Assert.IsNotNull(page.Find(".dug-panel__title-group .vulnerabilities-severity .dug-severity"), "The severity bar must sit under the title");
            Assert.IsNotNull(page.Find(".dug-panel__header .dug-panel__header-content .vulnerabilities-filters"), "The filters must sit in the panel header");
            Assert.HasCount(1, page.FindAll(".vulnerabilities-filters input[placeholder='Advisory, title or package']"), "The filter field must carry its placeholder");

            var labels = page.FindAll(".vulnerabilities-filters label").Select(label => label.TextContent.Trim()).ToList();

            Assert.AreSequenceEqual(["Filter", "Severity"], labels, "The fields must carry the labels Filter and Severity");

            var options = page.FindComponents<MudSelectItem<string>>().Select(item => item.Instance.Value).ToList();

            Assert.AreSequenceEqual(["All", "Critical", "High", "Medium", "Low"], options, "The select must offer its five options");

            await page.Find(FilterInput).InputAsync("zlib").ConfigureAwait(false);

            Assert.IsNotEmpty(page.FindAll(".vulnerabilities-filters .mud-input-clear-button"), "The filter field must be clearable");
        }
    }

    /// <summary>
    /// Verify the title shows the total when no filter is set
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task VulnerabilitiesTitleCountWithoutFilterShowsTotal()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(31));

            Assert.AreEqual("Active advisories · 31", GetTitle(page), "The title must show the total without a filter");
            Assert.AreEqual("·31", RemoveSpaces(page.Find(".vulnerabilities-count").TextContent), "The count must sit in its own muted element");
        }
    }

    /// <summary>
    /// Verify the title shows the matching count of the total while a filter hides advisories and the total again when it is cleared
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task VulnerabilitiesTitleCountWithHidingFilterShowsMatchingOfTotal()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(31));

            await page.Find(FilterInput).InputAsync("zlib").ConfigureAwait(false);

            Assert.AreEqual("Active advisories · 4 of 31", GetTitle(page), "A hiding text filter must show the matching count of the total");
            Assert.HasCount(4, page.FindAll(ExpandButton), "The table must list the four matches");

            await page.Find(FilterInput).InputAsync(string.Empty).ConfigureAwait(false);

            Assert.AreEqual("Active advisories · 31", GetTitle(page), "A cleared filter must show the total again");

            await SelectSeverityAsync(page, "Critical").ConfigureAwait(false);

            Assert.AreEqual("Active advisories · 4 of 31", GetTitle(page), "A hiding severity must show the matching count of the total");
        }
    }

    /// <summary>
    /// Verify a filter that hides nothing shows the total alone
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task VulnerabilitiesTitleCountWithFilterHidingNothingShowsTotal()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(31));

            await page.Find(FilterInput).InputAsync("CVE-2026").ConfigureAwait(false);

            Assert.AreEqual("Active advisories · 31", GetTitle(page), "A filter that matches every advisory must show the total only");
        }
    }

    /// <summary>
    /// Verify the severity bar and its legend show all advisories while a filter hides some
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task VulnerabilitiesSeverityBarCountsAllAdvisoriesWhileFiltered()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(31));
            string[] expected = ["4 critical", "6 high", "8 medium", "13 low"];

            Assert.AreSequenceEqual(expected, GetLegend(page), "The legend must count every advisory once, an unknown severity as low");

            await page.Find(FilterInput).InputAsync("zlib").ConfigureAwait(false);

            Assert.HasCount(4, page.FindAll(ExpandButton), "The filter must hide advisories");
            Assert.AreSequenceEqual(expected, GetLegend(page), "The legend must not follow the filter");
        }
    }

    /// <summary>
    /// Verify each severity option lists as many advisories as its legend entry counts, an unknown severity as low
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task VulnerabilitiesSeverityFilterListsEachLegendCount()
    {
        string[] severities = ["Critical", "critical", "High", "HIGH", "Medium", "medium", "Low", "low", "NotSet", "Negligible", "7", string.Empty];
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(severities.Length, index => severities[index - 1]));
            var legend = GetLegend(page);
            var listedTotal = 0;

            Assert.HasCount(4, legend, "The legend must have one entry per option");

            foreach (var entry in legend)
            {
                listedTotal += await AssertOptionListsLegendCountAsync(page, entry, severities.Length).ConfigureAwait(false);
            }

            Assert.AreEqual(severities.Length, listedTotal, "The four options together must list every advisory once");
        }
    }

    /// <summary>
    /// Verify every row shows the severity chip in the tone of its severity and the cells of the table
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task VulnerabilitiesRowShowsSeverityChipAndCells()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var item = new VulnerabilityOverviewItemData
                       {
                           AdvisoryId = "CVE-2026-9001",
                           Title = "Heap overflow",
                           Severity = "High",
                           CvssScore = 7.5m,
                           ReferenceUrl = "https://example.com/CVE-2026-9001",
                           AffectedPackages = ["openssl", "zlib"],
                           FixedVersions = ["3.0.1"],
                           AffectedImages = [CreateImage(Guid.NewGuid(), false), CreateImage(null, false)],
                           AffectedContainerCount = 5
                       };

            var page = RenderPage(testContext, [item]);

            Assert.IsEmpty(page.FindAll("[class*='dug-rail-']"), "No element may carry a rail class");

            var severityCell = page.Find("td[data-label='Severity']");

            Assert.AreEqual("High", severityCell.QuerySelector(".dug-chip.dug-chip--high")?.TextContent.Trim(), "The severity must be a chip in the high tone");
            Assert.AreEqual("CVSS 7.5", severityCell.QuerySelector(".table-secondary")?.TextContent.Trim(), "The CVSS score must show below the chip");
            Assert.AreEqual("CVE-2026-9001", page.Find("td[data-label='Advisory'] a.table-link").TextContent.Trim(), "The advisory identifier must show");
            Assert.AreEqual("Heap overflow", page.Find("td[data-label='Advisory'] .table-secondary").TextContent.Trim(), "The title must show below the identifier");
            Assert.AreEqual("openssl, zlib", page.Find("td[data-label='Package']").TextContent.Trim(), "The packages must be joined with a comma");
            Assert.AreEqual("3.0.1", page.Find("td[data-label='Fixed version']").TextContent.Trim(), "The fixed version must show");
            Assert.AreEqual("2", page.Find("td[data-label='Affected images']").TextContent.Trim(), "The affected image count must show");
            Assert.AreEqual("5", page.Find("td[data-label='Running containers']").TextContent.Trim(), "The running container count must show");
        }
    }

    /// <summary>
    /// Verify an advisory without a known severity shows an Unknown chip in the low tone
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task VulnerabilitiesUnknownSeverityShowsUnknownLowChip()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext,
                                  [
                                      new VulnerabilityOverviewItemData
                                      {
                                          AdvisoryId = "CVE-2026-9002",
                                          Severity = "NotSet"
                                      }
                                  ]);

            var chip = page.Find("td[data-label='Severity'] .dug-chip");

            Assert.AreEqual("Unknown", chip.TextContent.Trim(), "An unknown severity must read Unknown");
            Assert.IsTrue(chip.ClassList.Contains("dug-chip--low"), "An unknown severity must use the low tone");
            Assert.AreEqual("—", page.Find("td[data-label='Package']").TextContent.Trim(), "A missing package must show a dash");
        }
    }

    /// <summary>
    /// Verify a collapsed expand button is named Show affected images and announces collapsed
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task VulnerabilitiesExpandButtonCollapsedIsNamedShowAffectedImages()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(3));

            var button = page.Find(ExpandButton);

            Assert.AreEqual("Show affected images", button.GetAttribute("aria-label"), "A collapsed button must be named Show affected images");
            Assert.AreEqual("false", button.GetAttribute("aria-expanded"), "A collapsed button must announce aria-expanded false");
            Assert.IsEmpty(page.FindAll(".vulnerabilities-table__detail"), "No detail must render while collapsed");
            Assert.IsEmpty(page.FindAll(".vulnerabilities-table__row--expanded"), "No row may carry the expanded class while collapsed");
        }
    }

    /// <summary>
    /// Verify an expanded row is named Hide affected images, shows the detail with linked and plain images and collapses again
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task VulnerabilitiesExpandButtonExpandedIsNamedHideAndShowsDetail()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var observedId = Guid.NewGuid();
            var item = new VulnerabilityOverviewItemData
                       {
                           AdvisoryId = "CVE-2026-9003",
                           Severity = "Low",
                           AffectedImages = [CreateImage(observedId, false), CreateImage(null, false, "registry.example/plain:2")]
                       };

            var page = RenderPage(testContext, [item]);

            await page.Find(ExpandButton).ClickAsync().ConfigureAwait(false);

            var button = page.Find(ExpandButton);
            var detail = page.Find("tr.vulnerabilities-table__detail");

            Assert.AreEqual("Hide affected images", button.GetAttribute("aria-label"), "An expanded button must be named Hide affected images");
            Assert.AreEqual("true", button.GetAttribute("aria-expanded"), "An expanded button must announce aria-expanded true");
            Assert.IsNotEmpty(page.FindAll("tr.vulnerabilities-table__row--expanded"), "The expanded row must carry the expanded class");
            Assert.IsNotNull(detail.QuerySelector("td.vulnerabilities-table__detail-spacer"), "The detail must start with the spacer cell");
            Assert.AreEqual("Affected images", detail.QuerySelector("td[colspan='6'] .table-secondary")?.TextContent.Trim(), "The detail must show its label");

            var link = detail.QuerySelector("td[colspan='6'] a.table-link");

            Assert.AreEqual($"/observed-images/{observedId}", link?.GetAttribute("href"), "An observed image must link to its detail page");
            Assert.AreEqual(1, detail.QuerySelectorAll("a").Length, "Only the observed image must be linked");
            Assert.Contains("registry.example/plain:2", detail.TextContent, "The other image must show as plain text");

            await page.Find(ExpandButton).ClickAsync().ConfigureAwait(false);

            Assert.AreEqual("Show affected images", page.Find(ExpandButton).GetAttribute("aria-label"), "A second activation must collapse the row");
            Assert.IsEmpty(page.FindAll("tr.vulnerabilities-table__detail"), "The detail must be gone after collapsing");
        }
    }

    /// <summary>
    /// Verify the pager is hidden at 25 matches and all 25 rows are listed
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task VulnerabilitiesPagerHiddenAtTwentyFiveMatches()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(25));

            Assert.IsEmpty(page.FindAll(Pager), "No pager must show for 25 matches");
            Assert.HasCount(25, page.FindAll(ExpandButton), "All 25 rows must be listed");
        }
    }

    /// <summary>
    /// Verify the pager shows above 25 matches with the size select, the range and only the two named buttons
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task VulnerabilitiesPagerShownAboveTwentyFiveMatchesWithTwoNamedButtons()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(31));

            var pager = page.Find(Pager);
            var sizes = pager.QuerySelectorAll("select.dug-pager__select option").Select(option => option.GetAttribute("value")).ToList();

            Assert.AreEqual("Rows per page", pager.QuerySelector("label.dug-pager__size")?.TextContent.Trim().Split('\n')[0].Trim(), "The size label must read Rows per page");
            Assert.AreSequenceEqual(["25", "50", "100"], sizes, "The size select must offer 25, 50 and 100");
            Assert.AreEqual("1–25 of 31", pager.QuerySelector(".dug-pager__range")?.TextContent.Trim(), "The range must show the first page");
            Assert.HasCount(2, pager.QuerySelectorAll("button"), "The pager must have only two buttons");
            Assert.AreEqual("true", page.Find(PreviousButton).GetAttribute("aria-disabled"), "The previous button must be marked unavailable on the first page");
            Assert.AreEqual("false", page.Find(NextButton).GetAttribute("aria-disabled"), "The next button must be marked available on the first page");
            Assert.HasCount(25, page.FindAll(ExpandButton), "The first page must list 25 rows");
        }
    }

    /// <summary>
    /// Verify the previous button is marked unavailable without the disabled attribute on the first page and the next one is available
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task VulnerabilitiesPagerFirstPageMarksPreviousUnavailable()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(31));

            var previous = page.Find(PreviousButton);
            var next = page.Find(NextButton);

            Assert.AreEqual("true", previous.GetAttribute("aria-disabled"), "The previous button must be marked unavailable on the first page");
            Assert.IsFalse(previous.HasAttribute("disabled"), "The unavailable previous button must not carry the disabled attribute, so it keeps the focus");
            Assert.AreEqual("false", next.GetAttribute("aria-disabled"), "The next button must be marked available on the first page");
            Assert.IsFalse(next.HasAttribute("disabled"), "The available next button must not carry the disabled attribute");
        }
    }

    /// <summary>
    /// Verify the next button is marked unavailable without the disabled attribute on the last page and the previous one is available
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task VulnerabilitiesPagerLastPageMarksNextUnavailable()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(31));

            await page.Find(NextButton).ClickAsync().ConfigureAwait(false);

            var previous = page.Find(PreviousButton);
            var next = page.Find(NextButton);

            Assert.AreEqual("true", next.GetAttribute("aria-disabled"), "The next button must be marked unavailable on the last page");
            Assert.IsFalse(next.HasAttribute("disabled"), "The unavailable next button must not carry the disabled attribute, so it keeps the focus");
            Assert.AreEqual("false", previous.GetAttribute("aria-disabled"), "The previous button must be marked available on the last page");
            Assert.IsFalse(previous.HasAttribute("disabled"), "The available previous button must not carry the disabled attribute");
        }
    }

    /// <summary>
    /// Verify activating the unavailable button on either end leaves the range text and the rows unchanged
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task VulnerabilitiesPagerUnavailableButtonChangesNothing()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(31));

            var firstRange = page.Find(".dug-pager__range").TextContent.Trim();
            var firstIds = GetRowIds(page);

            await page.Find(PreviousButton).ClickAsync().ConfigureAwait(false);

            Assert.AreEqual("true", page.Find(PreviousButton).GetAttribute("aria-disabled"), "The previous button must stay unavailable after it was activated on the first page");
            Assert.AreEqual(firstRange, page.Find(".dug-pager__range").TextContent.Trim(), "Activating the unavailable previous button must not change the range");
            Assert.AreSequenceEqual(firstIds, GetRowIds(page), "Activating the unavailable previous button must not change the rows");

            await page.Find(NextButton).ClickAsync().ConfigureAwait(false);

            var lastRange = page.Find(".dug-pager__range").TextContent.Trim();
            var lastIds = GetRowIds(page);

            await page.Find(NextButton).ClickAsync().ConfigureAwait(false);

            Assert.AreEqual("true", page.Find(NextButton).GetAttribute("aria-disabled"), "The next button must stay unavailable after it was activated on the last page");
            Assert.AreEqual(lastRange, page.Find(".dug-pager__range").TextContent.Trim(), "Activating the unavailable next button must not change the range");
            Assert.AreSequenceEqual(lastIds, GetRowIds(page), "Activating the unavailable next button must not change the rows");
        }
    }

    /// <summary>
    /// Verify the range text is a polite, atomic live region
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task VulnerabilitiesPagerRangeIsLiveRegion()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(31));

            var range = page.Find(".dug-pager__range");

            Assert.AreEqual("polite", range.GetAttribute("aria-live"), "The range must be announced politely when it changes");
            Assert.AreEqual("true", range.GetAttribute("aria-atomic"), "The range must be announced as a whole");
        }
    }

    /// <summary>
    /// Verify the next page shows the remaining rows and disables the next button
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task VulnerabilitiesNextPageShowsRemainingRows()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(31));

            await page.Find(NextButton).ClickAsync().ConfigureAwait(false);

            var ids = GetRowIds(page);

            Assert.HasCount(6, ids, "The second page must list the remaining six rows");
            Assert.AreEqual("CVE-2026-0026", ids[0], "The second page must start after the first 25 rows");
            Assert.AreEqual("26–31 of 31", page.Find(".dug-pager__range").TextContent.Trim(), "The range must show the second page");
            Assert.AreEqual("true", page.Find(NextButton).GetAttribute("aria-disabled"), "The next button must be marked unavailable on the last page");
            Assert.AreEqual("false", page.Find(PreviousButton).GetAttribute("aria-disabled"), "The previous button must be marked available on the last page");

            await page.Find(PreviousButton).ClickAsync().ConfigureAwait(false);

            Assert.AreEqual("1–25 of 31", page.Find(".dug-pager__range").TextContent.Trim(), "The previous button must show the first page again");
        }
    }

    /// <summary>
    /// Verify a change of the filter text on a later page shows the first page
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task VulnerabilitiesFilterChangeOnLaterPageShowsFirstPage()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(31));

            await page.Find(NextButton).ClickAsync().ConfigureAwait(false);
            await page.Find(FilterInput).InputAsync("libc").ConfigureAwait(false);

            Assert.HasCount(25, page.FindAll(ExpandButton), "A filter change must show the first page of 27 matches");
            Assert.AreEqual("1–25 of 27", page.Find(".dug-pager__range").TextContent.Trim(), "The range must show the first page of the matches");
        }
    }

    /// <summary>
    /// Verify a change of the severity on a later page shows the first page
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task VulnerabilitiesSeverityChangeOnLaterPageShowsFirstPage()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(60, index => index <= 25 ? "Medium" : "Low"));

            await page.Find(NextButton).ClickAsync().ConfigureAwait(false);
            await SelectSeverityAsync(page, "Low").ConfigureAwait(false);

            Assert.HasCount(25, page.FindAll(ExpandButton), "A severity change must show the first page of 35 matches");
            Assert.AreEqual("1–25 of 35", page.Find(".dug-pager__range").TextContent.Trim(), "The range must show the first page of the matches");
        }
    }

    /// <summary>
    /// Verify a change of the page size shows the first page with more rows and no further paging by MudBlazor
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task VulnerabilitiesPageSizeChangeShowsFirstPageWithMoreRows()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(60));

            await page.Find(NextButton).ClickAsync().ConfigureAwait(false);
            await page.Find(PageSizeSelect).ChangeAsync("50").ConfigureAwait(false);

            Assert.HasCount(50, page.FindAll(ExpandButton), "The table must list 50 rows of 60 on the first page");
            Assert.AreEqual("1–50 of 60", page.Find(".dug-pager__range").TextContent.Trim(), "The range must show the first page of 50");
            Assert.AreEqual("CVE-2026-0001", GetRowIds(page)[0], "The first page must start with the first advisory");
        }
    }

    /// <summary>
    /// Verify the page size select shows the chosen size again after a filter hid the pager
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task VulnerabilitiesPageSizeSurvivesPagerHiddenByFilter()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(60));

            await page.Find(PageSizeSelect).ChangeAsync("50").ConfigureAwait(false);
            await page.Find(FilterInput).InputAsync("CVE-2026-0001").ConfigureAwait(false);

            Assert.IsEmpty(page.FindAll(Pager), "The filter must hide the pager");

            await page.Find(FilterInput).InputAsync(string.Empty).ConfigureAwait(false);

            Assert.AreEqual("50", GetSelectedSize(page), "The select must show the chosen size again");
            Assert.HasCount(50, page.FindAll(ExpandButton), "The table must list 50 rows again");
        }
    }

    /// <summary>
    /// Verify a page size that is not offered is ignored
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task VulnerabilitiesUnlistedPageSizeIsIgnored()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(60));

            await page.Find(PageSizeSelect).ChangeAsync("30").ConfigureAwait(false);

            Assert.HasCount(25, page.FindAll(ExpandButton), "An unlisted size must leave 25 rows");

            await page.Find(PageSizeSelect).ChangeAsync("many").ConfigureAwait(false);

            Assert.HasCount(25, page.FindAll(ExpandButton), "A non-numeric size must leave 25 rows");
            Assert.AreEqual("1–25 of 60", page.Find(".dug-pager__range").TextContent.Trim(), "The range must stay on 25 rows");
        }
    }

    /// <summary>
    /// Verify the table uses the card layout below 960 px and keeps the expand button in the row
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task VulnerabilitiesRendersCardLayoutBreakpointWithExpandButton()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = RenderPage(testContext, CreateItems(3));

            Assert.IsNotEmpty(page.FindAll(".vulnerabilities-table.mud-sm-table"), "The table must use the small card breakpoint (class mud-sm-table)");
            Assert.IsEmpty(page.FindAll(".mud-md-table"), "The table must not use the medium breakpoint");
            Assert.HasCount(3, page.FindAll("tr td .vulnerabilities-table__expand"), "Every row must hold its expand button in a cell");
        }
    }

    /// <summary>
    /// Verify the advisory and severity cells group their contents in one value element
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task VulnerabilitiesAdvisoryAndSeverityCellsGroupTheirValues()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var item = new VulnerabilityOverviewItemData
                       {
                           AdvisoryId = "CVE-2026-9101",
                           Title = "Long title",
                           Severity = "Critical",
                           CvssScore = 9.8m,
                           ReferenceUrl = "https://example.com/CVE-2026-9101"
                       };

            var page = RenderPage(testContext, [item]);

            var advisory = page.FindAll("td[data-label='Advisory'] div.vulnerabilities-table__value");
            var severity = page.FindAll("td[data-label='Severity'] div.vulnerabilities-table__value");

            Assert.HasCount(1, advisory, "The advisory cell must hold one value group");
            Assert.HasCount(1, severity, "The severity cell must hold one value group");
            Assert.IsNotNull(advisory[0].QuerySelector("a.table-link"), "The advisory group must hold the link");
            Assert.AreEqual("Long title", advisory[0].QuerySelector(".table-secondary")?.TextContent.Trim(), "The advisory group must hold the title");
            Assert.IsNotNull(severity[0].QuerySelector(".dug-chip"), "The severity group must hold the chip");
            Assert.AreEqual("CVSS 9.8", severity[0].QuerySelector(".table-secondary")?.TextContent.Trim(), "The severity group must hold the CVSS line");
            Assert.IsEmpty(page.FindAll("td[data-label='Package'] div.vulnerabilities-table__value"), "Other cells must not get a value group");
        }
    }

    /// <summary>
    /// Verify the content cell of an expanded detail carries the block class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task VulnerabilitiesExpandedDetailContentCellCarriesBlockClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var item = new VulnerabilityOverviewItemData
                       {
                           AdvisoryId = "CVE-2026-9102",
                           Severity = "Low",
                           AffectedImages = [CreateImage(Guid.NewGuid(), false)]
                       };

            var page = RenderPage(testContext, [item]);

            await page.Find(ExpandButton).ClickAsync().ConfigureAwait(false);

            var content = page.Find("tr.vulnerabilities-table__detail td.vulnerabilities-table__detail-content");

            Assert.AreEqual("6", content.GetAttribute("colspan"), "The content cell must span six columns");
            Assert.IsFalse(page.Find("td.vulnerabilities-table__detail-spacer").ClassList.Contains("vulnerabilities-table__detail-content"), "The spacer must not carry the content class");
            Assert.AreEqual("Affected images", content.QuerySelector(".table-secondary")?.TextContent.Trim(), "The content cell must hold the detail label");
        }
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Create overview items: critical first, with the zlib package on the critical ones and libc on all others
    /// </summary>
    /// <param name="count">Number of items</param>
    /// <returns>Items</returns>
    private static List<VulnerabilityOverviewItemData> CreateItems(int count)
    {
        return CreateItems(count, GetDefaultSeverity);
    }

    /// <summary>
    /// Create overview items with a severity per one-based index
    /// </summary>
    /// <param name="count">Number of items</param>
    /// <param name="severityOf">Severity of the item with the one-based index</param>
    /// <returns>Items</returns>
    private static List<VulnerabilityOverviewItemData> CreateItems(int count, Func<int, string> severityOf)
    {
        return [
                   .. Enumerable.Range(1, count)
                                .Select(index => new VulnerabilityOverviewItemData
                                                 {
                                                     AdvisoryId = $"CVE-2026-{index:0000}",
                                                     Title = $"Advisory title {index}",
                                                     Severity = severityOf(index),
                                                     AffectedPackages = [severityOf(index) == "Critical" ? "zlib" : "libc"]
                                                 })
               ];
    }

    /// <summary>
    /// Get the default severity of the one-based item index: 4 critical, 6 high, 8 medium, 9 low, 4 not set, then low
    /// </summary>
    /// <param name="index">One-based index</param>
    /// <returns>Severity text</returns>
    private static string GetDefaultSeverity(int index)
    {
        return index switch
               {
                   <= 4 => "Critical",
                   <= 10 => "High",
                   <= 18 => "Medium",
                   <= 27 => "Low",
                   <= 31 => "NotSet",
                   _ => "Low"
               };
    }

    /// <summary>
    /// Create an affected image
    /// </summary>
    /// <param name="observedImageId">Observed image identifier, if any</param>
    /// <param name="isOwnImage">Whether the image is an own image</param>
    /// <param name="reference">Image reference</param>
    /// <returns>Affected image</returns>
    private static VulnerabilityOverviewAffectedImageData CreateImage(Guid? observedImageId, bool isOwnImage, string reference = "registry.example/app:1")
    {
        return new VulnerabilityOverviewAffectedImageData
               {
                   ImageVersionId = Guid.NewGuid(),
                   ImageReference = reference,
                   ObservedImageId = observedImageId,
                   IsOwnImage = isOwnImage
               };
    }

    /// <summary>
    /// Render the page with the given advisories
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="items">Advisories the view service returns</param>
    /// <returns>Rendered page</returns>
    private static IRenderedComponent<VulnerabilitiesPage> RenderPage(BunitContext testContext, IReadOnlyList<VulnerabilityOverviewItemData> items)
    {
        var viewService = Substitute.For<IApplicationViewService>();

        viewService.GetVulnerabilityOverviewAsync(Arg.Any<CancellationToken>())
                   .Returns(items);

        testContext.Services.AddSingleton(viewService);

        return testContext.Render<VulnerabilitiesPage>();
    }

    /// <summary>
    /// Pick a severity in the severity select
    /// </summary>
    /// <param name="page">Rendered page</param>
    /// <param name="severity">Severity option</param>
    /// <returns>Task</returns>
    private static async Task SelectSeverityAsync(IRenderedComponent<VulnerabilitiesPage> page, string severity)
    {
        var select = page.FindComponent<MudSelect<string>>();

        await page.InvokeAsync(() => select.Instance.ValueChanged.InvokeAsync(severity)).ConfigureAwait(false);
    }

    /// <summary>
    /// Select the option of a legend entry and assert it lists as many advisories as the entry counts
    /// </summary>
    /// <param name="page">Rendered page</param>
    /// <param name="entry">Legend entry text, the count and the name</param>
    /// <param name="total">All advisories</param>
    /// <returns>Listed row count</returns>
    private static async Task<int> AssertOptionListsLegendCountAsync(IRenderedComponent<VulnerabilitiesPage> page, string entry, int total)
    {
        var parts = entry.Split(' ');
        var count = int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
        var option = char.ToUpperInvariant(parts[1][0]) + parts[1][1..];

        await SelectSeverityAsync(page, option).ConfigureAwait(false);

        Assert.AreEqual($"· {count} of {total}", StylesheetReader.CollapseWhitespace(page.Find(".vulnerabilities-count").TextContent), $"The count text of {option} must match its legend entry");
        Assert.HasCount(count, page.FindAll(ExpandButton), $"The {option} option must list as many advisories as '{entry}' counts");

        return page.FindAll(ExpandButton).Count;
    }

    /// <summary>
    /// Get the panel title with its count
    /// </summary>
    /// <param name="page">Rendered page</param>
    /// <returns>Title text, white space collapsed</returns>
    private static string GetTitle(IRenderedComponent<VulnerabilitiesPage> page)
    {
        var title = page.Find("h2.dug-panel__title").TextContent;
        var count = page.Find(".vulnerabilities-count").TextContent;

        return StylesheetReader.CollapseWhitespace($"{title} {count}");
    }

    /// <summary>
    /// Get the legend texts of the severity bar
    /// </summary>
    /// <param name="page">Rendered page</param>
    /// <returns>Legend entries</returns>
    private static List<string> GetLegend(IRenderedComponent<VulnerabilitiesPage> page)
    {
        return [.. page.FindAll(".vulnerabilities-severity .dug-severity__legend-item").Select(entry => StylesheetReader.CollapseWhitespace(entry.TextContent))];
    }

    /// <summary>
    /// Get the advisory identifiers of the listed rows
    /// </summary>
    /// <param name="page">Rendered page</param>
    /// <returns>Identifiers in row order</returns>
    private static List<string> GetRowIds(IRenderedComponent<VulnerabilitiesPage> page)
    {
        return [
                   .. page.FindAll(ExpandButton)
                          .Select(button => button.Closest("tr")?.QuerySelector("td[data-label='Advisory'] a.table-link, td[data-label='Advisory'] .vulnerabilities-table__id")?.TextContent.Trim() ?? string.Empty)
               ];
    }

    /// <summary>
    /// Get the page size the pager's select shows
    /// </summary>
    /// <param name="page">Rendered page</param>
    /// <returns>Selected size text</returns>
    private static string? GetSelectedSize(IRenderedComponent<VulnerabilitiesPage> page)
    {
        var select = (IHtmlSelectElement)page.Find(PageSizeSelect);
        var selected = select.QuerySelectorAll("option").FirstOrDefault(option => option.HasAttribute("selected"));

        return selected?.GetAttribute("value") ?? select.Value;
    }

    /// <summary>
    /// Remove all white space of a text
    /// </summary>
    /// <param name="text">Text</param>
    /// <returns>Text without white space</returns>
    private static string RemoveSpaces(string text)
    {
        return StylesheetReader.CollapseWhitespace(text).Replace(" ", string.Empty, StringComparison.Ordinal);
    }

    #endregion // Static methods
}