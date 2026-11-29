using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="TableSkeleton"/>
/// </summary>
[TestClass]
public class TableSkeletonTests
{
    #region Methods

    /// <summary>
    /// Verify the table skeleton renders the requested number of row placeholders inside a panel
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task TableSkeletonRendersRequestedRowCount()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<TableSkeleton>(parameters => parameters.Add(skeleton => skeleton.Rows, 4));
            var markup = component.Markup;

            Assert.HasCount(1, component.FindAll("section.dug-panel"), "The table skeleton must render inside a panel");
            Assert.DoesNotContain("section-paper", markup, "The table skeleton must no longer render a section paper");
            Assert.AreEqual(4, MarkupTestHelper.CountSkeletons(markup), "The table skeleton must render one placeholder per requested row");
        }
    }

    /// <summary>
    /// Verify the table skeleton has the shape of the section panel
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task TableSkeletonRendersPanelShape()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<TableSkeleton>(parameters => parameters.Add(skeleton => skeleton.Rows, 3)
                                                                                      .Add(skeleton => skeleton.Title, "Overview"));

            Assert.HasCount(1, component.FindAll("section.dug-panel"), "The skeleton must render the panel element");
            Assert.HasCount(1, component.FindAll(".dug-panel__header .mud-skeleton"), "The panel header must hold the title placeholder");
            Assert.HasCount(3, component.FindAll(".dug-panel__body .mud-skeleton"), "The panel body must hold one placeholder per row");
            Assert.DoesNotContain("section-paper", component.Markup, "The skeleton must no longer render a section paper");
        }
    }

    /// <summary>
    /// Verify the table skeleton defaults to five row placeholders
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task TableSkeletonDefaultRendersFiveRows()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<TableSkeleton>();

            Assert.AreEqual(5, MarkupTestHelper.CountSkeletons(component.Markup), "The table skeleton must render five row placeholders by default");
        }
    }

    /// <summary>
    /// Verify a title adds one extra placeholder bar above the rows
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task TableSkeletonWithTitleRendersOneExtraBar()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var withoutTitle = testContext.Render<TableSkeleton>(parameters => parameters.Add(skeleton => skeleton.Rows, 3));
            var withTitle = testContext.Render<TableSkeleton>(parameters => parameters.Add(skeleton => skeleton.Rows, 3)
                                                                                      .Add(skeleton => skeleton.Title, "Overview"));

            Assert.AreEqual(3, MarkupTestHelper.CountSkeletons(withoutTitle.Markup), "Without a title only the row placeholders must render");
            Assert.AreEqual(4, MarkupTestHelper.CountSkeletons(withTitle.Markup), "A title must add exactly one placeholder bar above the rows");
        }
    }

    /// <summary>
    /// Verify the embedded variant renders the row placeholders without the surrounding panel
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task TableSkeletonEmbeddedOmitsPanel()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<TableSkeleton>(parameters => parameters.Add(skeleton => skeleton.Embedded, true));
            var markup = component.Markup;

            Assert.DoesNotContain("section-paper", markup, "The embedded table skeleton must not render a section paper");
            Assert.DoesNotContain("dug-panel", markup, "The embedded table skeleton must not render the surrounding panel");
            Assert.AreEqual(5, MarkupTestHelper.CountSkeletons(markup), "The embedded table skeleton must still render its row placeholders");
        }
    }

    #endregion // Methods
}