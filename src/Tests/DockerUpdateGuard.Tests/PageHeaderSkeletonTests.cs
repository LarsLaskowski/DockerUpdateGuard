using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="PageHeaderSkeleton"/>
/// </summary>
[TestClass]
public class PageHeaderSkeletonTests
{
    #region Methods

    /// <summary>
    /// Verify the header skeleton has the shape of the page header with two placeholder bars
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task PageHeaderSkeletonRendersPageHeaderShape()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<PageHeaderSkeleton>();
            var markup = component.Markup;

            Assert.HasCount(1, component.FindAll("header.dug-page-header"), "The header skeleton must render the page header element");
            Assert.DoesNotContain("hero-panel", markup, "The header skeleton must no longer render the hero panel");
            Assert.AreEqual(2, MarkupTestHelper.CountSkeletons(markup), "The header skeleton must render a title and a description bar");
        }
    }

    #endregion // Methods
}