using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="ListPageMetaFormatter"/>
/// </summary>
[TestClass]
public class ListPageMetaFormatterTests
{
    #region Methods

    /// <summary>
    /// Verify the My Images meta counts the images and those with at least one running container
    /// </summary>
    /// <param name="runningCounts">Linked running container count per image</param>
    /// <param name="expected">Expected meta text</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow(new[] { 0 }, "1 image · 0 running")]
    [DataRow(new[] { 3 }, "1 image · 1 running")]
    [DataRow(new[] { 0, 0 }, "2 images · 0 running")]
    [DataRow(new[] { 4, 0, 1 }, "3 images · 2 running")]
    public void ListPageMetaFormatterFormatMyImagesMetaCountsRunningImages(int[] runningCounts, string expected)
    {
        var images = runningCounts.Select(count => new ObservedImageListItemData
                                                   {
                                                       LinkedRuntimeContainerCount = count
                                                   })
                                  .ToList();

        var meta = ListPageMetaFormatter.FormatMyImagesMeta(images);

        Assert.AreEqual(expected, meta, "The meta must count images and images with a running container, in singular and plural");
    }

    /// <summary>
    /// Verify the Docker Instances meta sums the container counts of all instances
    /// </summary>
    /// <param name="containerCounts">Container count per instance</param>
    /// <param name="expected">Expected meta text</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow(new[] { 1 }, "1 instance · 1 container")]
    [DataRow(new[] { 0 }, "1 instance · 0 containers")]
    [DataRow(new[] { 0, 0 }, "2 instances · 0 containers")]
    [DataRow(new[] { 3, 2 }, "2 instances · 5 containers")]
    public void ListPageMetaFormatterFormatDockerInstancesMetaSumsContainers(int[] containerCounts, string expected)
    {
        var instances = containerCounts.Select(count => new DockerInstanceListItemData
                                                        {
                                                            RuntimeContainerCount = count
                                                        })
                                       .ToList();

        var meta = ListPageMetaFormatter.FormatDockerInstancesMeta(instances);

        Assert.AreEqual(expected, meta, "The meta must count instances and sum their containers, in singular and plural");
    }

    /// <summary>
    /// Verify the Scan History meta lists the counts above zero in the order succeeded, running, pending, partial, failed
    /// </summary>
    /// <param name="statuses">Statuses of the listed runs</param>
    /// <param name="expected">Expected meta text</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("Failed,Partial,Pending,Running,Succeeded", "1 succeeded · 1 running · 1 pending · 1 partial · 1 failed")]
    [DataRow("Failed,Succeeded,Succeeded,Partial,Succeeded,Running", "3 succeeded · 1 running · 1 partial · 1 failed")]
    [DataRow("Pending", "1 pending")]
    public void ListPageMetaFormatterFormatScanHistoryMetaListsCountsInOrder(string statuses, string expected)
    {
        var scans = CreateScans(statuses);

        var meta = ListPageMetaFormatter.FormatScanHistoryMeta(scans);

        Assert.AreEqual(expected, meta, "The meta must list the counts above zero in the fixed status order");
    }

    /// <summary>
    /// Verify runs with a status outside the five run statuses are left out of the meta
    /// </summary>
    /// <param name="statuses">Statuses of the listed runs</param>
    /// <param name="expected">Expected meta text</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("Succeeded,NotScanned,NotSet,Something else", "1 succeeded")]
    [DataRow("NotScanned", "")]
    public void ListPageMetaFormatterFormatScanHistoryMetaLeavesOutOtherStatuses(string statuses, string expected)
    {
        var scans = CreateScans(statuses);

        var meta = ListPageMetaFormatter.FormatScanHistoryMeta(scans);

        Assert.AreEqual(expected, meta, "Runs with other statuses must not appear in the meta");
    }

    /// <summary>
    /// Create runs from a comma separated list of statuses
    /// </summary>
    /// <param name="statuses">Statuses</param>
    /// <returns>Runs</returns>
    private static List<ScanHistoryItemData> CreateScans(string statuses)
    {
        return [
                   .. statuses.Split(',')
                              .Select(status => new ScanHistoryItemData
                                                {
                                                    Status = status
                                                })
               ];
    }

    #endregion // Methods
}