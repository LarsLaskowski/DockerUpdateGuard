using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="MessagePanel"/>
/// </summary>
[TestClass]
public class MessagePanelTests
{
    #region Methods

    /// <summary>
    /// Verify the panel renders the title as a heading, the text below it and the content after the text, inside one panel
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task MessagePanelRendersHeadingTextAndContent()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<MessagePanel>(parameters => parameters.Add(panel => panel.Title, "Page not found")
                                                                                     .Add(panel => panel.Text, "Nothing here.")
                                                                                     .Add(panel => panel.ChildContent, (RenderFragment)(builder => builder.AddMarkupContent(0, "<a class=\"extra\" href=\"/x\">Go</a>"))));

            var body = component.Find("section.dug-panel.dug-message-panel > div.dug-panel__body");
            var title = body.QuerySelector("h1.dug-message-panel__title");
            var text = body.QuerySelector("p.dug-message-panel__text");
            var extra = body.QuerySelector("a.extra");

            Assert.HasCount(1, component.FindAll("section"), "The component must render one panel");
            Assert.AreEqual("Page not found", title?.TextContent.Trim(), "The title must be an h1");
            Assert.AreEqual("Nothing here.", text?.TextContent.Trim(), "The text must follow the title");
            Assert.AreEqual("Go", extra?.TextContent.Trim(), "The content must be rendered");
            Assert.IsLessThan(component.Markup.IndexOf("extra", StringComparison.Ordinal), component.Markup.IndexOf("dug-message-panel__text", StringComparison.Ordinal), "The content must follow the text");
            Assert.IsLessThan(component.Markup.IndexOf("dug-message-panel__text", StringComparison.Ordinal), component.Markup.IndexOf("dug-message-panel__title", StringComparison.Ordinal), "The text must follow the title");
        }
    }

    /// <summary>
    /// Verify the content is rendered inside one actions element that follows the text
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task MessagePanelRendersContentInActionsAfterText()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<MessagePanel>(parameters => parameters.Add(panel => panel.Title, "Page not found")
                                                                                     .Add(panel => panel.Text, "Nothing here.")
                                                                                     .Add(panel => panel.ChildContent, (RenderFragment)(builder => builder.AddMarkupContent(0, "<a class=\"extra\" href=\"/x\">Go</a>"))));

            var actions = component.FindAll("div.dug-panel__body > div.dug-message-panel__actions");
            var text = component.Find("div.dug-panel__body > p.dug-message-panel__text");

            Assert.HasCount(1, actions, "The content must stand in one actions element directly in the panel body");
            Assert.AreEqual("Go", actions[0].QuerySelector("a.extra")?.TextContent.Trim(), "The actions element must hold the content");
            Assert.AreSame(text.NextElementSibling, actions[0], "The actions element must directly follow the text");
        }
    }

    /// <summary>
    /// Verify the panel without content renders only the title and the text, and no icon or eyebrow
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task MessagePanelWithoutContentRendersTitleAndTextOnly()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<MessagePanel>(parameters => parameters.Add(panel => panel.Title, "Unexpected error")
                                                                                     .Add(panel => panel.Text, "Failed."));

            Assert.HasCount(1, component.FindAll("h1"), "The panel must render one heading");
            Assert.HasCount(1, component.FindAll("p"), "The panel must render one text");
            Assert.IsEmpty(component.FindAll("a, button, svg, .mud-icon-root"), "The panel must render no link, button or icon without content");
            Assert.IsEmpty(component.FindAll(".dug-message-panel__actions"), "The panel must render no actions element without content");
        }
    }

    #endregion // Methods
}