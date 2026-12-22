using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="ScanHistoryTable"/>
/// </summary>
[TestClass]
public class ScanHistoryTableTests
{
    #region Methods

    /// <summary>
    /// Verify the table switches to cards below 960 px with MudBlazor's small breakpoint, so it never shows header-less cells between 960 and 1280 px
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task ScanHistoryTableSwitchesToCardsBelow960Px()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var scans = new List<ScanHistoryItemData>
                        {
                            new()
                            {
                                Status = "Succeeded",
                                TriggerSource = "Scheduled",
                                StartedAtUtc = new DateTimeOffset(2026, 3, 4, 8, 0, 0, TimeSpan.Zero),
                            }
                        };

            var component = testContext.Render<ScanHistoryTable>(parameters => parameters.Add(table => table.Scans, scans));

            DetailPageAssert.AssertSmallCardBreakpoint(component, ".mud-table.section-table");
        }
    }

    /// <summary>
    /// Verify the table shows one row per scan with status indicator, trigger, start time in UTC and error
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task ScanHistoryTableWithScansShowsRowsAndColumns()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var scans = new List<ScanHistoryItemData>
                        {
                            new()
                            {
                                Status = "Failed",
                                TriggerSource = "Manual",
                                StartedAtUtc = new DateTimeOffset(2026, 3, 5, 15, 30, 0, TimeSpan.FromHours(1)),
                                ErrorMessage = "Registry unreachable",
                            },
                            new()
                            {
                                Status = "Succeeded",
                                TriggerSource = "Scheduled",
                                StartedAtUtc = new DateTimeOffset(2026, 3, 4, 8, 0, 0, TimeSpan.Zero),
                            }
                        };

            var component = testContext.Render<ScanHistoryTable>(parameters => parameters.Add(table => table.Scans, scans));

            var headers = component.FindAll("thead th")
                                   .Select(header => header.TextContent.Trim());
            var rows = component.FindAll("tbody tr");

            Assert.AreEqual("Status,Trigger,Started,Error", string.Join(",", headers), "The table must show the four columns");
            Assert.HasCount(2, rows, "Each scan must render one row");

            ListPageAssert.AssertIndicator(rows[0].QuerySelector("td[data-label='Status']")!, "Failed", "danger");

            Assert.AreEqual("Manual", rows[0].QuerySelector("td[data-label='Trigger']")!.TextContent.Trim(), "The trigger column must show the trigger source");
            Assert.AreEqual("2026-03-05 14:30 UTC", rows[0].QuerySelector("td[data-label='Started']")!.TextContent.Trim(), "The start time must show in UTC");
            Assert.AreEqual("Registry unreachable", rows[0].QuerySelector("td[data-label='Error']")!.TextContent.Trim(), "The error column must show the error message");
            Assert.AreEqual("2026-03-04 08:00 UTC", rows[1].QuerySelector("td[data-label='Started']")!.TextContent.Trim(), "The second start time must show in UTC");
            Assert.AreEqual(string.Empty, rows[1].QuerySelector("td[data-label='Error']")!.TextContent.Trim(), "A scan without error must render an empty error cell");
        }
    }

    /// <summary>
    /// Verify the table shows no rows when there are no scans
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task ScanHistoryTableWithoutScansShowsNoRows()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<ScanHistoryTable>(parameters => parameters.Add(table => table.Scans, []));

            Assert.IsNotEmpty(component.FindAll("thead th"), "The table header must render without scans");
            Assert.IsEmpty(component.FindAll("tbody tr td"), "No data row must render without scans");
        }
    }

    /// <summary>
    /// Verify the error cell carries the shared message class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task ScanHistoryTableErrorCellCarriesMessageClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var scans = new List<ScanHistoryItemData>
                        {
                            new()
                            {
                                Status = "Failed",
                                TriggerSource = "Manual",
                                StartedAtUtc = new DateTimeOffset(2026, 3, 5, 14, 30, 0, TimeSpan.Zero),
                                ErrorMessage = "Registry unreachable",
                            }
                        };

            var component = testContext.Render<ScanHistoryTable>(parameters => parameters.Add(table => table.Scans, scans));

            var cell = component.Find("td[data-label='Error']");

            Assert.Contains("dug-message-text", cell.ClassList, "The error cell must carry the message class, so a long message wraps");
        }
    }

    /// <summary>
    /// Verify the start cell carries the timestamp column class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task ScanHistoryTableStartedCellCarriesTimestampColumnClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var scans = new List<ScanHistoryItemData>
                        {
                            new()
                            {
                                Status = "Failed",
                                TriggerSource = "Manual",
                                StartedAtUtc = new DateTimeOffset(2026, 3, 5, 14, 30, 0, TimeSpan.Zero),
                                ErrorMessage = "Registry unreachable",
                            }
                        };

            var component = testContext.Render<ScanHistoryTable>(parameters => parameters.Add(table => table.Scans, scans));

            var cell = component.Find("td[data-label='Started']");

            Assert.Contains("dug-timestamp-column", cell.ClassList, "The start cell must carry the timestamp column class, so the time stays on one line");
        }
    }

    #endregion // Methods
}