using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="DashboardScanStripFormatter"/>
/// </summary>
[TestClass]
public class DashboardScanStripFormatterTests
{
    #region Methods

    /// <summary>
    /// Verify counts above zero are returned in the fixed status order
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void DashboardScanStripFormatterGetStatusCountsReturnsCountsAboveZeroInStatusOrder()
    {
        var scans = new List<ScanHistoryItemData>
                    {
                        CreateScan("Failed"),
                        CreateScan("Succeeded"),
                        CreateScan("Partial"),
                        CreateScan("Succeeded"),
                        CreateScan("Running"),
                        CreateScan("Succeeded"),
                        CreateScan("NotSet")
                    };

        var counts = DashboardScanStripFormatter.GetStatusCounts(scans);

        var actual = counts.Select(count => $"{count.Status}={count.Count}")
                           .ToList();

        Assert.AreSequenceEqual(new List<string>
                                {
                                    "Succeeded=3",
                                    "Running=1",
                                    "Partial=1",
                                    "Failed=1"
                                },
                                actual,
                                "Counts must follow the order succeeded, running, pending, partial, failed, skip zero counts and ignore other statuses");
    }

    /// <summary>
    /// Verify one status count text
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void DashboardScanStripFormatterFormatCountTextReturnsCountAndLowerCaseStatus()
    {
        var text = DashboardScanStripFormatter.FormatCountText(new()
                                                               {
                                                                   Status = "Succeeded",
                                                                   Count = 8
                                                               });

        Assert.AreEqual("8 succeeded",
                        text,
                        "The count text must hold the count and the lower-case status");
    }

    /// <summary>
    /// Verify the strip label joins the counts with commas
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void DashboardScanStripFormatterFormatStripLabelJoinsCountsWithCommas()
    {
        var counts = new List<DashboardScanCountData>
                     {
                         new()
                         {
                             Status = "Succeeded",
                             Count = 8
                         },
                         new()
                         {
                             Status = "Partial",
                             Count = 1
                         },
                         new()
                         {
                             Status = "Failed",
                             Count = 1
                         }
                     };

        var label = DashboardScanStripFormatter.FormatStripLabel(counts);

        Assert.AreEqual("8 succeeded, 1 partial, 1 failed",
                        label,
                        "The strip label must list the counts joined with commas");
    }

    /// <summary>
    /// Verify the segment title holds type, target, status and the UTC start
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void DashboardScanStripFormatterFormatSegmentTitleReturnsTypeTargetStatusAndUtcStart()
    {
        var scan = new ScanHistoryItemData
                   {
                       Type = "Registry scan",
                       SubjectName = "nginx:latest",
                       Status = "Failed",
                       StartedAtUtc = new DateTimeOffset(2026, 11, 14, 11, 42, 0, TimeSpan.FromHours(2))
                   };

        var title = DashboardScanStripFormatter.FormatSegmentTitle(scan);

        Assert.AreEqual("Registry scan · nginx:latest · Failed · 2026-11-14 09:42 UTC",
                        title,
                        "The segment title must hold type, target, status and the start in UTC");
    }

    /// <summary>
    /// Verify the segment title leaves out a missing target with its separator
    /// </summary>
    /// <param name="subjectName">Target</param>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow(null)]
    [DataRow("")]
    public void DashboardScanStripFormatterFormatSegmentTitleWithoutTargetLeavesOutTargetAndSeparator(string? subjectName)
    {
        var scan = new ScanHistoryItemData
                   {
                       Type = "Vulnerability refresh",
                       SubjectName = subjectName,
                       Status = "Succeeded",
                       StartedAtUtc = new DateTimeOffset(2026, 11, 14, 9, 42, 0, TimeSpan.Zero)
                   };

        var title = DashboardScanStripFormatter.FormatSegmentTitle(scan);

        Assert.AreEqual("Vulnerability refresh · Succeeded · 2026-11-14 09:42 UTC",
                        title,
                        "A run without a target must not leave a doubled separator");
    }

    /// <summary>
    /// Verify the status maps to its CSS name and unknown statuses to pending
    /// </summary>
    /// <param name="status">Status</param>
    /// <param name="expected">Expected CSS name</param>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow("Succeeded", "succeeded")]
    [DataRow("Partial", "partial")]
    [DataRow("Failed", "failed")]
    [DataRow("Running", "running")]
    [DataRow("Pending", "pending")]
    [DataRow("NotSet", "pending")]
    public void DashboardScanStripFormatterGetSegmentCssNameMapsStatus(string status, string expected)
    {
        var cssName = DashboardScanStripFormatter.GetSegmentCssName(status);

        Assert.AreEqual(expected,
                        cssName,
                        "Each known status must map to its CSS name and any other status to pending");
    }

    /// <summary>
    /// Verify the newest failed or partial run with a message is found
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void DashboardScanStripFormatterFindLatestProblemScanReturnsNewestFailedOrPartialWithMessage()
    {
        var newestWithoutMessage = CreateScan("Failed");
        var expected = CreateScan("Partial", "second run message");
        var older = CreateScan("Failed", "older message");
        var scans = new List<ScanHistoryItemData>
                    {
                        CreateScan("Succeeded", "ignored message"),
                        newestWithoutMessage,
                        expected,
                        older
                    };

        var scan = DashboardScanStripFormatter.FindLatestProblemScan(scans);

        Assert.AreSame(expected,
                       scan,
                       "The first failed or partial run with an error message must be returned");
    }

    /// <summary>
    /// Verify no problem run is returned when none has a message
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void DashboardScanStripFormatterFindLatestProblemScanWithoutMessageReturnsNull()
    {
        var scans = new List<ScanHistoryItemData>
                    {
                        CreateScan("Failed"),
                        CreateScan("Partial", string.Empty),
                        CreateScan("Succeeded", "message of a good run")
                    };

        var scan = DashboardScanStripFormatter.FindLatestProblemScan(scans);

        Assert.IsNull(scan,
                      "Failed or partial runs without a message and other runs must not be returned");
    }

    /// <summary>
    /// Verify the problem line holds target and message
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void DashboardScanStripFormatterFormatProblemScanLineWithTargetReturnsTargetAndMessage()
    {
        var scan = CreateScan("Failed", "registry unreachable");
        scan.SubjectName = "nginx:latest";

        var line = DashboardScanStripFormatter.FormatProblemScanLine(scan);

        Assert.AreEqual("nginx:latest · registry unreachable",
                        line,
                        "The problem line must hold the target and the stored message");
    }

    /// <summary>
    /// Verify the problem line of a run without a target is the message alone
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void DashboardScanStripFormatterFormatProblemScanLineWithoutTargetReturnsMessageOnly()
    {
        var scan = CreateScan("Partial", "  token expired <b>now</b>");

        var line = DashboardScanStripFormatter.FormatProblemScanLine(scan);

        Assert.AreEqual("  token expired <b>now</b>",
                        line,
                        "A run without a target must show the message as stored");
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Create a scan with a status and an optional message
    /// </summary>
    /// <param name="status">Status</param>
    /// <param name="errorMessage">Error message</param>
    /// <returns>Scan</returns>
    private static ScanHistoryItemData CreateScan(string status, string? errorMessage = null)
    {
        return new ScanHistoryItemData
               {
                   Id = Guid.NewGuid(),
                   Type = "Registry scan",
                   Status = status,
                   ErrorMessage = errorMessage
               };
    }

    #endregion // Static methods
}