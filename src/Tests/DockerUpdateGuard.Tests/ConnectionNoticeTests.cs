using Bunit;

using DockerUpdateGuard.Components.Layout;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.AspNetCore.Http;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Rendering tests for <see cref="ConnectionNotice"/>
/// </summary>
[TestClass]
public class ConnectionNoticeTests
{
    #region Constants

    /// <summary>
    /// Selector of the notice
    /// </summary>
    private const string Notice = "div.connection-notice";

    /// <summary>
    /// Text of the notice before the link
    /// </summary>
    private const string NoticeText = "Interactive features are unavailable: the connection to the server could not be established. A reverse proxy in front of DockerUpdateGuard must forward WebSocket connections.";

    /// <summary>
    /// Text of the link
    /// </summary>
    private const string LinkText = "Reverse proxy requirements";

    /// <summary>
    /// Target of the link
    /// </summary>
    private const string LinkTarget = "https://github.com/LarsLaskowski/DockerUpdateGuard/blob/main/docs/areas/hosting.md#reverse-proxy";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify an ordinary request renders the alert with one paragraph holding the text and the link to the reverse proxy requirements
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task ConnectionNoticeOrdinaryRequestRendersAlertWithTextAndLink()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = RenderNotice(testContext);

            var notice = component.Find(Notice);
            var paragraph = component.Find($"{Notice} > p");
            var link = component.Find($"{Notice} > p > a");

            Assert.AreEqual("alert", notice.GetAttribute("role"), "The notice must be announced as an alert");
            Assert.HasCount(1, notice.Children, "The notice must hold one paragraph and nothing else");
            Assert.Contains("connection-notice__text", paragraph.ClassList, "The paragraph must carry the class the stylesheet styles");
            Assert.AreEqual($"{NoticeText} {LinkText}", StylesheetReader.CollapseWhitespace(paragraph.TextContent), "The paragraph must hold exactly the text followed by the link");
            Assert.AreEqual(LinkText, link.TextContent.Trim(), "The link must name the requirements");
            Assert.AreEqual(LinkTarget, link.GetAttribute("href"), "The link must lead to the reverse proxy section of the hosting document");
            Assert.AreEqual("noreferrer", link.GetAttribute("rel"), "The link must not send the host name of the instance as a referrer");
            Assert.IsFalse(link.HasAttribute("target"), "The link must open in the same tab");
            Assert.Contains("connection-notice__link", link.ClassList, "The link must carry the class the stylesheet colors");
        }
    }

    /// <summary>
    /// Verify the rendered notice carries no inline event handler, no style attribute and no script
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task ConnectionNoticeMarkupHasNoInlineHandlerOrStyle()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = RenderNotice(testContext);

            var elements = component.FindAll($"{Notice}, {Notice} *");
            var attributes = elements.SelectMany(element => element.Attributes)
                                     .Select(attribute => attribute.Name)
                                     .Where(name => name == "style"
                                                    || name.StartsWith("on", StringComparison.OrdinalIgnoreCase)
                                                    || name.StartsWith("blazor:on", StringComparison.OrdinalIgnoreCase))
                                     .ToList();

            Assert.IsNotEmpty(elements, "The notice must be rendered before its markup is judged");
            Assert.AreEqual(string.Empty, string.Join(", ", attributes), "The notice must carry no inline handler and no style attribute");
            Assert.IsEmpty(component.FindAll("script"), "The notice must render no script");
        }
    }

    #endregion // Methods

    #region Helper methods

    /// <summary>
    /// Render the notice for an ordinary request
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <returns>Rendered notice</returns>
    private static IRenderedComponent<ConnectionNotice> RenderNotice(BunitContext testContext)
    {
        return testContext.Render<ConnectionNotice>(parameters => parameters.AddCascadingValue<HttpContext>(new DefaultHttpContext()));
    }

    #endregion // Helper methods
}