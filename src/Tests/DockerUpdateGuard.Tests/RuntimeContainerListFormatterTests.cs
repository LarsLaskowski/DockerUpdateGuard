using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="RuntimeContainerListFormatter"/>
/// </summary>
[TestClass]
public class RuntimeContainerListFormatterTests
{
    #region Methods

    /// <summary>
    /// Verify the inventory meta text counts containers and distinct Docker instances with singular and plural nouns
    /// </summary>
    /// <param name="containerCount">Number of listed containers</param>
    /// <param name="instanceCount">Number of distinct Docker instances</param>
    /// <param name="expected">Expected meta text</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow(1, 1, "1 container on 1 Docker instance")]
    [DataRow(2, 1, "2 containers on 1 Docker instance")]
    [DataRow(23, 2, "23 containers on 2 Docker instances")]
    public void RuntimeContainerListFormatterFormatInventoryMetaUsesSingularAndPlural(int containerCount, int instanceCount, string expected)
    {
        var instanceIds = Enumerable.Range(0, instanceCount).Select(_ => Guid.NewGuid()).ToList();
        var containers = Enumerable.Range(0, containerCount)
                                   .Select(index => new RuntimeContainerListItemData
                                                    {
                                                        DockerInstanceId = instanceIds[index % instanceCount],
                                                        ContainerName = $"container-{index}"
                                                    })
                                   .ToList();

        var meta = RuntimeContainerListFormatter.FormatInventoryMeta(containers);

        Assert.AreEqual(expected, meta, "The meta text must count containers and distinct Docker instances");
    }

    /// <summary>
    /// Verify the count line lists the counts above zero in the order critical, high, medium, low, unknown
    /// </summary>
    /// <param name="critical">Critical count</param>
    /// <param name="high">High count</param>
    /// <param name="medium">Medium count</param>
    /// <param name="low">Low count</param>
    /// <param name="other">Unknown count</param>
    /// <param name="expected">Expected count line</param>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow(1, 2, 0, 0, 0, "3 active · 1 critical, 2 high")]
    [DataRow(1, 2, 3, 4, 5, "15 active · 1 critical, 2 high, 3 medium, 4 low, 5 unknown")]
    [DataRow(0, 0, 0, 0, 4, "4 active · 4 unknown")]
    [DataRow(0, 0, 0, 0, 0, "")]
    public void RuntimeContainerListFormatterFormatActiveFindingsListsCountsInSeverityOrder(int critical, int high, int medium, int low, int other, string expected)
    {
        var summary = new VulnerabilitySeveritySummaryViewData
                      {
                          CriticalCount = critical,
                          HighCount = high,
                          MediumCount = medium,
                          LowCount = low,
                          OtherCount = other,
                      };

        var line = RuntimeContainerListFormatter.FormatActiveFindings(summary);

        Assert.AreEqual(expected, line, "The count line must list the counts above zero in severity order");
    }

    /// <summary>
    /// Verify the status chip stands beside the severity chip only with active findings and a status other than Findings detected
    /// </summary>
    /// <param name="highCount">Active high findings</param>
    /// <param name="status">Vulnerability status</param>
    /// <param name="expected">Expected decision</param>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow(2, "Failed", true)]
    [DataRow(2, "Unavailable", true)]
    [DataRow(2, "No findings", true)]
    [DataRow(2, "Findings detected", false)]
    [DataRow(2, "findings detected", false)]
    [DataRow(0, "Failed", false)]
    [DataRow(0, "Findings detected", false)]
    public void RuntimeContainerListFormatterIsStatusShownBesideSeverityOnlyForOtherStatuses(int highCount, string status, bool expected)
    {
        var container = new RuntimeContainerListItemData
                        {
                            VulnerabilityStatus = status,
                            ActiveVulnerabilityFindingCount = highCount,
                            VulnerabilitySeveritySummary = new VulnerabilitySeveritySummaryViewData
                                                           {
                                                               HighCount = highCount
                                                           },
                        };

        var shown = RuntimeContainerListFormatter.IsStatusShownBesideSeverity(container);

        Assert.AreEqual(expected, shown, $"The status '{status}' with {highCount} active findings must decide the status chip as expected");
    }

    #endregion // Methods
}