using Bunit;

using DockerUpdateGuard.Components.Layout;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Rendering tests for <see cref="CircuitErrorNotice"/>
/// </summary>
[TestClass]
public class CircuitErrorNoticeTests
{
    #region Constants

    /// <summary>
    /// Selector of the notice
    /// </summary>
    private const string Notice = "div#blazor-error-ui";

    /// <summary>
    /// Text of the notice before the link
    /// </summary>
    private const string NoticeText = "An unexpected error has ended the connection to the server. Controls on this page may no longer react until it is reloaded.";

    /// <summary>
    /// Text of the link
    /// </summary>
    private const string LinkText = "Reload page";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify every request, those re-executed for an error page included, renders the alert with one paragraph holding the text and the reload link, and no close button
    /// </summary>
    /// <param name="request">Kind of request</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [TestCategory("AC2")]
    [TestCategory("AC3")]
    [DataRow("ordinary")]
    [DataRow("exception")]
    [DataRow("notFound")]
    public async Task CircuitErrorNoticeRendersAlertWithTextAndReloadLink(string request)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = RenderNotice(testContext, CreateHttpContext(request));

            Assert.HasCount(1, component.FindAll(Notice), "The page must hold exactly one element the framework can reveal");

            var notice = component.Find(Notice);

            Assert.AreEqual("alert", notice.GetAttribute("role"), "The notice must be announced as an alert");
            Assert.HasCount(1, notice.Children, "The notice must hold one paragraph and nothing else");
            Assert.AreEqual($"{NoticeText} {LinkText}", StylesheetReader.CollapseWhitespace(notice.TextContent), "The notice must hold exactly the text followed by the link, and nothing of the error");
            Assert.HasCount(1, component.FindAll($"{Notice} > p.circuit-error-notice__text"), "The paragraph must carry the class the stylesheet styles");
            Assert.HasCount(1, component.FindAll($"{Notice} > p > a"), "The paragraph must hold the link");
            Assert.IsEmpty(component.FindAll("button, .dismiss"), "The notice must have no close button");

            var link = component.Find($"{Notice} > p > a");

            Assert.AreEqual(LinkText, link.TextContent.Trim(), "The link must name the action");
            Assert.Contains("reload", link.ClassList, "The framework wires the reload to the class");
            Assert.AreEqual(".", link.GetAttribute("href"), "Without the framework's handler the link must still lead to a page");
            Assert.IsFalse(link.HasAttribute("target"), "The link must open in the same tab");
        }
    }

    /// <summary>
    /// Verify the rendered notice carries no inline event handler, no style attribute and no script
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task CircuitErrorNoticeMarkupHasNoInlineHandlerOrStyle()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = RenderNotice(testContext, new DefaultHttpContext());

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
    /// Create the HTTP context of a request
    /// </summary>
    /// <param name="request">Kind of request: <c>ordinary</c>, <c>exception</c> or <c>notFound</c></param>
    /// <returns>HTTP context</returns>
    private static DefaultHttpContext CreateHttpContext(string request)
    {
        var httpContext = new DefaultHttpContext();

        if (request == "exception")
        {
            httpContext.Features.Set<IExceptionHandlerFeature>(new ExceptionHandlerFeature
                                                               {
                                                                   Error = new InvalidOperationException("Failure of the first execution")
                                                               });
        }

        if (request == "notFound")
        {
            httpContext.Features.Set<IStatusCodeReExecuteFeature>(new StatusCodeReExecuteFeature
                                                                  {
                                                                      OriginalPath = "/unknown"
                                                                  });
        }

        return httpContext;
    }

    /// <summary>
    /// Render the notice for a request
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="httpContext">HTTP context of the request</param>
    /// <returns>Rendered notice</returns>
    private static IRenderedComponent<CircuitErrorNotice> RenderNotice(BunitContext testContext, HttpContext httpContext)
    {
        return testContext.Render<CircuitErrorNotice>(parameters => parameters.AddCascadingValue(httpContext));
    }

    #endregion // Helper methods
}