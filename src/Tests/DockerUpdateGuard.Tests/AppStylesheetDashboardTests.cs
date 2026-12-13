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
    /// Verify the footer links span their panel below a divider
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void AppStylesheetDashboardFooterLinksSpanPanelBelowDivider()
    {
        var declarations = StylesheetReader.GetDeclarations(StylesheetReader.ReadHostFile(StylesheetPath), ".dug-dashboard__footer-link");

        Assert.AreEqual("flex", declarations.GetValueOrDefault("display"), "The footer link must be a block-level flex box");
        Assert.AreEqual("center", declarations.GetValueOrDefault("align-items"), "The footer link text must be centered in its hit area");
        Assert.AreEqual("46px", declarations.GetValueOrDefault("min-height"), "The footer link must be at least 46 px high");
        Assert.AreEqual("16px -20px -20px", declarations.GetValueOrDefault("margin"), "The footer link must cancel the panel body padding");
        Assert.AreEqual("0 20px", declarations.GetValueOrDefault("padding"), "The footer link must be padded 20 px at the sides");
        Assert.AreEqual("1px solid var(--dug-border)", declarations.GetValueOrDefault("border-top"), "The footer link must draw a divider above");
        Assert.AreEqual("500", declarations.GetValueOrDefault("font-weight"), "The footer link must be medium");
        Assert.AreEqual("var(--dug-link)", declarations.GetValueOrDefault("color"), "The footer link must keep the link color");
        Assert.AreEqual("13px", declarations.GetValueOrDefault("font-size"), "The footer link must keep its size");
    }

    /// <summary>
    /// Verify a footer link directly after a list has no top margin
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void AppStylesheetDashboardFooterLinkFollowsListWithoutGap()
    {
        var declarations = StylesheetReader.GetDeclarations(StylesheetReader.ReadHostFile(StylesheetPath), ".dug-dashboard__list + .dug-dashboard__footer-link");

        Assert.AreEqual("0", declarations.GetValueOrDefault("margin-top"), "The divider must follow the last row directly");
    }

    /// <summary>
    /// Verify the failed-scan line uses the text color and stands 12 px below the counts
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void AppStylesheetDashboardScanProblemLineUsesTextColor()
    {
        var declarations = StylesheetReader.GetDeclarations(StylesheetReader.ReadHostFile(StylesheetPath), ".dug-dashboard__scan-problem");

        Assert.AreEqual("var(--dug-text)", declarations.GetValueOrDefault("color"), "The problem line must use the text color");
        Assert.AreEqual("12px 0 0", declarations.GetValueOrDefault("margin"), "The problem line must stand 12 px below the counts");
    }

    /// <summary>
    /// Verify the inventory cells grow from 180 px
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void AppStylesheetDashboardInventoryCellsGrowFrom180Pixels()
    {
        var declarations = StylesheetReader.GetDeclarations(StylesheetReader.ReadHostFile(StylesheetPath), ".dug-inventory__cell");

        Assert.AreEqual("1 1 180px", declarations.GetValueOrDefault("flex"), "The inventory cells must grow from 180 px");
    }

    /// <summary>
    /// Verify the headline spacing and width
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void AppStylesheetDashboardHeadlineHasIssueSpacingAndWidth()
    {
        var declarations = StylesheetReader.GetDeclarations(StylesheetReader.ReadHostFile(StylesheetPath), ".dug-dashboard__headline");

        Assert.AreEqual("1.15", declarations.GetValueOrDefault("line-height"), "The headline line height must be 1.15");
        Assert.AreEqual("-0.025em", declarations.GetValueOrDefault("letter-spacing"), "The headline must be set tighter");
        Assert.AreEqual("860px", declarations.GetValueOrDefault("max-width"), "The headline width must be limited");
        Assert.AreEqual("var(--dug-font-display)", declarations.GetValueOrDefault("font-family"), "The headline must keep the display font");
        Assert.AreEqual("34px", declarations.GetValueOrDefault("font-size"), "The headline must keep its size");
        Assert.AreEqual("600", declarations.GetValueOrDefault("font-weight"), "The headline must keep its weight");
        Assert.AreEqual("balance", declarations.GetValueOrDefault("text-wrap"), "The headline must balance its lines");
    }

    /// <summary>
    /// Verify the columns share the width of a size container and stand in three columns from 948 px
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void AppStylesheetDashboardColumnsShareWidthFromContainerOf948Pixels()
    {
        var css = StylesheetReader.ReadHostFile(StylesheetPath);
        var page = StylesheetReader.GetDeclarations(css, ".dug-dashboard");
        var columns = StylesheetReader.GetDeclarations(css, ".dug-dashboard__columns");
        var column = StylesheetReader.GetDeclarations(css, ".dug-dashboard__column");
        var rules = StylesheetReader.GetRules(css);
        var wide = rules.Where(rule => rule.Context == "@container dug-dashboard (min-width: 948px)")
                        .ToList();
        var columnMedia = rules.Where(rule => rule.Context.StartsWith("@media", StringComparison.Ordinal)
                                              && rule.Selector.Contains(".dug-dashboard__columns", StringComparison.Ordinal))
                               .ToList();

        Assert.AreEqual("inline-size", page.GetValueOrDefault("container-type"), "The page must be a size container");
        Assert.AreEqual("dug-dashboard", page.GetValueOrDefault("container-name"), "The container must be named");
        Assert.AreEqual("minmax(0, 1fr)", columns.GetValueOrDefault("grid-template-columns"), "The columns must stack by default");
        Assert.AreEqual("24px", columns.GetValueOrDefault("gap"), "The columns must be 24 px apart");
        Assert.AreEqual("24px", column.GetValueOrDefault("gap"), "The panels of a column must be 24 px apart");
        Assert.HasCount(1, wide, "One rule must sit in the 948 px container query");
        Assert.AreEqual(".dug-dashboard__columns", wide[0].Selector, "The container rule must name the columns");
        Assert.AreEqual("repeat(3, minmax(0, 1fr))",
                        StylesheetReader.GetDeclarationList(wide[0].Body).Single(declaration => declaration.Name == "grid-template-columns").Value,
                        "The columns must share the width in three");
        Assert.IsEmpty(columnMedia, "No media rule may name the columns");
    }

    /// <summary>
    /// Verify the panel counts use the display font at 20 px
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void AppStylesheetDashboardPanelCountsUseDisplayFontAt20Pixels()
    {
        var css = StylesheetReader.ReadHostFile(StylesheetPath);
        var warning = StylesheetReader.GetDeclarations(css, ".dug-dashboard__count--warning");
        var danger = StylesheetReader.GetDeclarations(css, ".dug-dashboard__count--danger");

        Assert.AreEqual("var(--dug-font-display)", warning.GetValueOrDefault("font-family"), "The warning count must use the display font");
        Assert.AreEqual("20px", warning.GetValueOrDefault("font-size"), "The warning count must be 20 px");
        Assert.AreEqual("600", warning.GetValueOrDefault("font-weight"), "The warning count must be semibold");
        Assert.AreEqual("var(--dug-font-display)", danger.GetValueOrDefault("font-family"), "The danger count must use the display font");
        Assert.AreEqual("20px", danger.GetValueOrDefault("font-size"), "The danger count must be 20 px");
        Assert.AreEqual("600", danger.GetValueOrDefault("font-weight"), "The danger count must be semibold");
    }

    /// <summary>
    /// Verify the rows reach the panel edges and are divided only between rows
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void AppStylesheetDashboardRowsReachPanelEdgesWithDividersBetween()
    {
        var css = StylesheetReader.ReadHostFile(StylesheetPath);
        var list = StylesheetReader.GetDeclarations(css, ".dug-dashboard__list");
        var row = StylesheetReader.GetDeclarations(css, ".dug-dashboard__row");
        var between = StylesheetReader.GetDeclarations(css, ".dug-dashboard__list > li + li");

        Assert.AreEqual("0 -20px", list.GetValueOrDefault("margin"), "The list must cancel the panel padding");
        Assert.AreEqual("11px 20px", row.GetValueOrDefault("padding"), "The row must be padded 11 px by 20 px");
        Assert.IsFalse(row.ContainsKey("border-top"), "The row itself must draw no divider");
        Assert.AreEqual("1px solid var(--dug-border-inner)", between.GetValueOrDefault("border-top"), "A divider must stand between rows");
    }

    /// <summary>
    /// Verify the available tag is medium text and the detail line uses tabular figures
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void AppStylesheetDashboardAvailableTagIsMediumTextAndDetailUsesTabularFigures()
    {
        var css = StylesheetReader.ReadHostFile(StylesheetPath);
        var target = StylesheetReader.GetDeclarations(css, ".dug-dashboard__row-target");
        var detail = StylesheetReader.GetDeclarations(css, ".dug-dashboard__row-detail");

        Assert.AreEqual("var(--dug-text)", target.GetValueOrDefault("color"), "The available tag must use the text color");
        Assert.AreEqual("500", target.GetValueOrDefault("font-weight"), "The available tag must be medium");
        Assert.AreEqual("tabular-nums", detail.GetValueOrDefault("font-variant-numeric"), "The detail line must use tabular figures");
    }

    /// <summary>
    /// Verify the scan segments use the extra small radius token
    /// </summary>
    [TestMethod]
    [TestCategory("AC8")]
    public void AppStylesheetDashboardScanSegmentsUseExtraSmallRadius()
    {
        var declarations = StylesheetReader.GetDeclarations(StylesheetReader.ReadHostFile(StylesheetPath), ".dug-scan-strip__segment");

        Assert.AreEqual("var(--dug-radius-xs)", declarations.GetValueOrDefault("border-radius"), "The segments must use the extra small radius");
    }

    /// <summary>
    /// Verify the inventory cells are separated by hairlines
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetDashboardInventoryCellsAreSeparatedByHairlines()
    {
        var declarations = StylesheetReader.GetDeclarations(StylesheetReader.ReadHostFile(StylesheetPath), ".dug-inventory__cell:not(:last-child)");

        Assert.AreEqual("1px solid var(--dug-border)", declarations.GetValueOrDefault("border-right"), "A hairline must separate the inventory cells");
    }

    /// <summary>
    /// Verify the focusable dashboard elements draw the shared focus outline
    /// </summary>
    /// <param name="selector">Focus selector of the element</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow(".dug-dashboard__row:focus-visible")]
    [DataRow(".dug-dashboard__footer-link:focus-visible")]
    [DataRow(".dug-inventory__cell:focus-visible")]
    public void AppStylesheetDashboardFocusableElementsHaveSharedFocusOutline(string selector)
    {
        var declarations = StylesheetReader.GetDeclarations(StylesheetReader.ReadHostFile(StylesheetPath), selector);

        Assert.AreEqual("2px solid var(--dug-primary)", declarations.GetValueOrDefault("outline"), $"{selector} must draw the shared 2 px primary outline");
        Assert.AreEqual("2px", declarations.GetValueOrDefault("outline-offset"), $"{selector} must keep the shared 2 px outline offset");
    }

    #endregion // Methods
}