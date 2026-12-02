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

    #endregion // Methods
}