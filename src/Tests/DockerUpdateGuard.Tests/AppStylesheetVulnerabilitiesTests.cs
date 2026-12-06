using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the rules of <c>wwwroot/app.css</c> that style the Vulnerabilities page
/// </summary>
[TestClass]
public class AppStylesheetVulnerabilitiesTests
{
    #region Constants

    /// <summary>
    /// Shipped stylesheet below the host project directory
    /// </summary>
    private const string StylesheetPath = "wwwroot/app.css";

    /// <summary>
    /// Media context of the card layout of table rows, which MudBlazor applies up to and including 960 px
    /// </summary>
    private const string CardContext = "@media (max-width: 960px)";

    /// <summary>
    /// Media context of the full-width filters, which ends below 960 px
    /// </summary>
    private const string FilterContext = "@media (max-width: 959.98px)";

    /// <summary>
    /// Subtle surface value
    /// </summary>
    private const string SubtleSurface = "var(--dug-surface-subtle)";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify the stylesheet has no severity rail rule in any context
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void AppStylesheetVulnerabilitiesHasNoRailRule()
    {
        var rails = GetEntries().Where(rule => rule.Entry.Contains("dug-rail-", StringComparison.Ordinal))
                                .Select(rule => rule.Entry)
                                .ToList();

        Assert.IsEmpty(rails, $"The stylesheet must have no rail rule, found: {string.Join(", ", rails)}");
    }

    /// <summary>
    /// Verify an expanded row and its detail use the subtle surface background
    /// </summary>
    /// <param name="className">Class of the row or the detail</param>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow("vulnerabilities-table__row--expanded")]
    [DataRow("vulnerabilities-table__detail")]
    public void AppStylesheetVulnerabilitiesExpandedRowAndDetailUseSubtleSurface(string className)
    {
        var backgrounds = GetEntries().Where(rule => rule.Entry.Contains(className, StringComparison.Ordinal))
                                      .SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body))
                                      .Where(declaration => declaration.Name is "background" or "background-color")
                                      .Select(declaration => declaration.Value)
                                      .ToList();

        Assert.Contains(SubtleSurface, backgrounds, $"A rule for '{className}' must set the subtle surface background");
    }

    /// <summary>
    /// Verify the filters have fixed widths from 960 px and take the full width below it
    /// </summary>
    [TestMethod]
    [TestCategory("AC8")]
    public void AppStylesheetVulnerabilitiesFiltersTakeFullWidthBelow960Pixels()
    {
        var filterRules = GetEntries().Where(rule => rule.Entry.Contains("vulnerabilities-filters", StringComparison.Ordinal))
                                      .ToList();

        var wide = filterRules.Where(rule => rule.Context != FilterContext)
                              .SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body))
                              .Select(declaration => declaration.Value)
                              .ToList();

        var narrow = filterRules.Where(rule => rule.Context == FilterContext)
                                .SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body))
                                .Where(declaration => declaration.Name == "flex-basis")
                                .Select(declaration => declaration.Value)
                                .ToList();

        Assert.Contains("260px", wide, "The filter field must be 260 px wide from 960 px");
        Assert.Contains("150px", wide, "The severity select must be 150 px wide from 960 px");
        Assert.Contains("100%", narrow, "The fields must take the full width below 960 px");
    }

    /// <summary>
    /// Verify the expand and pager buttons stay 44 by 44 px, the page select is 44 px high and a disabled pager button keeps its border and muted color
    /// </summary>
    [TestMethod]
    [TestCategory("AC8")]
    public void AppStylesheetVulnerabilitiesButtonsAreFortyFourPixels()
    {
        var expand = GetDeclarations(entry => entry.Contains("vulnerabilities-table__expand", StringComparison.Ordinal) && entry.Contains(":disabled", StringComparison.Ordinal) == false);
        var select = GetDeclarations(entry => entry.EndsWith("dug-pager__select", StringComparison.Ordinal));
        var disabled = GetDeclarations(entry => entry == ".dug-pager__button[aria-disabled=\"true\"]");
        var buttons = GetDeclarations(entry => entry == ".section-table .mud-table-body .mud-icon-button" || entry == ".dug-icon-button");

        Assert.AreEqual("44px", buttons.GetValueOrDefault("width"), "Table and pager icon buttons must be 44 px wide");
        Assert.AreEqual("44px", buttons.GetValueOrDefault("height"), "Table and pager icon buttons must be 44 px high");
        Assert.IsNotEmpty(expand, "The expand button must have a page rule");
        Assert.IsTrue(expand.GetValueOrDefault("width", "44px") == "44px" && expand.GetValueOrDefault("height", "44px") == "44px", "The expand rule must not shrink the button");
        Assert.AreEqual("none", expand.GetValueOrDefault("border"), "The expand button must have no border");
        Assert.AreEqual("44px", select.GetValueOrDefault("height"), "The page size select must be 44 px high");
        Assert.AreEqual("var(--dug-text-muted) !important", disabled.GetValueOrDefault("color"), "An unavailable pager button must be muted and the override must stay important");
        Assert.IsTrue(disabled.GetValueOrDefault("border", string.Empty).StartsWith("1px", StringComparison.Ordinal), "An unavailable pager button must keep its 1 px border");
        Assert.IsEmpty(GetEntries().Where(rule => rule.Entry.Contains("dug-pager__button:disabled", StringComparison.Ordinal)).ToList(), "No rule may name the disabled pseudo class of the pager button, the buttons are never disabled");
    }

    /// <summary>
    /// Verify the page size select shows the shared focus outline
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void AppStylesheetVulnerabilitiesPageSelectHasSharedFocusOutline()
    {
        var focus = GetDeclarations(entry => entry == ".dug-pager__select:focus-visible");

        Assert.AreEqual("2px solid var(--dug-primary)", focus.GetValueOrDefault("outline"), "The page size select must show the shared 2 px focus outline");
        Assert.AreEqual("2px", focus.GetValueOrDefault("outline-offset"), "The page size select outline must keep the shared 2 px offset");
    }

    /// <summary>
    /// Verify below 960 px the value group shrinks and sits at the end
    /// </summary>
    [TestMethod]
    [TestCategory("AC8")]
    public void AppStylesheetVulnerabilitiesCardCellsWrapLongValues()
    {
        var value = GetCardDeclarations(".vulnerabilities-table .mud-table-body .vulnerabilities-table__value");

        Assert.AreEqual("0", value.GetValueOrDefault("min-width"), "The value group must be allowed to shrink");
        Assert.AreEqual("end", value.GetValueOrDefault("text-align"), "The value group must sit at the end of the line");
    }

    /// <summary>
    /// Verify the detail content cell is a block below 960 px only, with the selector specific enough to beat the card cell rule
    /// </summary>
    [TestMethod]
    [TestCategory("AC8")]
    public void AppStylesheetVulnerabilitiesDetailContentIsBlockBelow960Pixels()
    {
        const string selector = ".vulnerabilities-table .mud-table-body .mud-table-cell.vulnerabilities-table__detail-content";

        var rules = GetEntries().Where(rule => rule.Entry == selector).ToList();

        Assert.IsNotEmpty(rules, "A rule with the four-class selector must exist");
        Assert.IsTrue(rules.All(rule => rule.Context == CardContext), "The rule must apply below 960 px only");
        Assert.AreEqual("block", GetCardDeclarations(selector).GetValueOrDefault("display"), "The detail content must be a block");
    }

    #endregion // Methods

    #region Helper methods

    /// <summary>
    /// Merge the declarations of the top-level rules whose selector entry matches
    /// </summary>
    /// <param name="match">Selector entry predicate</param>
    /// <returns>Property name to value, later rules winning</returns>
    private static Dictionary<string, string> GetDeclarations(Func<string, bool> match)
    {
        var merged = new Dictionary<string, string>();

        foreach (var rule in GetEntries().Where(rule => rule.Context.Length == 0 && match(rule.Entry)))
        {
            foreach (var (name, value) in StylesheetReader.GetDeclarationList(rule.Body))
            {
                merged[name] = value;
            }
        }

        return merged;
    }

    /// <summary>
    /// Merge the declarations of the rules with exactly the given selector entry inside the card media query
    /// </summary>
    /// <param name="selector">Selector entry</param>
    /// <returns>Property name to value, later rules winning</returns>
    private static Dictionary<string, string> GetCardDeclarations(string selector)
    {
        var merged = new Dictionary<string, string>();

        foreach (var rule in GetEntries().Where(rule => rule.Context == CardContext && rule.Entry == selector))
        {
            foreach (var (name, value) in StylesheetReader.GetDeclarationList(rule.Body))
            {
                merged[name] = value;
            }
        }

        return merged;
    }

    /// <summary>
    /// Read every selector of every rule of the stylesheet, in every media context
    /// </summary>
    /// <returns>Selector, rule body and media context</returns>
    private static List<(string Entry, string Body, string Context)> GetEntries()
    {
        return [.. StylesheetReader.GetRules(StylesheetReader.ReadHostFile(StylesheetPath)).SelectMany(rule => StylesheetReader.SplitTopLevel(rule.Selector, ',').Select(entry => (entry, rule.Body, rule.Context)))];
    }

    #endregion // Helper methods
}