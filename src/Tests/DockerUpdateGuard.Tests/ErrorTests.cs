using Bunit;

using DockerUpdateGuard.Components.Pages;
using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="Error"/>
/// </summary>
[TestClass]
public class ErrorTests
{
    #region Methods

    /// <summary>
    /// Verify the page shows its title and text in one message panel, without icon, eyebrow, button or the old centered panel
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task ErrorRendersTitleAndTextInMessagePanel()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var page = testContext.Render<Error>();
            var panel = page.Find("section.dug-message-panel");

            Assert.HasCount(1, page.FindAll(".dug-message-panel"), "The page must show one message panel");
            Assert.AreEqual("Unexpected error", panel.QuerySelector("h1.dug-message-panel__title")?.TextContent.Trim(), "The title must stay");
            Assert.AreEqual("The current request could not be completed.", panel.QuerySelector("p.dug-message-panel__text")?.TextContent.Trim(), "The text must stay");
            Assert.IsEmpty(page.FindAll(".mud-icon-root, svg"), "The page must show no icon");
            Assert.IsEmpty(page.FindAll("a, button"), "The error page must show no link or button");
            Assert.DoesNotContain("Request failed", page.Markup, "The page must show no eyebrow");
            Assert.IsEmpty(page.FindAll(".empty-state-panel, .centered-panel, .section-eyebrow, .page-description"), "The page must not use the old classes");
        }
    }

    #endregion // Methods
}