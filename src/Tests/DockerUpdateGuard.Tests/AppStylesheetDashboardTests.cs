using System.Text.RegularExpressions;

using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the dashboard rules of the shipped stylesheet <c>wwwroot/app.css</c>
/// </summary>
[TestClass]
public partial class AppStylesheetDashboardTests
{
    #region Constants

    /// <summary>
    /// Shipped stylesheet below the host project directory
    /// </summary>
    private const string StylesheetPath = "wwwroot/app.css";

    /// <summary>
    /// Time limit of the literal color pattern in milliseconds
    /// </summary>
    private const int RegexTimeoutMilliseconds = 5000;

    #endregion // Constants

    #region Static methods

    /// <summary>
    /// Match a literal color in a rule body: hex, <c>rgb()</c>, <c>rgba()</c>, <c>hsl()</c> or <c>hsla()</c>
    /// </summary>
    /// <returns>Regular expression</returns>
    [GeneratedRegex(@"#[0-9a-fA-F]{3,8}\b|rgba?\(|hsla?\(", RegexOptions.None, RegexTimeoutMilliseconds)]
    private static partial Regex CreateLiteralColorPattern();

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify each scan strip segment takes its color from a status token
    /// </summary>
    /// <param name="cssName">Segment CSS name</param>
    /// <param name="expectedToken">Expected token, or empty when only a token is required</param>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow("succeeded", "var(--dug-scan-succeeded)")]
    [DataRow("partial", "var(--dug-scan-partial)")]
    [DataRow("failed", "var(--dug-scan-failed)")]
    [DataRow("running", "")]
    public void AppStylesheetDashboardScanSegmentsUseStatusTokens(string cssName, string expectedToken)
    {
        var declarations = StylesheetReader.GetDeclarations(StylesheetReader.ReadHostFile(StylesheetPath), $".dug-scan-strip__segment--{cssName}");

        var hasBackground = declarations.TryGetValue("background", out var background) || declarations.TryGetValue("background-color", out background);

        Assert.IsTrue(hasBackground, $"The {cssName} segment must set a background");
        Assert.StartsWith("var(--dug-", background!, $"The {cssName} segment must use a --dug- token");

        if (expectedToken.Length > 0)
        {
            Assert.AreEqual(expectedToken, background, $"The {cssName} segment must use its status token");
        }
    }

    /// <summary>
    /// Verify the strip list drops the margin, padding and bullets of a list
    /// </summary>
    [TestMethod]
    [TestCategory("AC8")]
    public void AppStylesheetDashboardScanStripResetsListStyle()
    {
        var declarations = StylesheetReader.GetDeclarations(StylesheetReader.ReadHostFile(StylesheetPath), ".dug-scan-strip");

        Assert.AreEqual("0", declarations.GetValueOrDefault("margin"), "The strip must have no margin");
        Assert.AreEqual("0", declarations.GetValueOrDefault("padding"), "The strip must have no padding");
        Assert.AreEqual("none", declarations.GetValueOrDefault("list-style"), "The strip must draw no bullets");
    }

    /// <summary>
    /// Verify the pending segment is a hollow outline in the pending token
    /// </summary>
    [TestMethod]
    [TestCategory("AC8")]
    public void AppStylesheetDashboardPendingSegmentIsOutlined()
    {
        var declarations = StylesheetReader.GetDeclarations(StylesheetReader.ReadHostFile(StylesheetPath), ".dug-scan-strip__segment--pending");

        Assert.AreEqual("transparent", declarations.GetValueOrDefault("background"), "The pending segment must have no fill");
        Assert.AreEqual("inset 0 0 0 2px var(--dug-scan-pending)", declarations.GetValueOrDefault("box-shadow"), "The pending segment must be outlined by 2 px of the pending token");
    }

    /// <summary>
    /// Verify the running segment keeps the primary fill and gets an inner ring of the surface
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetDashboardRunningSegmentIsRinged()
    {
        var declarations = StylesheetReader.GetDeclarations(StylesheetReader.ReadHostFile(StylesheetPath), ".dug-scan-strip__segment--running");

        Assert.AreEqual("var(--dug-primary)", declarations.GetValueOrDefault("background"), "The running segment must keep the primary fill");
        Assert.AreEqual("inset 0 0 0 2px var(--dug-surface)", declarations.GetValueOrDefault("box-shadow"), "The running segment must carry a 2 px inner ring of the surface");
    }

    /// <summary>
    /// Verify the dashboard rules exist and use no literal colors
    /// </summary>
    [TestMethod]
    [TestCategory("AC10")]
    public void AppStylesheetDashboardRulesUseOnlyTokenColors()
    {
        var rules = StylesheetReader.GetRules(StylesheetReader.ReadHostFile(StylesheetPath))
                                    .Where(rule => rule.Selector.Contains(".dug-dashboard", StringComparison.Ordinal)
                                                   || rule.Selector.Contains(".dug-scan-strip", StringComparison.Ordinal)
                                                   || rule.Selector.Contains(".dug-inventory", StringComparison.Ordinal))
                                    .ToList();
        var literalColors = rules.Where(rule => CreateLiteralColorPattern().IsMatch(rule.Body))
                                 .Select(rule => rule.Selector)
                                 .ToList();

        Assert.IsNotEmpty(rules, "The stylesheet must hold the dashboard rules");
        Assert.IsEmpty(literalColors, $"Dashboard rules must use tokens only: {string.Join(", ", literalColors)}");
    }

    /// <summary>
    /// Verify the visually hidden helper and the headline rules exist
    /// </summary>
    /// <param name="selector">Selector</param>
    [TestMethod]
    [TestCategory("AC10")]
    [DataRow(".dug-visually-hidden")]
    [DataRow(".dug-dashboard__headline")]
    [DataRow(".dug-scan-strip")]
    [DataRow(".dug-inventory")]
    public void AppStylesheetDashboardRuleExists(string selector)
    {
        var declarations = StylesheetReader.GetDeclarations(StylesheetReader.ReadHostFile(StylesheetPath), selector);

        Assert.IsNotEmpty(declarations, $"The stylesheet must hold a rule for {selector}");
    }

    /// <summary>
    /// Verify the footer links are flex items centered in a control-high hit area
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void AppStylesheetDashboardFooterLinksAreControlHeight()
    {
        var declarations = StylesheetReader.GetDeclarations(StylesheetReader.ReadHostFile(StylesheetPath), ".dug-dashboard__footer-link");

        Assert.AreEqual("inline-flex", declarations.GetValueOrDefault("display"), "The footer link must be an inline flex box");
        Assert.AreEqual("center", declarations.GetValueOrDefault("align-items"), "The footer link text must be centered in its hit area");
        Assert.AreEqual("44px", declarations.GetValueOrDefault("min-height"), "The footer link must be at least 44 px high");
    }

    #endregion // Methods
}