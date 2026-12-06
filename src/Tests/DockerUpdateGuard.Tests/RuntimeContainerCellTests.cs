using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="RuntimeContainerCell"/>
/// </summary>
[TestClass]
public class RuntimeContainerCellTests
{
    #region Methods

    /// <summary>
    /// Verify the cell shows the container link, the tag with its resolved version and the link to the own image
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task RuntimeContainerCellWithOwnImageShowsLinkTagAndOwnImage()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var instanceId = Guid.NewGuid();
            var observedImageId = Guid.NewGuid();
            var container = CreateContainer(instanceId, "latest", "1.2.3");

            container.LinkedObservedImageId = observedImageId;
            container.LinkedObservedImageName = "Company API";

            var component = testContext.Render<RuntimeContainerCell>(parameters => parameters.Add(cell => cell.Container, container));

            var link = component.Find("a.table-link");

            Assert.AreEqual($"/runtime-containers/{instanceId}/abc123", link.GetAttribute("href"), "The container name must link to the container detail");
            Assert.AreEqual("web", link.TextContent.Trim(), "The link must show the container name");
            Assert.AreEqual("latest (1.2.3)", component.Find("span.table-secondary").TextContent.Trim(), "The tag must show its resolved version");

            var ownImage = component.Find("a.table-secondary");

            Assert.AreEqual($"/observed-images/{observedImageId}", ownImage.GetAttribute("href"), "The own image link must point to the observed image");
            Assert.AreEqual("Own image · Company API", ownImage.TextContent.Trim(), "The own image link must show the image name");
        }
    }

    /// <summary>
    /// Verify the cell shows no own image link and only the tag when nothing is linked or resolved
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task RuntimeContainerCellWithoutOwnImageShowsNoOwnImageLink()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var container = CreateContainer(Guid.NewGuid(), "8.0", null);

            var component = testContext.Render<RuntimeContainerCell>(parameters => parameters.Add(cell => cell.Container, container));

            Assert.AreEqual("8.0", component.Find("span.table-secondary").TextContent.Trim(), "The tag must stand alone without a resolved version");
            Assert.IsEmpty(component.FindAll("a.table-secondary"), "A container without a linked image must show no own image link");
            Assert.DoesNotContain("Own image", component.Markup, "A container without a linked image must show no own image text");
        }
    }

    /// <summary>
    /// Verify the own image link falls back to a fixed name when the linked image has none
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task RuntimeContainerCellOwnImageWithoutNameShowsLinkedImage()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var container = CreateContainer(Guid.NewGuid(), "8.0", null);

            container.LinkedObservedImageId = Guid.NewGuid();
            container.LinkedObservedImageName = null;

            var component = testContext.Render<RuntimeContainerCell>(parameters => parameters.Add(cell => cell.Container, container));

            Assert.AreEqual("Own image · linked image", component.Find("a.table-secondary").TextContent.Trim(), "A nameless linked image must show the fallback name");
        }
    }

    /// <summary>
    /// Verify the container link and the own image link render the default color class, so their project classes decide the color
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [TestCategory("AC2")]
    public async Task RuntimeContainerCellLinksUseDefaultLinkColor()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var container = CreateContainer(Guid.NewGuid(), "latest", "1.2.3");

            container.LinkedObservedImageId = Guid.NewGuid();
            container.LinkedObservedImageName = "Company API";

            var component = testContext.Render<RuntimeContainerCell>(parameters => parameters.Add(cell => cell.Container, container));

            LinkColorAssert.AssertUsesDefaultColor(component.Find("a.table-link"), "container link");
            LinkColorAssert.AssertUsesDefaultColor(component.Find("a.table-secondary"), "own image link");
        }
    }

    /// <summary>
    /// Verify the own image link falls back to the fixed name when the linked image name is empty or white space
    /// </summary>
    /// <param name="name">Linked image name</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("")]
    [DataRow("   ")]
    public async Task RuntimeContainerCellOwnImageWithBlankNameShowsLinkedImage(string name)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var container = CreateContainer(Guid.NewGuid(), "8.0", null);

            container.LinkedObservedImageId = Guid.NewGuid();
            container.LinkedObservedImageName = name;

            var component = testContext.Render<RuntimeContainerCell>(parameters => parameters.Add(cell => cell.Container, container));

            Assert.AreEqual("Own image · linked image", component.Find("a.table-secondary").TextContent.Trim(), "A blank linked image name must show the fallback name");
        }
    }

    /// <summary>
    /// Create a runtime container list item
    /// </summary>
    /// <param name="instanceId">Docker instance identifier</param>
    /// <param name="currentTag">Current tag</param>
    /// <param name="resolvedVersionTag">Resolved version tag</param>
    /// <returns>Container</returns>
    private static RuntimeContainerListItemData CreateContainer(Guid instanceId, string currentTag, string? resolvedVersionTag)
    {
        return new RuntimeContainerListItemData
               {
                   DockerInstanceId = instanceId,
                   ContainerId = "abc123",
                   ContainerName = "web",
                   CurrentTag = currentTag,
                   ResolvedVersionTag = resolvedVersionTag,
               };
    }

    #endregion // Methods
}