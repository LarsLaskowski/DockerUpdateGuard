using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="DashboardSkeleton"/>
/// </summary>
[TestClass]
public class DashboardSkeletonTests
{
    #region Methods

    /// <summary>
    /// Verify the skeleton has the shape of the dashboard: headline, three panels and the strip
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task DashboardSkeletonRendersHeadlinePanelsAndStrip()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<DashboardSkeleton>();

            Assert.HasCount(1, component.FindAll(".dug-dashboard-skeleton__headline"), "The skeleton must render one headline placeholder");
            Assert.HasCount(3, component.FindAll(".dug-dashboard-skeleton__panel"), "The skeleton must render three panel placeholders");
            Assert.HasCount(1, component.FindAll(".dug-dashboard-skeleton__strip"), "The skeleton must render one strip placeholder");
        }
    }

    #endregion // Methods
}