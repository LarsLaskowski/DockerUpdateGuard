using System.Globalization;

using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the rules of <c>wwwroot/app.css</c> that style the circuit error notice
/// </summary>
[TestClass]
public class AppStylesheetCircuitErrorNoticeTests
{
    #region Constants

    /// <summary>
    /// Shipped stylesheet below the host project directory
    /// </summary>
    private const string StylesheetPath = "wwwroot/app.css";

    /// <summary>
    /// Selector of the notice
    /// </summary>
    private const string Notice = "#blazor-error-ui";

    /// <summary>
    /// Selector of the one rule that holds the revealed notice back
    /// </summary>
    private const string HidingSelector = "body:has(.connection-notice):not(:has(.connection-ready)) #blazor-error-ui";

    /// <summary>
    /// Z-index of the dialog overlay of MudBlazor
    /// </summary>
    private const int DialogOverlayZIndex = 1401;

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify the notice is not displayed until the framework sets its inline display, and no other rule overrules that
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void AppStylesheetCircuitErrorNoticeHiddenUntilFrameworkRevealsIt()
    {
        var css = StylesheetReader.ReadHostFile(StylesheetPath);

        var notice = StylesheetReader.GetDeclarations(css, Notice);
        var display = GetNoticeDeclarations(css, "display");
        var foreignVisibility = GetNoticeDeclarations(css, "visibility").Where(declaration => declaration.StartsWith($"{HidingSelector} =>", StringComparison.Ordinal) == false)
                                                                        .ToList();

        Assert.AreEqual("none", notice.GetValueOrDefault("display"), "The notice must not be displayed before the framework reveals it, and the inline style must be able to beat the rule");
        Assert.HasCount(1, display, $"No other rule naming the notice may set its display: {string.Join("; ", display)}");
        Assert.AreEqual(string.Empty, string.Join("; ", foreignVisibility), "Only the rule for a page without an interactive render may set the visibility");
    }

    /// <summary>
    /// Verify the revealed notice is invisible only on a page that holds the connection notice and lacks the marker of an interactive render
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void AppStylesheetCircuitErrorNoticeInvisibleOnlyBesideUnmarkedConnectionNotice()
    {
        var css = StylesheetReader.ReadHostFile(StylesheetPath);

        var hiding = GetNoticeDeclarations(css, "visibility", "opacity", "animation");
        var declarations = StylesheetReader.GetDeclarations(css, HidingSelector);

        Assert.AreEqual("hidden", declarations.GetValueOrDefault("visibility"), "A page with the connection notice and without the marker must not show this notice");
        Assert.AreEqual($"{HidingSelector} => visibility: hidden", string.Join("; ", hiding), "No other rule may hide or reveal the notice, so an error page, which has no connection notice, shows it");
    }

    /// <summary>
    /// Verify the notice and its link take the text, link and surface tokens and the notice has no shadow
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void AppStylesheetCircuitErrorNoticeUsesTextLinkAndSurfaceTokens()
    {
        var css = StylesheetReader.ReadHostFile(StylesheetPath);

        var notice = StylesheetReader.GetDeclarations(css, Notice);
        var link = StylesheetReader.GetDeclarations(css, $"{Notice} .reload");

        Assert.AreEqual("var(--dug-text)", notice.GetValueOrDefault("color"), "The text must use the text token");
        Assert.AreEqual("var(--dug-surface)", notice.GetValueOrDefault("background"), "The notice must sit on the surface token");
        Assert.AreEqual("none", notice.GetValueOrDefault("box-shadow"), "The shadow of the component library must be removed");
        Assert.AreEqual("var(--dug-link)", link.GetValueOrDefault("color"), "The link must use the link token");
    }

    /// <summary>
    /// Verify the notice is a centered bar at the bottom that takes its width from the viewport and wraps its text
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void AppStylesheetCircuitErrorNoticeFitsNarrowViewport()
    {
        var css = StylesheetReader.ReadHostFile(StylesheetPath);

        var notice = StylesheetReader.GetDeclarations(css, Notice);
        var widthBinding = GetNoticeDeclarations(css, "width", "min-width", "white-space");

        Assert.AreEqual("fixed", notice.GetValueOrDefault("position"), "The notice must be placed against the viewport");
        Assert.AreEqual("12px", notice.GetValueOrDefault("bottom"), "The notice must sit at the bottom of the window");
        Assert.AreEqual("12px", notice.GetValueOrDefault("inset-inline"), "Both sides must be bound to the viewport");
        Assert.AreEqual("auto", notice.GetValueOrDefault("margin-inline"), "The notice must be centered");
        Assert.AreEqual("640px", notice.GetValueOrDefault("max-width"), "The notice must be at most 640 px wide");
        Assert.AreEqual("anywhere", notice.GetValueOrDefault("overflow-wrap"), "Long words must wrap");
        Assert.AreEqual($"{Notice} => width: auto", string.Join("; ", widthBinding), "The full width of the component library must be undone, and nothing else may fix the width or forbid wrapping");
    }

    /// <summary>
    /// Verify the notice lies above the overlay of an open dialog
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void AppStylesheetCircuitErrorNoticeLiesAboveDialogOverlay()
    {
        var css = StylesheetReader.ReadHostFile(StylesheetPath);

        var notice = StylesheetReader.GetDeclarations(css, Notice);
        var isNumber = int.TryParse(notice.GetValueOrDefault("z-index"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var zIndex);

        Assert.IsTrue(isNumber, "The notice must set a numeric z-index");
        Assert.IsGreaterThan(DialogOverlayZIndex, zIndex, "The reload link must stay clickable while a dialog is open");
    }

    #endregion // Methods

    #region Helper methods

    /// <summary>
    /// Get the declarations of the given properties from every rule whose selector names the notice, those inside at-rules included
    /// </summary>
    /// <param name="css">Stylesheet text</param>
    /// <param name="properties">Property names</param>
    /// <returns>One entry per declaration: selector, property and value</returns>
    private static List<string> GetNoticeDeclarations(string css, params string[] properties)
    {
        return [
                   .. StylesheetReader.GetRules(css)
                                      .Where(rule => rule.Selector.Contains(Notice, StringComparison.Ordinal))
                                      .SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body)
                                                                          .Where(declaration => properties.Contains(declaration.Name))
                                                                          .Select(declaration => $"{rule.Selector} => {declaration.Name}: {declaration.Value}"))
               ];
    }

    #endregion // Helper methods
}