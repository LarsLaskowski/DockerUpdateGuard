using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the rules of <c>wwwroot/app.css</c> that keep the reference tables of the detail pages inside their panel
/// </summary>
[TestClass]
public class AppStylesheetDetailTablesTests
{
    #region Constants

    /// <summary>
    /// Shipped stylesheet below the host project directory
    /// </summary>
    private const string StylesheetPath = "wwwroot/app.css";

    /// <summary>
    /// Media context of the table layout, which starts above MudBlazor's card query that includes 960 px
    /// </summary>
    private const string TableContext = "@media (min-width: 960.02px)";

    /// <summary>
    /// Media context of the table layout below 1200 px
    /// </summary>
    private const string NarrowContext = "@media (min-width: 960.02px) and (max-width: 1199.98px)";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify one rule outside any media query lets reference text break anywhere
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void AppStylesheetReferenceTextBreaksAnywhereAtEveryWidth()
    {
        var rules = GetRulesNaming(".dug-reference-text");

        Assert.AreSequenceEqual([" .dug-reference-text { overflow-wrap: anywhere }"], rules, "Exactly one rule, outside any media query, must let reference text break anywhere");
    }

    /// <summary>
    /// Verify the cells of every table in the main column have 6 px horizontal padding below 1200 px only, which beats the base cell padding and leaves the outer padding
    /// </summary>
    /// <param name="section">Table section, head or body</param>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("head")]
    [DataRow("body")]
    public void AppStylesheetDetailTablesNarrowPaddingKeepsOuterPadding(string section)
    {
        var css = StylesheetReader.ReadHostFile(StylesheetPath);
        var selector = $".dug-detail__main .mud-table-{section} .mud-table-cell";
        var narrow = StylesheetReader.GetContextDeclarations(css, NarrowContext, selector);
        var padded = StylesheetReader.GetEntries(css)
                                     .Where(rule => rule.Entry.StartsWith(".dug-detail__main .mud-table", StringComparison.Ordinal) && StylesheetReader.SetsPadding(rule.Body))
                                     .Select(rule => rule.Context)
                                     .Distinct()
                                     .ToList();

        Assert.AreEqual("6px", narrow.GetValueOrDefault("padding-inline"), $"Below 1200 px the {section} cells must have 6 px horizontal padding");
        Assert.AreEqual(NarrowContext, string.Join('|', padded), "Only the context below 1200 px may change the padding of the tables of the main column");
        StylesheetReader.AssertPaddingBetweenBaseAndOuter(css, NarrowContext, selector, section, TableContext);
    }

    /// <summary>
    /// Verify one rule gives a date column of a section table a minimum width without its padding above 960 px
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void AppStylesheetDateColumnHasMinimumWidthAbove960Pixels()
    {
        var rules = GetRulesNaming(".dug-date-column");

        Assert.AreSequenceEqual([$"{TableContext} .section-table .dug-date-column {{ box-sizing: content-box; min-width: 94px }}"], rules, "Exactly one rule, above 960 px, must give the date column its minimum width without its padding");
    }

    /// <summary>
    /// Verify the timestamp column counts its padding inside its width from 1200 px, also on a cell that carries the date column class
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void AppStylesheetTimestampColumnKeepsPaddingInsideItsWidth()
    {
        const string wideContext = "@media (min-width: 1200px)";
        const string selector = ".section-table .dug-timestamp-column";

        var css = StylesheetReader.ReadHostFile(StylesheetPath);
        var declarations = StylesheetReader.GetContextDeclarations(css, wideContext, selector);
        var order = StylesheetReader.GetLastOrder(css, wideContext, selector);
        var dateOrder = StylesheetReader.GetLastOrder(css, TableContext, ".section-table .dug-date-column");

        Assert.AreEqual("border-box", declarations.GetValueOrDefault("box-sizing"), "The preferred width of the timestamp column must include its padding");
        Assert.IsGreaterThan(dateOrder, order, "The timestamp rule must stand after the date column rule, which has the same specificity");
    }

    #endregion // Methods

    #region Helper methods

    /// <summary>
    /// Describe every rule of the stylesheet whose selector names a class, as media context, selector and declarations
    /// </summary>
    /// <param name="className">Class selector</param>
    /// <returns>Descriptions in file order</returns>
    private static List<string> GetRulesNaming(string className)
    {
        return [
                   .. StylesheetReader.GetEntries(StylesheetReader.ReadHostFile(StylesheetPath))
                                      .Where(rule => rule.Entry.Contains(className, StringComparison.Ordinal))
                                      .Select(rule => $"{rule.Context} {rule.Entry} {{ {string.Join("; ", StylesheetReader.GetDeclarationList(rule.Body).Select(declaration => $"{declaration.Name}: {declaration.Value}"))} }}")
               ];
    }

    #endregion // Helper methods
}