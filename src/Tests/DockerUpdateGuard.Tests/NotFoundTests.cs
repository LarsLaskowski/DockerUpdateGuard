using Bunit;

using DockerUpdateGuard.Components.Pages;
using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="NotFound"/>
/// </summary>
[TestClass]
public class NotFoundTests
{
    #region Methods

    /// <summary>
    /// Verify the page shows its title and text in one message panel and the dashboard link as a secondary button, without icon or eyebrow
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task NotFoundRendersTitleTextAndSecondaryDashboardButton()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = testContext.Render<NotFound>();
            var panel = page.Find("section.dug-message-panel");
            var button = panel.QuerySelector("a.mud-button-root");

            Assert.HasCount(1, page.FindAll(".dug-message-panel"), "The page must show one message panel");
            Assert.AreEqual("Page not found", panel.QuerySelector("h1.dug-message-panel__title")?.TextContent.Trim(), "The title must stay");
            Assert.AreEqual("The requested page could not be found.", panel.QuerySelector("p.dug-message-panel__text")?.TextContent.Trim(), "The text must stay");
            Assert.AreEqual("Back to dashboard", button?.TextContent.Trim(), "The button must keep its text");
            Assert.AreEqual("/", button?.GetAttribute("href"), "The button must point to the dashboard");
            Assert.IsTrue(button?.ClassList.Contains("mud-button-outlined"), "The button must be outlined");
            Assert.IsTrue(button?.ClassList.Contains("mud-button-outlined-default"), "The button must use the default color");
            Assert.IsFalse(button?.ClassList.Contains("mud-button-filled"), "The button must not be the primary filled button");
            Assert.HasCount(1, page.FindAll("a, button"), "The page must show the dashboard button alone");
            Assert.IsEmpty(page.FindAll(".mud-icon-root, svg"), "The page must show no icon");
            Assert.DoesNotContain("Navigation", page.Markup, "The page must show no eyebrow");
            Assert.IsEmpty(page.FindAll(".empty-state-panel, .centered-panel, .section-eyebrow, .page-description"), "The page must not use the old classes");
        }
    }

    #endregion // Methods
}