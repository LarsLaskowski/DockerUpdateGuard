using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the rules of <c>wwwroot/app.css</c> that style the connection notice
/// </summary>
[TestClass]
public class AppStylesheetConnectionNoticeTests
{
    #region Constants

    /// <summary>
    /// Shipped stylesheet below the host project directory
    /// </summary>
    private const string StylesheetPath = "wwwroot/app.css";

    /// <summary>
    /// Selector of the notice
    /// </summary>
    private const string Notice = ".connection-notice";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify the notice is invisible when the page loads and the stylesheet alone reveals it after a delay of ten seconds
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    [TestCategory("AC3")]
    public void AppStylesheetConnectionNoticeRevealsAfterTenSecondDelay()
    {
        var css = StylesheetReader.ReadHostFile(StylesheetPath);

        var notice = StylesheetReader.GetDeclarations(css, Notice);
        var keyframes = StylesheetReader.GetRuleBody(css, "@keyframes connection-notice-reveal");

        Assert.AreEqual("hidden", notice.GetValueOrDefault("visibility"), "The notice must be invisible until the delay has passed");
        Assert.AreEqual("connection-notice-reveal 0s linear 10s forwards", notice.GetValueOrDefault("animation"), "The ten seconds must sit in the delay, which the reduced-motion rule leaves alone, and the result must stay");
        Assert.AreEqual("to { visibility: visible; }", StylesheetReader.CollapseWhitespace(keyframes ?? string.Empty), "The animation must make the notice visible");
    }

    /// <summary>
    /// Verify the marker of an interactive render hides the notice, whether or not it has already shown
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void AppStylesheetConnectionNoticeHiddenWhileReadyMarkerPresent()
    {
        var css = StylesheetReader.ReadHostFile(StylesheetPath);

        var declarations = StylesheetReader.GetDeclarations(css, "body:has(.connection-ready) .connection-notice");

        Assert.AreEqual("none", declarations.GetValueOrDefault("display"), "A page with the marker must not show the notice");
    }

    /// <summary>
    /// Verify the notice and its link take the text, link and surface tokens, whose contrast is tested in both themes
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void AppStylesheetConnectionNoticeUsesTextLinkAndSurfaceTokens()
    {
        var css = StylesheetReader.ReadHostFile(StylesheetPath);

        var notice = StylesheetReader.GetDeclarations(css, Notice);
        var link = StylesheetReader.GetDeclarations(css, ".connection-notice__link");

        Assert.AreEqual("var(--dug-text)", notice.GetValueOrDefault("color"), "The text must use the text token");
        Assert.AreEqual("var(--dug-surface)", notice.GetValueOrDefault("background"), "The notice must sit on the surface token");
        Assert.AreEqual("var(--dug-link)", link.GetValueOrDefault("color"), "The link must use the link token");
    }

    /// <summary>
    /// Verify the notice takes its width from the viewport and wraps its text, so it fits 320 px without horizontal scrolling
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void AppStylesheetConnectionNoticeFitsNarrowViewport()
    {
        var css = StylesheetReader.ReadHostFile(StylesheetPath);

        var notice = StylesheetReader.GetDeclarations(css, Notice);
        var widthBinding = StylesheetReader.GetRules(css)
                                           .Where(rule => rule.Selector.Contains(Notice, StringComparison.Ordinal))
                                           .SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body))
                                           .Where(declaration => declaration.Name is "width" or "min-width" or "white-space")
                                           .Select(declaration => $"{declaration.Name}: {declaration.Value}")
                                           .ToList();

        Assert.AreEqual("fixed", notice.GetValueOrDefault("position"), "The notice must be placed against the viewport");
        Assert.AreEqual("12px", notice.GetValueOrDefault("inset-inline"), "Both sides must be bound to the viewport");
        Assert.AreEqual("640px", notice.GetValueOrDefault("max-width"), "The notice must be at most 640 px wide");
        Assert.AreEqual("anywhere", notice.GetValueOrDefault("overflow-wrap"), "Long words must wrap");
        Assert.AreEqual(string.Empty, string.Join("; ", widthBinding), "No rule of the notice may fix its width or forbid wrapping");
    }

    #endregion // Methods
}