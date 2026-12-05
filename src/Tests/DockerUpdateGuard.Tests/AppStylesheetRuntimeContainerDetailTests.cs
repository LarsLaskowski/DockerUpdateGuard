using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the rules of <c>wwwroot/app.css</c> that lay out the runtime container detail page
/// </summary>
[TestClass]
public class AppStylesheetRuntimeContainerDetailTests
{
    #region Constants

    /// <summary>
    /// Shipped stylesheet below the host project directory
    /// </summary>
    private const string StylesheetPath = "wwwroot/app.css";

    /// <summary>
    /// Start of the media context of the wide layout, which begins at 960 px
    /// </summary>
    private const string WideContextStart = "@media (min-width: 960";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Column templates that stack the usage cells
    /// </summary>
    private static readonly string[] _stackedColumns = ["1fr", "minmax(0, 1fr)"];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify the details column sits right of the main column from 960 px and both columns may shrink below their content
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetDetailLayoutPlacesDetailsRightFrom960Pixels()
    {
        var grid = GetDeclarations(".dug-detail", context => context.StartsWith(WideContextStart, StringComparison.Ordinal));
        var aside = GetDeclarations(".dug-detail__aside", context => context.StartsWith(WideContextStart, StringComparison.Ordinal));
        var main = GetDeclarations(".dug-detail__main", context => context.StartsWith(WideContextStart, StringComparison.Ordinal));

        Assert.AreEqual("grid", grid.GetValueOrDefault("display"), "The detail layout must be a grid from 960 px");
        Assert.AreEqual("minmax(560px, 1fr) 320px", grid.GetValueOrDefault("grid-template-columns"), "The grid must hold the main column and a 320 px details column");
        Assert.AreEqual("24px", grid.GetValueOrDefault("gap"), "The columns must be 24 px apart");
        Assert.AreEqual("2", aside.GetValueOrDefault("grid-column"), "The details column must be the second column");
        Assert.AreEqual("1", aside.GetValueOrDefault("grid-row"), "The details column must share the first row");
        Assert.AreEqual("start", aside.GetValueOrDefault("align-self"), "The details column must be top-aligned");
        Assert.AreEqual("1", main.GetValueOrDefault("grid-column"), "The main column must be the first column");
        Assert.AreEqual("1", main.GetValueOrDefault("grid-row"), "The main column must share the first row");
        Assert.AreEqual("0", GetDeclarations(".dug-detail__main", _ => true).GetValueOrDefault("min-width"), "The main column must shrink below its content");
        Assert.AreEqual("0", GetDeclarations(".dug-detail__aside", _ => true).GetValueOrDefault("min-width"), "The details column must shrink below its content");
    }

    /// <summary>
    /// Verify the usage cells form an auto-fitting grid that stacks into one column below 960 px
    /// </summary>
    [TestMethod]
    [TestCategory("AC10")]
    public void AppStylesheetUsageCellsStackBelow960Pixels()
    {
        var grid = GetDeclarations(".dug-usage", context => context.Length == 0);
        var narrow = GetDeclarations(".dug-usage", context => context.StartsWith("@media (max-width: 959", StringComparison.Ordinal) || context.StartsWith("@media (max-width: 960", StringComparison.Ordinal));

        Assert.AreEqual("grid", grid.GetValueOrDefault("display"), "The usage cells must form a grid");
        Assert.AreEqual("repeat(auto-fit, minmax(220px, 1fr))", grid.GetValueOrDefault("grid-template-columns"), "The usage cells must fit as many columns as are 220 px wide");
        Assert.Contains(narrow.GetValueOrDefault("grid-template-columns") ?? string.Empty, _stackedColumns, "The usage cells must stack below 960 px");
    }

    /// <summary>
    /// Verify the entries of the details list are separated by the inner border token
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void AppStylesheetDetailListSeparatesEntriesWithInnerBorder()
    {
        var entry = GetDeclarations(".dug-detail-list__entry", context => context.Length == 0);

        var hairlines = entry.Where(declaration => declaration.Key.StartsWith("border", StringComparison.Ordinal) && declaration.Value.Contains("var(--dug-border-inner)", StringComparison.Ordinal)).ToList();

        Assert.IsNotEmpty(hairlines, "An entry must be separated by a hairline in the inner border token");
    }

    /// <summary>
    /// Verify the lead line of a panel is muted
    /// </summary>
    [TestMethod]
    [TestCategory("AC8")]
    public void AppStylesheetPanelLeadIsMuted()
    {
        var lead = GetDeclarations(".dug-panel__lead", context => context.Length == 0);

        Assert.AreEqual("var(--dug-text-muted)", lead.GetValueOrDefault("color"), "The lead line must use the muted text color");
    }

    /// <summary>
    /// Verify the history chart is 72 px high and draws a 1.5 px line in the chart tokens over an area fill
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void AppStylesheetHistoryChartIs72PixelsHighInChartTokens()
    {
        var svg = GetDeclarations(".dug-history-chart svg", _ => true);
        var line = GetDeclarations(".dug-history-chart__line", _ => true);

        Assert.AreEqual("72px", svg.GetValueOrDefault("height"), "The history chart must be 72 px high");
        Assert.AreEqual("1.5", line.GetValueOrDefault("stroke-width"), "The history chart line must be 1.5 px wide");
        Assert.AreEqual("none", line.GetValueOrDefault("fill"), "The history chart line must not be filled");
        Assert.AreEqual("var(--dug-chart-cpu)", GetDeclarations(".dug-history-chart__line--cpu", _ => true).GetValueOrDefault("stroke"), "The CPU line must use the CPU chart token");
        Assert.AreEqual("var(--dug-chart-memory)", GetDeclarations(".dug-history-chart__line--memory", _ => true).GetValueOrDefault("stroke"), "The memory line must use the memory chart token");
        Assert.AreEqual("var(--dug-chart-net-rx)", GetDeclarations(".dug-history-chart__line--network-rx", _ => true).GetValueOrDefault("stroke"), "The received line must use the receive chart token");
        Assert.AreEqual("var(--dug-chart-net-tx)", GetDeclarations(".dug-history-chart__line--network-tx", _ => true).GetValueOrDefault("stroke"), "The sent line must use the send chart token");
        Assert.AreEqual("var(--dug-chart-cpu-fill)", GetDeclarations(".dug-history-chart__area--cpu", _ => true).GetValueOrDefault("fill"), "The CPU area must use the CPU fill token");
        Assert.AreEqual("var(--dug-chart-memory-fill)", GetDeclarations(".dug-history-chart__area--memory", _ => true).GetValueOrDefault("fill"), "The memory area must use the memory fill token");
    }

    /// <summary>
    /// Verify the sent line of the network chart is dashed and the received line is solid
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void AppStylesheetRuntimeContainerDetailSentLineIsDashed()
    {
        var sent = GetDeclarations(".dug-history-chart__line--network-tx", _ => true);
        var received = GetDeclarations(".dug-history-chart__line--network-rx", _ => true);

        Assert.AreEqual("4 3", sent.GetValueOrDefault("stroke-dasharray"), "The sent line must be dashed 4 3");
        Assert.IsFalse(received.ContainsKey("stroke-dasharray"), "The received line must stay solid");
    }

    /// <summary>
    /// Verify the legend of a network chart is a muted flex line whose swatches draw the line of their token, solid for received and dashed for sent
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void AppStylesheetRuntimeContainerDetailLegendSwatchesUseLineTokens()
    {
        var legend = GetDeclarations(".dug-history-chart__legend", _ => true);
        var item = GetDeclarations(".dug-history-chart__legend-item", _ => true);
        var swatch = GetDeclarations(".dug-history-chart__swatch", _ => true);
        var received = GetDeclarations(".dug-history-chart__swatch--network-rx", _ => true);
        var sent = GetDeclarations(".dug-history-chart__swatch--network-tx", _ => true);

        Assert.AreEqual("flex", legend.GetValueOrDefault("display"), "The legend must be a flex line");
        Assert.AreEqual("12px", legend.GetValueOrDefault("gap"), "The legend items must be 12 px apart");
        Assert.AreEqual("var(--dug-text-muted)", legend.GetValueOrDefault("color"), "The legend must use the muted text color");
        Assert.AreEqual("12px", legend.GetValueOrDefault("font-size"), "The legend must be 12 px high");
        Assert.AreEqual("inline-flex", item.GetValueOrDefault("display"), "A legend item must be an inline flex box");
        Assert.AreEqual("center", item.GetValueOrDefault("align-items"), "A legend item must center its swatch on the text");
        Assert.AreEqual("6px", item.GetValueOrDefault("gap"), "A legend item must keep its swatch 6 px from the text");
        Assert.AreEqual("inline-block", swatch.GetValueOrDefault("display"), "A swatch must be an inline block");
        Assert.AreEqual("16px", swatch.GetValueOrDefault("width"), "A swatch must be 16 px wide");
        Assert.AreEqual("0", swatch.GetValueOrDefault("height"), "A swatch must be only its top border high");
        Assert.AreEqual("2px solid var(--dug-chart-net-rx)", received.GetValueOrDefault("border-top"), "The received swatch must be a solid line of the receive token");
        Assert.AreEqual("2px dashed var(--dug-chart-net-tx)", sent.GetValueOrDefault("border-top"), "The sent swatch must be a dashed line of the send token");
    }

    #endregion // Methods

    #region Helper methods

    /// <summary>
    /// Merge the declarations of the rules whose selector entry is exactly the given one and whose media context matches
    /// </summary>
    /// <param name="selector">Selector entry</param>
    /// <param name="matchContext">Media context predicate; the context of a top-level rule is empty</param>
    /// <returns>Property name to value, later rules winning</returns>
    private static Dictionary<string, string> GetDeclarations(string selector, Func<string, bool> matchContext)
    {
        var merged = new Dictionary<string, string>();
        var rules = StylesheetReader.GetRules(StylesheetReader.ReadHostFile(StylesheetPath))
                                    .Where(rule => matchContext(rule.Context) && StylesheetReader.SplitTopLevel(rule.Selector, ',').Contains(selector));

        foreach (var rule in rules)
        {
            foreach (var (name, value) in StylesheetReader.GetDeclarationList(rule.Body))
            {
                merged[name] = value;
            }
        }

        return merged;
    }

    #endregion // Helper methods
}