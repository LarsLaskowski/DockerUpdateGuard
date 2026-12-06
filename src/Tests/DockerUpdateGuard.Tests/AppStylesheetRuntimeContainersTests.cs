using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the rules of <c>wwwroot/app.css</c> that style the runtime containers table
/// </summary>
[TestClass]
public class AppStylesheetRuntimeContainersTests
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
    /// Media context of the card layout of table rows, up to and including 960 px like MudBlazor's query
    /// </summary>
    private const string RowCardContext = "@media (max-width: 960px)";

    /// <summary>
    /// Prefix of the page's class names
    /// </summary>
    private const string Prefix = "runtime-containers-table__";

    /// <summary>
    /// Selector of MudBlazor 9.14.0's card cell rule below 960 px, which sets <c>align-items: center</c>
    /// </summary>
    private const string MudBlazorCardCell = ".mud-sm-table .mud-table-cell";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify the sparklines in the table are thin fixed-size lines
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void AppStylesheetRuntimeContainersSparklinesAreThinFixedSizeLines()
    {
        var box = GetTopLevelDeclarations(entry => entry.EndsWith($"{Prefix}sparkline", StringComparison.Ordinal) || entry.EndsWith($"{Prefix}sparkline svg", StringComparison.Ordinal));
        var line = GetTopLevelDeclarations(entry => entry.EndsWith($"{Prefix}sparkline-line", StringComparison.Ordinal));

        Assert.AreEqual("22px", box.GetValueOrDefault("height"), "The sparkline must be 22 px high");
        Assert.AreEqual("96px", box.GetValueOrDefault("max-width"), "The sparkline must be at most 96 px wide in the table");
        Assert.AreEqual("1.6", line.GetValueOrDefault("stroke-width"), "The line must be 1.6 wide");
        Assert.AreEqual("non-scaling-stroke", line.GetValueOrDefault("vector-effect"), "The line width must not scale with the box");
        Assert.AreEqual("none", line.GetValueOrDefault("fill"), "The line must have no fill");
    }

    /// <summary>
    /// Verify in a card the sparkline and its svg are as wide as the room beside the value: each card rule sets <c>max-width: 100%</c> and overrides the table rule that caps it at 96 px
    /// </summary>
    /// <param name="selector">Selector of the wrapper or of its svg</param>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow(".runtime-containers-table .runtime-containers-table__sparkline")]
    [DataRow(".runtime-containers-table .runtime-containers-table__sparkline svg")]
    public void AppStylesheetRuntimeContainersCardSparklineSpansItsWrapper(string selector)
    {
        var cardRules = GetOrderedEntries().Where(rule => rule.Context == RowCardContext && rule.Entry == selector && rule.Body.Contains("max-width", StringComparison.Ordinal))
                                           .ToList();

        Assert.HasCount(1, cardRules, $"Exactly one rule in {RowCardContext} must set the max-width of '{selector}'");

        var card = cardRules[0];
        var cardDeclarations = StylesheetReader.GetDeclarationList(card.Body).ToDictionary(declaration => declaration.Name, declaration => declaration.Value);

        Assert.AreEqual("100%", cardDeclarations.GetValueOrDefault("max-width"), $"'{selector}' must span its wrapper in a card");

        var capped = GetOrderedEntries().Where(rule => rule.Context.Length == 0 && rule.Entry == selector && rule.Body.Contains("max-width: 96px", StringComparison.Ordinal))
                                        .ToList();

        Assert.IsNotEmpty(capped, $"The table rule that caps '{selector}' at 96 px must stay at the top level");

        var beaten = capped.Where(rule => StylesheetReader.Overrides(card.Entry, card.Order, rule.Entry, rule.Order) == false)
                           .Select(rule => rule.Entry)
                           .ToList();

        Assert.IsEmpty(beaten, $"The card rule for '{selector}' must override the table cap, but does not override: {string.Join(" | ", beaten)}");
    }

    /// <summary>
    /// Verify in a card the usage cells wrap and the sparkline wrapper is never narrower than 96 px: the card query sets <c>flex-wrap: wrap</c> on the CPU, Memory and Network cells and <c>flex: 1 0 96px</c> on the wrapper, and no top-level rule sets them
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void AppStylesheetRuntimeContainersCardUsageCellsWrapNarrowSparkline()
    {
        const string cellPrefix = ".runtime-containers-table .mud-table-body .mud-table-cell.runtime-containers-table__";
        const string wrapper = ".runtime-containers-table .runtime-containers-table__sparkline";

        var cells = new[] { $"{cellPrefix}cpu", $"{cellPrefix}memory", $"{cellPrefix}network" };

        foreach (var cell in cells)
        {
            var declarations = GetDeclarations(RowCardContext, cell);

            Assert.AreEqual("wrap", declarations.GetValueOrDefault("flex-wrap"), $"The card rule of '{cell}' must set flex-wrap: wrap");
            Assert.IsEmpty(GetDeclarations(string.Empty, cell), $"No top-level rule may set anything on '{cell}'");
        }

        var wrapperCard = GetDeclarations(RowCardContext, wrapper);
        var grow = wrapperCard.GetValueOrDefault("flex-grow");
        var shrink = wrapperCard.GetValueOrDefault("flex-shrink");
        var basis = wrapperCard.GetValueOrDefault("flex-basis");
        var shorthand = wrapperCard.GetValueOrDefault("flex");
        var isShorthand = shorthand is "1 0 96px";
        var isLonghand = shorthand is null && grow == "1" && shrink == "0" && basis == "96px";

        Assert.IsTrue(isShorthand || isLonghand, $"The card rule of '{wrapper}' must set flex: 1 0 96px, but sets flex '{shorthand}', grow '{grow}', shrink '{shrink}', basis '{basis}'");
        Assert.IsEmpty(GetDeclarations(string.Empty, wrapper).Keys.Where(name => name.StartsWith("flex", StringComparison.Ordinal)).ToList(), $"No top-level rule may set a flex property on '{wrapper}'");
    }

    /// <summary>
    /// Verify the sent sparkline of the list is dashed and the received one is solid
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void AppStylesheetRuntimeContainersSentSparklineIsDashed()
    {
        var sent = GetTopLevelDeclarations(entry => entry == $".runtime-containers-table .{Prefix}sparkline-line--network-tx");
        var received = GetTopLevelDeclarations(entry => entry == $".runtime-containers-table .{Prefix}sparkline-line--network-rx");

        Assert.AreEqual("4 3", sent.GetValueOrDefault("stroke-dasharray"), "The sent sparkline must be dashed 4 3");
        Assert.IsFalse(received.ContainsKey("stroke-dasharray"), "The received sparkline must stay solid");
    }

    /// <summary>
    /// Verify a rule keeps the network value on one line
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void AppStylesheetRuntimeContainersNetworkValueDoesNotWrap()
    {
        var declarations = GetTopLevelDeclarations(entry => entry.Contains($"{Prefix}network", StringComparison.Ordinal));

        Assert.AreEqual("nowrap", declarations.GetValueOrDefault("white-space"), "A rule of the network column or value must set white-space: nowrap");
    }

    /// <summary>
    /// Verify the table-only rules sit in the media query above MudBlazor's card query and nowhere else
    /// </summary>
    /// <param name="selectorEnd">End of the selector</param>
    /// <param name="property">Property name</param>
    /// <param name="value">Property value</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow(".runtime-containers-table .mud-table-root", "min-width", "1100px")]
    [DataRow($"{Prefix}container", "width", "17.2%")]
    [DataRow($"{Prefix}instance", "width", "10.6%")]
    [DataRow($"{Prefix}cpu", "width", "9.3%")]
    [DataRow($"{Prefix}memory", "width", "10.6%")]
    [DataRow($"{Prefix}network", "width", "18.5%")]
    [DataRow($"{Prefix}update", "width", "13.9%")]
    [DataRow($"{Prefix}vulnerabilities", "width", "19.9%")]
    public void AppStylesheetRuntimeContainersTableScrollsInsidePanelFrom960Px(string selectorEnd, string property, string value)
    {
        var contexts = GetEntries().Where(rule => rule.Entry.EndsWith(selectorEnd, StringComparison.Ordinal)
                                                  && StylesheetReader.GetDeclarationList(rule.Body).Any(declaration => declaration.Name == property && declaration.Value == value))
                                   .Select(rule => rule.Context)
                                   .ToList();

        Assert.IsNotEmpty(contexts, $"A rule for '{selectorEnd}' must set {property}: {value}");
        Assert.IsTrue(contexts.All(context => context == TableContext), $"The {property} of '{selectorEnd}' must be set only inside {TableContext}");
    }

    /// <summary>
    /// Verify the cards stack the lines of the multi-line cells, with the label first
    /// </summary>
    /// <param name="column">Column class suffix</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow("container")]
    [DataRow("update")]
    [DataRow("vulnerabilities")]
    public void AppStylesheetRuntimeContainersCardCellsStackTheirLines(string column)
    {
        var declarations = GetEntries().Where(rule => rule.Context == RowCardContext && rule.Entry.EndsWith($"{Prefix}{column}", StringComparison.Ordinal))
                                       .SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body))
                                       .ToDictionary(declaration => declaration.Name, declaration => declaration.Value);

        Assert.AreEqual("column", declarations.GetValueOrDefault("flex-direction"), $"The {column} cell must stack its lines in the card");
        Assert.AreEqual("flex-start", declarations.GetValueOrDefault("align-items"), $"The {column} cell must start its lines at the label's edge");
    }

    /// <summary>
    /// Verify the rule that stacks a card cell outranks every card rule that centers cells, and MudBlazor's own card cell rule
    /// </summary>
    /// <param name="column">Column class suffix</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("container")]
    [DataRow("update")]
    [DataRow("vulnerabilities")]
    public void AppStylesheetRuntimeContainersStackedCellRulesOutrankCardCellRules(string column)
    {
        var stacked = GetEntries().Where(rule => rule.Context == RowCardContext
                                                 && rule.Entry.EndsWith($"{Prefix}{column}", StringComparison.Ordinal)
                                                 && rule.Body.Contains("flex-direction", StringComparison.Ordinal))
                                  .Select(rule => rule.Entry)
                                  .ToList();
        var competitors = GetEntries().Where(rule => rule.Context == RowCardContext
                                                     && rule.Entry.EndsWith(".mud-table-cell", StringComparison.Ordinal)
                                                     && StylesheetReader.GetDeclarationList(rule.Body).Any(declaration => declaration.Name == "align-items"))
                                      .Select(rule => rule.Entry)
                                      .Append(MudBlazorCardCell)
                                      .ToList();

        Assert.HasCount(1, stacked, $"Exactly one card rule must stack the {column} cell");

        var stackedSpecificity = StylesheetReader.GetSpecificity(stacked[0]);
        var outranked = competitors.Where(entry => stackedSpecificity.CompareTo(StylesheetReader.GetSpecificity(entry)) <= 0)
                                   .ToList();

        Assert.IsEmpty(outranked, $"'{stacked[0]}' must outrank every card cell rule that sets align-items, but does not outrank: {string.Join(" | ", outranked)}");
    }

    #endregion // Methods

    #region Helper methods

    /// <summary>
    /// Merge the declarations of the rules of one media context whose selector entry equals the given selector
    /// </summary>
    /// <param name="context">Media context, empty for the top level</param>
    /// <param name="selector">Selector entry</param>
    /// <returns>Property name to value, later rules winning</returns>
    private static Dictionary<string, string> GetDeclarations(string context, string selector)
    {
        var merged = new Dictionary<string, string>();

        foreach (var rule in GetEntries().Where(rule => rule.Context == context && rule.Entry == selector))
        {
            foreach (var (name, value) in StylesheetReader.GetDeclarationList(rule.Body))
            {
                merged[name] = value;
            }
        }

        return merged;
    }

    /// <summary>
    /// Merge the declarations of the top-level rules whose selector entry matches
    /// </summary>
    /// <param name="match">Selector entry predicate</param>
    /// <returns>Property name to value, later rules winning</returns>
    private static Dictionary<string, string> GetTopLevelDeclarations(Func<string, bool> match)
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
    /// Read every selector of every rule of the stylesheet with the rule's index in file order
    /// </summary>
    /// <returns>Selector, rule body, media context and index of the rule</returns>
    private static List<(string Entry, string Body, string Context, int Order)> GetOrderedEntries()
    {
        return [.. StylesheetReader.GetRules(StylesheetReader.ReadHostFile(StylesheetPath)).Select((rule, order) => (rule, order)).SelectMany(item => StylesheetReader.SplitTopLevel(item.rule.Selector, ',').Select(entry => (entry, item.rule.Body, item.rule.Context, item.order)))];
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