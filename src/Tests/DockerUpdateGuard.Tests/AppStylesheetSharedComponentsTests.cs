using System.Globalization;
using System.Text.RegularExpressions;

using Bunit;

using DockerUpdateGuard.Tests.Helper;

using MudBlazor;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the rules of <c>wwwroot/app.css</c> that style the shared components (chip, status indicator, severity bar, page header, section panel), the global table style and the global button and field style of the flat refresh
/// </summary>
[TestClass]
public class AppStylesheetSharedComponentsTests
{
    #region Constants

    /// <summary>
    /// Shipped stylesheet below the host project directory
    /// </summary>
    private const string StylesheetPath = "wwwroot/app.css";

    /// <summary>
    /// Value of a panel's hairline border
    /// </summary>
    private const string HairlineBorder = "1px solid var(--dug-border)";

    /// <summary>
    /// Media context of the card layout of table rows, up to and including 960 px like MudBlazor's query
    /// </summary>
    private const string RowCardContext = "@media (max-width: 960px)";

    /// <summary>
    /// Media context of the table layout of wide screens
    /// </summary>
    private const string WideContext = "@media (min-width: 960.02px)";

    /// <summary>
    /// Former media context of the card layout, which ended below MudBlazor's query at 960 px
    /// </summary>
    private const string OldCardContext = "@media (max-width: 959.98px)";

    /// <summary>
    /// Former media context of the table layout, which started at 960 px where MudBlazor still shows cards
    /// </summary>
    private const string OldTableContext = "@media (min-width: 960px)";

    /// <summary>
    /// Pseudo class a rule needs so that a disabled button keeps MudBlazor's disabled look
    /// </summary>
    private const string EnabledOnly = ":not(:disabled)";

    /// <summary>
    /// Selector prefix of the icon buttons in table body rows
    /// </summary>
    private const string RowIconButton = ".section-table .mud-table-body .mud-icon-button";

    /// <summary>
    /// Selector of the table container of a flush panel
    /// </summary>
    private const string FlushContainerSelector = ".dug-panel--flush .section-table .mud-table-container";

    /// <summary>
    /// Selector of MudBlazor 9.14.0's table container rule, which precedes the stylesheet
    /// </summary>
    private const string MudBlazorTableContainer = ".mud-table-container";

    /// <summary>
    /// Selector prefix of the icon buttons that carry the shared class
    /// </summary>
    private const string SharedIconButton = ".dug-icon-button";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Severity names of the segment classes
    /// </summary>
    private static readonly string[] _severities = ["critical", "high", "medium", "low"];

    /// <summary>
    /// Selectors of the floating label of a field that is shrunk, focused or autofilled
    /// </summary>
    private static readonly string[] _shrunkLabelSelectors = [
                                                                 ".mud-shrink ~ label.mud-input-label.mud-input-label-inputcontrol",
                                                                 ".mud-input:focus-within ~ label.mud-input-label.mud-input-label-inputcontrol",
                                                                 ".mud-input:has(:-webkit-autofill) ~ label.mud-input-label.mud-input-label-inputcontrol",
                                                             ];

    /// <summary>
    /// Pseudo classes of an interaction state a button reacts to
    /// </summary>
    private static readonly string[] _interactionStates = [":hover", ":active", ":focus-visible"];

    /// <summary>
    /// Properties that take a color of a button
    /// </summary>
    private static readonly string[] _buttonColorProperties = ["color", "background", "background-color", "border", "border-color"];

    /// <summary>
    /// A negation pseudo class, with its argument as group 1
    /// </summary>
    private static readonly Regex _notGroupPattern = new(@":not\(([^)]*)\)",
                                                         RegexOptions.CultureInvariant,
                                                         TimeSpan.FromSeconds(5));

    /// <summary>
    /// A filled or outlined MudBlazor button class, with or without a color
    /// </summary>
    private static readonly Regex _buttonVariantPattern = new(@"\.mud-button-(filled|outlined)(?![\w-])|\.mud-button-(filled|outlined)-(?!size|root)[a-z]+(?![\w-])",
                                                              RegexOptions.CultureInvariant,
                                                              TimeSpan.FromSeconds(5));

    /// <summary>
    /// The color class of a filled or outlined MudBlazor button, with the color as group 2
    /// </summary>
    private static readonly Regex _buttonColorPattern = new(@"\.mud-button-(filled|outlined)-(?!size|root)([a-z]+)(?![\w-])",
                                                            RegexOptions.CultureInvariant,
                                                            TimeSpan.FromSeconds(5));

    /// <summary>
    /// A first or last child pseudo class
    /// </summary>
    private static readonly Regex _edgePattern = new(@":(first|last)-(child|of-type)",
                                                     RegexOptions.CultureInvariant,
                                                     TimeSpan.FromSeconds(5));

    /// <summary>
    /// A length in pixels or rem, or a plain number
    /// </summary>
    private static readonly Regex _lengthPattern = new(@"^(-?\d*\.?\d+)(px|rem)?$",
                                                       RegexOptions.CultureInvariant,
                                                       TimeSpan.FromSeconds(5));

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify each chip class takes the background and text of the chip token pair issue #452 section 2 assigns its tone, and the base chip is small, semibold and slightly rounded
    /// </summary>
    /// <param name="tone">Tone class suffix</param>
    /// <param name="pair">Chip token pair name</param>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("neutral", "low")]
    [DataRow("info", "info")]
    [DataRow("success", "success")]
    [DataRow("warning", "high")]
    [DataRow("danger", "critical")]
    [DataRow("critical", "critical")]
    [DataRow("high", "high")]
    [DataRow("medium", "medium")]
    [DataRow("low", "low")]
    public void AppStylesheetChipClassesUseTheirTokenPair(string tone, string pair)
    {
        var selector = $".dug-chip--{tone}";
        var declarations = GetDeclarations(selector);

        var mismatches = FindExactMismatches(selector, ReadBackground(declarations), [("background", $"var(--dug-chip-{pair}-bg)")]).Concat(FindExactMismatches(selector, declarations, [("color", $"var(--dug-chip-{pair}-fg)")]))
                                                                                                                                    .Concat(FindLengthMismatches(".dug-chip", GetDeclarations(".dug-chip"), [("font-size", "12px"), ("padding", "1px 8px")]))
                                                                                                                                    .Concat(FindExactMismatches(".dug-chip", GetDeclarations(".dug-chip"), [("font-weight", "600"), ("border-radius", "var(--dug-radius-sm)")]))
                                                                                                                                    .ToList();

        AssertNoMismatches(mismatches, $"The {tone} chip must use the {pair} chip tokens");
    }

    /// <summary>
    /// Verify a chip that stands directly in a panel body wraps, while every other chip stays on one line
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    [TestCategory("AC2")]
    public void AppStylesheetChipWrapsOnlyDirectlyInPanelBody()
    {
        Assert.AreEqual("normal", GetDeclarations(".dug-panel__body > .dug-chip").GetValueOrDefault("white-space"), "A chip directly in a panel body must wrap instead of widening the page");
        Assert.AreEqual("nowrap", GetDeclarations(".dug-chip").GetValueOrDefault("white-space"), "Every other chip must stay on one line");
    }

    /// <summary>
    /// Verify each severity swatch of the legend takes the color of its severity token, and the legend item and swatch are laid out as a small square beside the text
    /// </summary>
    /// <param name="severity">Severity name</param>
    [TestMethod]
    [TestCategory("AC7")]
    [DataRow("critical")]
    [DataRow("high")]
    [DataRow("medium")]
    [DataRow("low")]
    public void AppStylesheetSharedComponentsSeveritySwatchesUseSeverityTokens(string severity)
    {
        var swatch = ReadBackground(GetDeclarations($".dug-severity__swatch--{severity}"));
        var item = GetDeclarations(".dug-severity__legend-item");
        var square = GetDeclarations(".dug-severity__swatch");

        Assert.AreEqual($"var(--dug-sev-{severity})", swatch.GetValueOrDefault("background"), $"The {severity} swatch must take the {severity} severity token");
        Assert.AreEqual("inline-flex", item.GetValueOrDefault("display"), "A legend entry must be an inline flex box");
        Assert.AreEqual("center", item.GetValueOrDefault("align-items"), "A legend entry must center its swatch on the text");
        Assert.AreEqual("6px", item.GetValueOrDefault("gap"), "A legend entry must keep its swatch 6 px from the text");
        Assert.AreEqual("8px", square.GetValueOrDefault("width"), "A swatch must be 8 px wide");
        Assert.AreEqual("8px", square.GetValueOrDefault("height"), "A swatch must be 8 px high");
        Assert.AreEqual("var(--dug-radius-xs)", square.GetValueOrDefault("border-radius"), "A swatch must have the extra small radius token");
        Assert.AreEqual("none", square.GetValueOrDefault("flex"), "A swatch must not shrink");
    }

    /// <summary>
    /// Verify each status indicator tone draws its dot, weight and text color as issue #452 section 3 says, and the dot is 8 px with an 8 px gap
    /// </summary>
    /// <param name="tone">Tone class suffix</param>
    /// <param name="dotToken">Token of the dot</param>
    /// <param name="weights">Accepted font weights of the text, separated by a bar</param>
    /// <param name="textToken">Token of the text</param>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("success", "--dug-success", "400|normal", "--dug-text")]
    [DataRow("warning", "--dug-attention", "600", "--dug-chip-high-fg")]
    [DataRow("danger", "--dug-danger", "600", "--dug-danger")]
    [DataRow("info", "--dug-primary", "600", "--dug-link")]
    [DataRow("neutral", "--dug-text-muted", "400|normal", "--dug-text-muted")]
    public void AppStylesheetStatusIndicatorTonesUseIssueColors(string tone, string dotToken, string weights, string textToken)
    {
        var dotSelector = $".dug-status--{tone} .dug-status__dot";
        var textSelector = $".dug-status--{tone} .dug-status__text";
        var text = GetDeclarations(textSelector);

        var mismatches = FindExactMismatches(dotSelector, ReadBackground(GetDeclarations(dotSelector)), [("background", $"var({dotToken})")]).Concat(FindExactMismatches(textSelector, text, [("color", $"var({textToken})")]))
                                                                                                                                             .Concat(FindAnyOfMismatches(textSelector, text, "font-weight", weights.Split('|')))
                                                                                                                                             .Concat(FindLengthMismatches(".dug-status__dot", GetDeclarations(".dug-status__dot"), [("width", "8px"), ("height", "8px")]))
                                                                                                                                             .Concat(FindLengthMismatches(".dug-status", GetDeclarations(".dug-status"), [("gap", "8px")]))
                                                                                                                                             .ToList();

        AssertNoMismatches(mismatches, $"The {tone} status indicator must use the colors and weight of the issue");
    }

    /// <summary>
    /// Verify the severity bar is an 8 px flex bar whose segments weigh by their count with a minimum width and take the severity colors, and the legend is 12.5 px muted text
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void AppStylesheetSeverityBarSegmentsHaveMinimumWidth()
    {
        var segment = GetDeclarations(".dug-severity__segment");

        var mismatches = FindLengthMismatches(".dug-severity__segment", segment, [("min-width", "4px")]).Concat(FindAnyOfMismatches(".dug-severity__segment", segment, "flex-basis", "0", "0px", "0%"))
                                                                                                        .Concat(FindExactMismatches(".dug-severity__bar", GetDeclarations(".dug-severity__bar"), [("display", "flex")]))
                                                                                                        .Concat(FindLengthMismatches(".dug-severity__bar", GetDeclarations(".dug-severity__bar"), [("height", "8px"), ("gap", "2px")]))
                                                                                                        .Concat(FindExactMismatches(".dug-severity__bar", GetDeclarations(".dug-severity__bar"), [("border-radius", "var(--dug-radius-sm)")]))
                                                                                                        .Concat(FindLengthMismatches(".dug-severity__legend", GetDeclarations(".dug-severity__legend"), [("font-size", "12.5px")]))
                                                                                                        .Concat(FindExactMismatches(".dug-severity__legend", GetDeclarations(".dug-severity__legend"), [("color", "var(--dug-text-muted)")]))
                                                                                                        .Concat(_severities.SelectMany(FindSeverityColorMismatches))
                                                                                                        .ToList();

        AssertNoMismatches(mismatches, "Every severity segment must stay visible and use its severity color");
    }

    /// <summary>
    /// Verify the page header title is 28 px semibold in the display font, the description is 14 px muted and at most 70 characters wide, the main row wraps and the header has no background or border
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void AppStylesheetPageHeaderUsesDisplayFontAndMeasure()
    {
        var description = GetDeclarations(".dug-page-header__description");
        var header = GetDeclarations(".dug-page-header");

        var mismatches = FindExactMismatches(".dug-page-header__title", GetDeclarations(".dug-page-header__title"), [("font-family", "var(--dug-font-display)"), ("font-weight", "600")]).Concat(FindLengthMismatches(".dug-page-header__title", GetDeclarations(".dug-page-header__title"), [("font-size", "28px")]))
                                                                                                                                                                                         .Concat(FindExactMismatches(".dug-page-header__description", description, [("color", "var(--dug-text-muted)"), ("max-width", "70ch")]))
                                                                                                                                                                                         .Concat(FindLengthMismatches(".dug-page-header__description", description, [("font-size", "14px"), ("margin-top", "4px")]))
                                                                                                                                                                                         .Concat(FindExactMismatches(".dug-page-header__main", GetDeclarations(".dug-page-header__main"), [("display", "flex"), ("flex-wrap", "wrap")]))
                                                                                                                                                                                         .Concat(header.Where(declaration => declaration.Key.StartsWith("background", StringComparison.Ordinal) || declaration.Key.StartsWith("border", StringComparison.Ordinal))
                                                                                                                                                                                                       .Where(declaration => declaration.Value is not ("none" or "0" or "transparent"))
                                                                                                                                                                                                       .Select(declaration => $".dug-page-header sets {declaration.Key}: {declaration.Value}"))
                                                                                                                                                                                         .ToList();

        AssertNoMismatches(mismatches, "The page header must be plain text with the display font title and a limited description measure");
    }

    /// <summary>
    /// Verify the breadcrumb, the title and the description of the page header break a long word anywhere and the title may shrink
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void AppStylesheetPageHeaderBreaksLongWordsAnywhere()
    {
        var breadcrumb = GetDeclarations(".dug-page-header__breadcrumb");
        var title = GetDeclarations(".dug-page-header__title");
        var description = GetDeclarations(".dug-page-header__description");

        Assert.AreEqual("anywhere", breadcrumb.GetValueOrDefault("overflow-wrap"), "The breadcrumb must break a long word anywhere");
        Assert.AreEqual("anywhere", title.GetValueOrDefault("overflow-wrap"), "The title must break a long word anywhere");
        Assert.AreEqual("anywhere", description.GetValueOrDefault("overflow-wrap"), "The description must break a long word anywhere");
        Assert.AreEqual("0", title.GetValueOrDefault("min-width"), "The title must shrink below its longest word");
    }

    /// <summary>
    /// Verify the section panel is a flat bordered surface with a wrapping baseline header, a 15 px title, 13 px muted meta, and a body without padding at the top that is edge to edge when flush
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void AppStylesheetSectionPanelIsFlatBorderedSurface()
    {
        var panel = GetDeclarations(".dug-panel");
        var title = GetDeclarations(".dug-panel__title");

        var mismatches = FindExactMismatches(".dug-panel", panel, [("border", HairlineBorder), ("border-radius", "var(--dug-radius-lg)")]).Concat(FindExactMismatches(".dug-panel", ReadBackground(panel), [("background", "var(--dug-surface)")]))
                                                                                                                                          .Concat(FindExactMismatches(".dug-panel__header", GetDeclarations(".dug-panel__header"), [("display", "flex"), ("flex-wrap", "wrap"), ("align-items", "baseline"), ("justify-content", "space-between")]))
                                                                                                                                          .Concat(FindLengthMismatches(".dug-panel__header", GetDeclarations(".dug-panel__header"), [("padding", "16px 20px")]))
                                                                                                                                          .Concat(FindExactMismatches(".dug-panel__title", title, [("font-weight", "600"), ("font-family", "var(--dug-font-text)")]))
                                                                                                                                          .Concat(FindLengthMismatches(".dug-panel__title", title, [("font-size", "15px")]))
                                                                                                                                          .Concat(FindExactMismatches(".dug-panel__meta", GetDeclarations(".dug-panel__meta"), [("color", "var(--dug-text-muted)")]))
                                                                                                                                          .Concat(FindLengthMismatches(".dug-panel__meta", GetDeclarations(".dug-panel__meta"), [("font-size", "13px")]))
                                                                                                                                          .Concat(FindLengthMismatches(".dug-panel__body", GetDeclarations(".dug-panel__body"), [("padding", "0 20px 20px")]))
                                                                                                                                          .Concat(FindLengthMismatches(".dug-panel--flush .dug-panel__body", GetDeclarations(".dug-panel--flush .dug-panel__body"), [("padding", "0")]))
                                                                                                                                          .ToList();

        Assert.IsFalse(panel.TryGetValue("box-shadow", out var shadow) && shadow != "none", "The panel must have no shadow");
        AssertNoMismatches(mismatches, "The section panel must be a flat bordered surface");
    }

    /// <summary>
    /// Verify the table head is sentence case, 13 px, weight 500, muted, without letter spacing, with a hairline above and below
    /// </summary>
    [TestMethod]
    [TestCategory("AC8")]
    public void AppStylesheetTableHeadIsSentenceCaseWithHairlines()
    {
        const string selector = ".section-table .mud-table-head .mud-table-cell";

        var head = GetDeclarations(selector);

        var mismatches = FindExactMismatches(selector, head, [("color", "var(--dug-text-muted)"), ("font-weight", "500"), ("text-transform", "none"), ("border-top", HairlineBorder), ("border-bottom", HairlineBorder)]).Concat(FindLengthMismatches(selector, head, [("font-size", "13px")]))
                                                                                                                                                                                                                         .Concat(FindAnyOfMismatches(selector, head, "letter-spacing", "normal", "0", "0px"))
                                                                                                                                                                                                                         .ToList();

        AssertNoMismatches(mismatches, "The table head must read in sentence case with hairlines above and below");
    }

    /// <summary>
    /// Verify body rows are separated by the inner border with 12 px by 16 px cells, top aligned, a subtle hover row, tabular figures and a 13 px muted secondary line
    /// </summary>
    [TestMethod]
    [TestCategory("AC8")]
    public void AppStylesheetTableRowsUseInnerBorderPaddingAndTabularFigures()
    {
        const string selector = ".section-table .mud-table-body .mud-table-cell";

        var cell = GetDeclarations(selector);
        var secondary = GetDeclarations(".table-secondary");

        var mismatches = FindExactMismatches(selector, cell, [("border-bottom", "1px solid var(--dug-border-inner)"), ("vertical-align", "top")]).Concat(FindLengthMismatches(selector, cell, [("padding", "12px 16px")]))
                                                                                                                                                 .Concat(FindExactMismatches(".section-table", GetDeclarations(".section-table"), [("font-variant-numeric", "tabular-nums")]))
                                                                                                                                                 .Concat(FindExactMismatches(".table-secondary", secondary, [("color", "var(--dug-text-muted)")]))
                                                                                                                                                 .Concat(FindLengthMismatches(".table-secondary", secondary, [("font-size", "13px")]))
                                                                                                                                                 .Concat(FindHoverRowMismatches())
                                                                                                                                                 .ToList();

        AssertNoMismatches(mismatches, "Body rows must use hairlines, the cell padding of the issue and tabular figures");
    }

    /// <summary>
    /// Verify no rule naming a table class stands in the old card query that ends below 960 px, so MudBlazor's card layout at exactly 960 px is styled
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void AppStylesheetTableRulesAreNotInOldCardBreakpoint()
    {
        var offending = GetEntries().Where(rule => rule.Context == OldCardContext && rule.Entry.Contains("-table", StringComparison.Ordinal))
                                    .Select(rule => rule.Entry)
                                    .ToList();

        Assert.IsEmpty(offending, $"No table rule may stand in {OldCardContext}, but found: {string.Join(" | ", offending)}");
    }

    /// <summary>
    /// Verify no rule naming a table class stands in the old table query that starts at 960 px, so MudBlazor's card layout at exactly 960 px keeps no table layout
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void AppStylesheetTableRulesAreNotInOldTableBreakpoint()
    {
        var offending = GetEntries().Where(rule => rule.Context == OldTableContext && rule.Entry.Contains("-table", StringComparison.Ordinal))
                                    .Select(rule => rule.Entry)
                                    .ToList();

        Assert.IsEmpty(offending, $"No table rule may stand in {OldTableContext}, but found: {string.Join(" | ", offending)}");
    }

    /// <summary>
    /// Verify the first and last body cell get their 20 px padding only where the table layout is shown, so that the row cards below 960 px keep their own padding
    /// </summary>
    [TestMethod]
    [TestCategory("AC8")]
    public void AppStylesheetFirstAndLastCellPaddingDoesNotReachRowCards()
    {
        var edgeRules = GetEntries().Where(rule => IsBodyEdgeCellEntry(rule.Entry) && rule.Body.Contains("padding", StringComparison.Ordinal))
                                    .ToList();

        var leaking = edgeRules.Where(rule => rule.Context != WideContext && rule.Context != RowCardContext)
                               .Select(rule => rule.Entry)
                               .ToList();

        var mismatches = FindMissingEdgePadding(edgeRules).ToList();

        if (leaking.Count > 0 && edgeRules.Any(rule => rule.Context == RowCardContext) == false)
        {
            mismatches.AddRange(leaking.Select(entry => $"{entry} sets padding outside {WideContext} and the card rule does not reset it"));
        }

        AssertNoMismatches(mismatches, "The 20 px edge padding of the first and last cell must stay out of the row cards");
    }

    /// <summary>
    /// Verify a single-line card cell keeps its label at the start and its value at the end, because the generic cell rule is a row that spaces its children apart
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void AppStylesheetRowCardSingleLineCellsPutLabelAtStartAndValueAtEnd()
    {
        var declarations = GetRowCardDeclarations(".section-table .mud-table-body .mud-table-cell");

        Assert.AreEqual("flex", declarations.GetValueOrDefault("display"), "A card cell must be a flex container");
        Assert.AreEqual("space-between", declarations.GetValueOrDefault("justify-content"), "A card cell must put its label at the start and its value at the end");
        Assert.IsFalse(declarations.ContainsKey("flex-direction"), "The generic card cell rule must stay a row, only the stacked cells set a column");
    }

    /// <summary>
    /// Verify the cards of a table in a flush panel stand 20 px in from the panel's border up to 960 px, no other rule overrides that padding and the table stays edge to edge above 960 px
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void AppStylesheetFlushPanelCardsAreInsetFromPanelBorder()
    {
        var cardRules = GetOrderedEntries().Where(rule => rule.Context == RowCardContext && rule.Entry == FlushContainerSelector && StylesheetReader.GetDeclarationList(rule.Body).Any(declaration => declaration.Name == "padding"))
                                           .ToList();

        Assert.HasCount(1, cardRules, $"Exactly one rule in {RowCardContext} must set the padding of '{FlushContainerSelector}'");

        var card = cardRules[0];
        var padding = NormalizeLength("padding", ToDeclarationMap(card.Body)["padding"]);

        Assert.AreEqual("0 20 0 20", padding, "The cards must stand 20 px in from the left and right border and no padding above or below");

        List<(string Entry, int Order)> competitors = [
                                                          .. GetOrderedEntries().Where(rule => rule.Order != card.Order && rule.Entry.EndsWith(".mud-table-container", StringComparison.Ordinal) && SetsContainerPadding(rule.Body))
                                                                                .Select(rule => (rule.Entry, rule.Order)),
                                                          (MudBlazorTableContainer, -1)
                                                      ];
        var beaten = competitors.Where(competitor => StylesheetReader.Overrides(card.Entry, card.Order, competitor.Entry, competitor.Order) == false)
                                .Select(competitor => competitor.Entry)
                                .ToList();

        Assert.IsEmpty(beaten, $"The card inset must override every rule that sets the padding of a table container, but does not override: {string.Join(" | ", beaten)}");

        var wide = GetOrderedEntries().Where(rule => rule.Context != RowCardContext && rule.Entry.EndsWith(".mud-table-container", StringComparison.Ordinal) && SetsHorizontalContainerPadding(rule.Body))
                                      .Select(rule => rule.Entry)
                                      .ToList();

        Assert.IsEmpty(wide, $"No rule outside {RowCardContext} may give a table container horizontal padding: {string.Join(" | ", wide)}");
    }

    /// <summary>
    /// Verify a table inside any panel has no frame, radius or background of its own
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void AppStylesheetPanelTableHasNoOwnFrame()
    {
        const string selector = ".dug-panel .section-table .mud-table-container";

        var container = GetDeclarations(selector);

        var mismatches = FindAnyOfMismatches(selector, container, "border", "none", "0").Concat(FindAnyOfMismatches(selector, container, "border-radius", "0", "0px"))
                                                                                        .Concat(FindAnyOfMismatches(selector, container, "background", "none", "transparent"))
                                                                                        .ToList();

        AssertNoMismatches(mismatches, "A table inside a panel must not draw its own border, radius or background");
    }

    /// <summary>
    /// Verify the frameless panel table rule overrides every rule that sets a border on a table container, and the flush panel has no border rule of its own any more
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void AppStylesheetPanelTableFrameRuleOverridesTableFrame()
    {
        const string selector = ".dug-panel .section-table .mud-table-container";

        var rules = GetOrderedEntries().Where(rule => rule.Context.Length == 0 && rule.Entry == selector)
                                       .ToList();

        Assert.HasCount(1, rules, $"Exactly one top-level rule must have the selector '{selector}'");

        var frameless = rules[0];
        var competitors = GetOrderedEntries().Where(rule => rule.Order != frameless.Order && rule.Entry.EndsWith(".mud-table-container", StringComparison.Ordinal) && SetsBorder(rule.Body))
                                             .ToList();
        var beaten = competitors.Where(competitor => StylesheetReader.Overrides(frameless.Entry, frameless.Order, competitor.Entry, competitor.Order) == false)
                                .Select(competitor => competitor.Entry)
                                .ToList();

        Assert.IsEmpty(beaten, $"'{selector}' must override every rule that sets a border on a table container, but does not override: {string.Join(" | ", beaten)}");

        var flushBorders = competitors.Where(competitor => competitor.Context.Length == 0 && competitor.Entry == FlushContainerSelector)
                                      .ToList();

        Assert.IsEmpty(flushBorders, $"No top-level rule '{FlushContainerSelector}' may set a border, the panel rule covers it");
    }

    /// <summary>
    /// Verify the content of a flush panel's body other than the table and the pager stands 20 px in from the panel's left and right border and, as the last child, 20 px above its bottom border, at every width
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void AppStylesheetFlushPanelNonTableContentIsInset()
    {
        const string sideSelector = ".dug-panel--flush .dug-panel__body > :not(.section-table):not(.dug-pager)";
        const string lastSelector = ".dug-panel--flush .dug-panel__body > :last-child:not(.section-table):not(.dug-pager)";

        var side = GetDeclarations(sideSelector);
        var last = GetDeclarations(lastSelector);
        var sideInset = side.GetValueOrDefault("margin-inline") == "20px" || (side.GetValueOrDefault("margin-left") == "20px" && side.GetValueOrDefault("margin-right") == "20px");

        Assert.IsTrue(sideInset, $"'{sideSelector}' must set margin-inline, or margin-left and margin-right, to 20px");
        Assert.AreEqual("20px", last.GetValueOrDefault("margin-bottom"), $"'{lastSelector}' must set margin-bottom to 20px");
        Assert.AreEqual((0, 4, 0), StylesheetReader.GetSpecificity(sideSelector), "The side inset rule must count each :not by its argument");
        Assert.AreEqual((0, 5, 0), StylesheetReader.GetSpecificity(lastSelector), "The bottom inset rule must outrank the side inset rule");

        var queried = GetEntries().Where(rule => rule.Context.Length > 0 && (rule.Entry == sideSelector || rule.Entry == lastSelector))
                                  .Select(rule => rule.Context)
                                  .ToList();

        Assert.IsEmpty(queried, $"The inset rules must apply at every width, but sit in: {string.Join(" | ", queried)}");
    }

    /// <summary>
    /// Verify a cell of a row card shrinks below its content and breaks long values anywhere, and its label keeps its width
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void AppStylesheetRowCardCellsWrapLongValues()
    {
        var cell = GetRowCardDeclarations(".section-table .mud-table-body .mud-table-cell");
        var label = GetRowCardDeclarations(".section-table .mud-table-body .mud-table-cell::before");

        Assert.AreEqual("0", cell.GetValueOrDefault("min-width"), "A card cell must be allowed to shrink below its content");
        Assert.AreEqual("anywhere", cell.GetValueOrDefault("overflow-wrap"), "A card cell must break long values anywhere");
        Assert.AreEqual("0", label.GetValueOrDefault("flex-shrink"), "The label of a card cell must keep its width");
    }

    /// <summary>
    /// Verify the label in front of a value of a row card is 12 px, weight 500, sentence case, without letter spacing and muted
    /// </summary>
    [TestMethod]
    [TestCategory("AC8")]
    [TestCategory("AC4")]
    public void AppStylesheetRowCardLabelIsSentenceCaseMuted()
    {
        const string selector = ".section-table .mud-table-body .mud-table-cell::before";

        var label = GetEntries().Where(rule => rule.Context == RowCardContext && rule.Entry == selector)
                                .Select(rule => ToDeclarationMap(rule.Body))
                                .FirstOrDefault();

        Assert.IsNotNull(label, "The row card label rule must stay below 960 px");

        var mismatches = FindExactMismatches(selector, label, [("color", "var(--dug-text-muted)"), ("font-weight", "500"), ("text-transform", "none")]).Concat(FindLengthMismatches(selector, label, [("font-size", "12px")]))
                                                                                                                                                       .Concat(FindAnyOfMismatches(selector, label, "letter-spacing", "normal", "0", "0px"))
                                                                                                                                                       .ToList();

        AssertNoMismatches(mismatches, "The row card label must be small, sentence case and muted");
    }

    /// <summary>
    /// Verify no button label is uppercase
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetButtonsAreNotUppercase()
    {
        var mismatches = FindExactMismatches(".mud-button-root", GetDeclarations(".mud-button-root"), [("text-transform", "none")]);

        AssertNoMismatches(mismatches, "Every MudBlazor button must draw its label as written");
    }

    /// <summary>
    /// Verify every color rule of a filled or outlined button names only the colors it styles (filled primary, outlined default and primary), excludes disabled buttons, and names no other color such as error
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetPrimaryAndSecondaryRulesMatchOnlyTheirColors()
    {
        var buttonRules = GetEntries().Where(rule => _buttonVariantPattern.IsMatch(rule.Entry) && HasColorProperty(rule.Body))
                                      .ToList();

        var mismatches = buttonRules.SelectMany(rule => FindButtonSelectorMismatches(rule.Entry)).ToList();

        mismatches.AddRange(FindMissingButtonRule(buttonRules, "filled", "primary"));
        mismatches.AddRange(FindMissingButtonRule(buttonRules, "outlined", "default"));
        mismatches.AddRange(FindMissingButtonRule(buttonRules, "outlined", "primary"));

        AssertNoMismatches(mismatches, "The button color rules must match only filled primary and outlined default and primary buttons that are not disabled");
    }

    /// <summary>
    /// Verify the primary and secondary button rules keep MudBlazor's hover, active and focus feedback: in each state either no rule of the stylesheet sets a background, or it differs from the resting one
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetButtonColorRulesKeepHoverActiveAndFocusFeedback()
    {
        var mismatches = new[] { ("filled", "primary"), ("outlined", "default"), ("outlined", "primary") }.SelectMany(kind => FindFeedbackMismatches(kind.Item1, kind.Item2))
                                                                                                          .ToList();

        AssertNoMismatches(mismatches, "A button must still look different when hovered, pressed or focused");
    }

    /// <summary>
    /// Verify the primary button uses the primary tokens and the secondary button the surface and control border tokens
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetPrimaryAndSecondaryButtonsUseTokenColors()
    {
        var primary = GetRestingButtonDeclarations("filled", "primary");
        var mismatches = FindPrimaryButtonMismatches(primary).ToList();

        mismatches.AddRange(FindSecondaryButtonMismatches("default"));
        mismatches.AddRange(FindSecondaryButtonMismatches("primary"));

        AssertNoMismatches(mismatches, "The buttons must use the flat token colors of the issue");
    }

    /// <summary>
    /// Verify the shape of filled primary, outlined default and outlined primary buttons (44 px height, 18 px padding, radius, weight) comes from rules that also reach disabled buttons, and the rules that exclude disabled buttons set no shape
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetButtonShapeRulesReachDisabledButtonsAndColorRulesDoNot()
    {
        var mismatches = new[] { ("filled", "primary"), ("outlined", "default"), ("outlined", "primary") }.SelectMany(kind => FindShapeMismatches(kind.Item1, kind.Item2))
                                                                                                          .ToList();

        AssertNoMismatches(mismatches, "The button shape must not depend on the button being enabled");
    }

    /// <summary>
    /// Verify the row icon button rules style only icon buttons in table body rows and the shared icon button class, never a disabled one where they set a color or border, and give them 44 px, the hairline border, radius and icon color
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetRowIconButtonsAreBodyRowsOnly()
    {
        var entries = GetEntries().Where(rule => rule.Entry.Contains(".mud-icon-button", StringComparison.Ordinal) || rule.Entry.Contains(SharedIconButton, StringComparison.Ordinal))
                                  .ToList();

        var mismatches = entries.Where(rule => IsOutsideBodyRows(rule.Entry))
                                .Select(rule => $"{rule.Entry} styles an icon button outside table body rows")
                                .ToList();

        mismatches.AddRange(entries.Where(rule => HasColorProperty(rule.Body) && rule.Entry.Contains(EnabledOnly, StringComparison.Ordinal) == false)
                                   .Select(rule => $"{rule.Entry} sets a color or border without {EnabledOnly}"));
        mismatches.AddRange(FindIconButtonMismatches(entries, RowIconButton));
        mismatches.AddRange(FindIconButtonMismatches(entries, SharedIconButton));

        AssertNoMismatches(mismatches, "Row icon buttons must be styled in table body rows and by their own class only");
    }

    /// <summary>
    /// Verify text fields and selects are at least 44 px high, outlined fields have the control border and radius, and labels are 13 px with weight 500, in rules at least as specific as MudBlazor's own
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetFieldsAreAtLeastControlHeight()
    {
        const string borderSelector = ".mud-input.mud-input-outlined .mud-input-outlined-border";
        const string labelSelector = ".mud-input-control > .mud-input-control-input-container > .mud-input-label";

        var border = GetDeclarations(borderSelector);
        var label = GetDeclarations(labelSelector);

        var mismatches = FindLengthMismatches(".mud-input-control .mud-input", GetDeclarations(".mud-input-control .mud-input"), [("min-height", "44px")]).Concat(FindBorderMismatches(borderSelector, border, "--dug-border-control"))
                                                                                                                                                          .Concat(FindExactMismatches(borderSelector, border, [("border-radius", "var(--dug-radius-md)")]))
                                                                                                                                                          .Concat(FindLengthMismatches(labelSelector, label, [("font-size", "13px")]))
                                                                                                                                                          .Concat(FindExactMismatches(labelSelector, label, [("font-weight", "500")]))
                                                                                                                                                          .ToList();

        AssertNoMismatches(mismatches, "Fields must be control height with the control border and a medium weight label");
    }

    /// <summary>
    /// Verify the switch, whose label is the hit area, is at least 44 px high
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void AppStylesheetSwitchIsAtLeastControlHeight()
    {
        var mismatches = FindLengthMismatches(".mud-switch", GetDeclarations(".mud-switch"), [("min-height", "44px")]);

        AssertNoMismatches(mismatches, "The switch must be control height");
    }

    /// <summary>
    /// Verify no rule other than the shared resting and raised label rules sets the font size of a field label
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void AppStylesheetOnlySharedLabelRulesSetLabelFontSize()
    {
        const string restingSelector = ".mud-input-control > .mud-input-control-input-container > .mud-input-label";

        var offending = GetEntries().Where(rule => IsLabelSelector(rule.Entry) && SetsFontSize(rule.Body))
                                    .Select(rule => rule.Entry)
                                    .Where(entry => entry != restingSelector && _shrunkLabelSelectors.Contains(entry) == false)
                                    .ToList();

        AssertNoMismatches(offending.Select(entry => $"{entry} sets the font size of a field label"), "Only the shared resting and raised label rules may size a field label");
    }

    /// <summary>
    /// Verify the raised label is sized against MudBlazor's 0.75 scale so it reads 13 px with 2 px of bottom padding that keeps MudBlazor's overflow clipping from cutting a descender, and the resting label keeps 13 px at weight 500
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void AppStylesheetRaisedLabelsCompensateMudBlazorScale()
    {
        const string restingSelector = ".mud-input-control > .mud-input-control-input-container > .mud-input-label";

        var resting = GetDeclarations(restingSelector);

        var mismatches = FindLengthMismatches(restingSelector, resting, [("font-size", "13px")]).Concat(FindExactMismatches(restingSelector, resting, [("font-weight", "500")]))
                                                                                                .Concat(_shrunkLabelSelectors.SelectMany(selector => FindExactMismatches(selector, GetDeclarations(selector), [("font-size", "calc(13px / 0.75)"), ("padding-bottom", "2px")])))
                                                                                                .ToList();

        AssertNoMismatches(mismatches, "A raised label must be sized against MudBlazor's 0.75 scale");
    }

    /// <summary>
    /// Verify a rendered MudBlazor button carries the classes the stylesheet selectors rely on, and a disabled one a disabled attribute
    /// </summary>
    /// <param name="variant">Button variant</param>
    /// <param name="color">Button color</param>
    /// <param name="variantName">Variant in the class name</param>
    /// <param name="colorName">Color in the class name</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    [TestCategory("AC1")]
    [DataRow(Variant.Text, Color.Default, "text", "default")]
    [DataRow(Variant.Text, Color.Primary, "text", "primary")]
    [DataRow(Variant.Text, Color.Error, "text", "error")]
    [DataRow(Variant.Filled, Color.Primary, "filled", "primary")]
    [DataRow(Variant.Filled, Color.Default, "filled", "default")]
    [DataRow(Variant.Filled, Color.Error, "filled", "error")]
    [DataRow(Variant.Outlined, Color.Primary, "outlined", "primary")]
    [DataRow(Variant.Outlined, Color.Default, "outlined", "default")]
    [DataRow(Variant.Outlined, Color.Error, "outlined", "error")]
    public async Task AppStylesheetButtonClassesMatchRenderedButtons(Variant variant, Color color, string variantName, string colorName)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var enabled = testContext.Render<MudButton>(parameters => parameters.Add(button => button.Variant, variant)
                                                                                .Add(button => button.Color, color));
            var disabled = testContext.Render<MudButton>(parameters => parameters.Add(button => button.Variant, variant)
                                                                                 .Add(button => button.Color, color)
                                                                                 .Add(button => button.Disabled, true));

            var enabledButton = enabled.Find("button");
            var classes = enabledButton.ClassList.ToList();

            Assert.Contains("mud-button-root", classes, "The button must carry the root class the uppercase rule targets");
            Assert.Contains("mud-button", classes, "The button must carry the class the control height rule targets, which icon buttons lack");
            Assert.Contains($"mud-button-{variantName}", classes, "The button must carry its variant class");
            Assert.Contains($"mud-button-{variantName}-{colorName}", classes, "The button must carry its variant and color class");
            Assert.IsFalse(enabledButton.HasAttribute("disabled"), "An enabled button must not carry the disabled attribute");
            Assert.IsTrue(disabled.Find("button").HasAttribute("disabled"), "A disabled button must carry the disabled attribute that :not(:disabled) tests");
        }
    }

    /// <summary>
    /// Verify a top-level rule gives every button, whatever its variant, color or state, the control height
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void AppStylesheetEveryButtonIsAtLeastControlHeight()
    {
        var declarations = GetDeclarations(".mud-button-root.mud-button");

        Assert.AreEqual("44px", declarations.GetValueOrDefault("min-height"), "Every MudBlazor button must be at least 44 px high");
    }

    /// <summary>
    /// Verify no rule that names the summary card's detail toggle sets a height, so the shared control height rule decides its size
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void AppStylesheetDetailToggleSetsNoHeight()
    {
        var heightNames = new[] { "height", "max-height", "min-height" };
        var toggleRules = GetEntries().Where(rule => rule.Entry.Contains(".summary-card__detail-toggle", StringComparison.Ordinal))
                                      .ToList();
        var offending = toggleRules.SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body).Select(declaration => (rule.Entry, declaration.Name)))
                                   .Where(item => heightNames.Contains(item.Name))
                                   .Select(item => $"{item.Entry} sets {item.Name}")
                                   .ToList();

        Assert.IsNotEmpty(toggleRules, "The stylesheet must still style the detail toggle, or this check guards nothing");
        AssertNoMismatches(offending, "No rule of the detail toggle may set a height, which would override the control height rule");
    }

    /// <summary>
    /// Verify the message panel is centered, at most 560 px wide and 96 px below the header (the container's top padding plus the panel's top margin), with a 28 px display font title and a muted text
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetMessagePanelIsCenteredNarrowAndBelowHeader()
    {
        var panel = GetDeclarations(".dug-message-panel");
        var title = GetDeclarations(".dug-message-panel__title");
        var text = GetDeclarations(".dug-message-panel__text");
        var (marginTop, marginLeft, marginRight) = ReadMargin(panel);

        var paddingTop = ReadTopPadding(GetDeclarations(".page-container"));

        var mismatches = FindLengthMismatches(".dug-message-panel", panel, [("max-width", "560px")]).Concat(FindLengthMismatches(".dug-message-panel__title", title, [("font-size", "28px"), ("margin", "0 0 8px")]))
                                                                                                    .Concat(FindExactMismatches(".dug-message-panel__title", title, [("font-family", "var(--dug-font-display)")]))
                                                                                                    .Concat(FindExactMismatches(".dug-message-panel__text", text, [("color", "var(--dug-text-muted)")]))
                                                                                                    .Concat(FindLengthMismatches(".dug-message-panel__text", text, [("margin", "0")]))
                                                                                                    .ToList();

        Assert.AreEqual("auto", marginLeft, "The message panel must be centered: the left margin must be auto");
        Assert.AreEqual("auto", marginRight, "The message panel must be centered: the right margin must be auto");
        Assert.IsNotNull(marginTop, "The message panel must declare a top margin");
        Assert.IsNotNull(paddingTop, "The page container must declare a top padding");
        Assert.AreEqual(96m, marginTop + paddingTop, "The message panel must sit 96 px below the header: the container's top padding plus the panel's top margin");
        AssertNoMismatches(mismatches, "The message panel must be narrow and its title and text must use the display font and the muted color");
    }

    /// <summary>
    /// Verify the content of the message panel stands 16 px below the text, which keeps its zero margin
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void AppStylesheetMessagePanelActionsStand16PxBelowText()
    {
        var actions = GetDeclarations(".dug-message-panel__actions");
        var text = GetDeclarations(".dug-message-panel__text");

        var mismatches = FindLengthMismatches(".dug-message-panel__actions", actions, [("margin-top", "16px")]).Concat(FindLengthMismatches(".dug-message-panel__text", text, [("margin", "0")]))
                                                                                                               .ToList();

        AssertNoMismatches(mismatches, "The message panel actions must stand 16 px below the text, and the text must keep a zero margin");
    }

    /// <summary>
    /// Verify one shared rule outside any media query wraps messages and alert messages anywhere, and no message element has a rule of its own
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void AppStylesheetMessageTextWrapsAnywhereInOneSharedRule()
    {
        var rules = StylesheetReader.GetRules(StylesheetReader.ReadHostFile(StylesheetPath))
                                    .Where(rule => rule.Selector.Contains(".dug-message-text", StringComparison.Ordinal) || rule.Selector.Contains(".mud-alert-message", StringComparison.Ordinal))
                                    .ToList();

        Assert.HasCount(1, rules, "Exactly one rule must style messages");
        Assert.AreEqual(string.Empty, rules[0].Context, "The message rule must stand outside any media query");
        Assert.AreSequenceEqual([".dug-message-text", ".mud-alert-message"], StylesheetReader.SplitTopLevel(rules[0].Selector, ','), "The rule must name the message class and MudBlazor's alert message");

        var declarations = ToDeclarationMap(rules[0].Body);

        Assert.AreEqual("0", declarations.GetValueOrDefault("min-width"), "A message must be allowed to shrink below its content width");
        Assert.AreEqual("anywhere", declarations.GetValueOrDefault("overflow-wrap"), "A message without a break opportunity must break anywhere");
    }

    /// <summary>
    /// Verify the timestamp column has a preferred width of 212 px from 1200 px only
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void AppStylesheetTimestampColumnHasPreferredWidthFrom1200Pixels()
    {
        var rules = StylesheetReader.GetRules(StylesheetReader.ReadHostFile(StylesheetPath))
                                    .Where(rule => rule.Selector.Contains(".dug-timestamp-column", StringComparison.Ordinal))
                                    .ToList();

        Assert.HasCount(1, rules, "Exactly one rule must size the timestamp column");
        Assert.AreEqual("@media (min-width: 1200px)", rules[0].Context, "The width must apply from 1200 px only, below it would squeeze the message");
        Assert.AreEqual(".section-table .dug-timestamp-column", rules[0].Selector, "The rule must target the column inside the section tables");
        Assert.AreEqual("212px", ToDeclarationMap(rules[0].Body).GetValueOrDefault("width"), "The column must have a preferred width of 212 px");
    }

    #endregion // Methods

    #region Helper methods

    /// <summary>
    /// Read the declarations of the top-level rules that name a selector
    /// </summary>
    /// <param name="selector">One selector of a rule's selector list</param>
    /// <returns>Property name to collapsed value</returns>
    private static Dictionary<string, string> GetDeclarations(string selector)
    {
        return StylesheetReader.GetDeclarations(StylesheetReader.ReadHostFile(StylesheetPath), selector);
    }

    /// <summary>
    /// Read the declarations of the rules below 960 px that name a selector, a later declaration overriding an earlier one
    /// </summary>
    /// <param name="selector">One selector of a rule's selector list</param>
    /// <returns>Property name to collapsed value, empty when no rule names the selector</returns>
    private static Dictionary<string, string> GetRowCardDeclarations(string selector)
    {
        var declarations = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var rule in GetEntries().Where(rule => rule.Context == RowCardContext && rule.Entry == selector))
        {
            foreach (var (name, value) in ToDeclarationMap(rule.Body))
            {
                declarations[name] = value;
            }
        }

        return declarations;
    }

    /// <summary>
    /// Read every selector of every rule of the stylesheet, in every media context
    /// </summary>
    /// <returns>Selector, rule body and media context</returns>
    private static List<(string Entry, string Body, string Context)> GetEntries()
    {
        return [.. StylesheetReader.GetRules(StylesheetReader.ReadHostFile(StylesheetPath)).SelectMany(rule => StylesheetReader.SplitTopLevel(rule.Selector, ',').Select(entry => (entry, rule.Body, rule.Context)))];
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
    /// Tell whether the last compound selector of a selector names a field label
    /// </summary>
    /// <param name="selector">One selector of a rule's selector list</param>
    /// <returns><c>true</c> when the last compound contains <c>.mud-input-label</c></returns>
    private static bool IsLabelSelector(string selector)
    {
        var start = selector.LastIndexOfAny([' ', '>', '~', '+']) + 1;

        return selector[start..].Contains(".mud-input-label", StringComparison.Ordinal);
    }

    /// <summary>
    /// Tell whether a rule body sets a font size
    /// </summary>
    /// <param name="body">Rule body</param>
    /// <returns><c>true</c> when a declaration is <c>font-size</c></returns>
    private static bool SetsFontSize(string body)
    {
        return StylesheetReader.GetDeclarationList(body)
                               .Any(declaration => declaration.Name == "font-size");
    }

    /// <summary>
    /// Tell whether a rule body sets any padding of a table container
    /// </summary>
    /// <param name="body">Rule body</param>
    /// <returns><c>true</c> when a declaration is a padding shorthand or longhand</returns>
    private static bool SetsContainerPadding(string body)
    {
        return StylesheetReader.GetDeclarationList(body)
                               .Any(declaration => declaration.Name is "padding" or "padding-left" or "padding-right" or "padding-inline" or "padding-inline-start" or "padding-inline-end");
    }

    /// <summary>
    /// Tell whether a rule body sets a horizontal padding other than zero
    /// </summary>
    /// <param name="body">Rule body</param>
    /// <returns><c>true</c> when the left or right padding is not zero</returns>
    private static bool SetsHorizontalContainerPadding(string body)
    {
        return StylesheetReader.GetDeclarationList(body)
                               .Any(declaration => IsHorizontalPadding(declaration.Name) && HasNonZeroHorizontalPart(declaration.Name, declaration.Value));
    }

    /// <summary>
    /// Tell whether a padding declaration has a horizontal value other than zero
    /// </summary>
    /// <param name="name">Property name</param>
    /// <param name="value">Declaration value</param>
    /// <returns><c>true</c> when a horizontal side is not zero</returns>
    private static bool HasNonZeroHorizontalPart(string name, string value)
    {
        var parts = NormalizeLength(name, value).Split(' ');

        if (name == "padding" && parts.Length == 4)
        {
            return parts[1] != "0" || parts[3] != "0";
        }

        return parts.Any(part => part != "0");
    }

    /// <summary>
    /// Tell whether a property is a padding that has a horizontal part
    /// </summary>
    /// <param name="name">Property name</param>
    /// <returns><c>true</c> for the shorthand and the horizontal longhands</returns>
    private static bool IsHorizontalPadding(string name)
    {
        return name is "padding" or "padding-left" or "padding-right" or "padding-inline" or "padding-inline-start" or "padding-inline-end";
    }

    /// <summary>
    /// Tell whether a rule body sets a border or one side of it, the radius excluded
    /// </summary>
    /// <param name="body">Rule body</param>
    /// <returns><c>true</c> when a declaration is <c>border</c> or a <c>border-*</c> side, width, style or color</returns>
    private static bool SetsBorder(string body)
    {
        return StylesheetReader.GetDeclarationList(body)
                               .Any(declaration => declaration.Name == "border"
                                                   || (declaration.Name.StartsWith("border-", StringComparison.Ordinal)
                                                       && declaration.Name.Contains("radius", StringComparison.Ordinal) == false
                                                       && declaration.Name.Contains("spacing", StringComparison.Ordinal) == false
                                                       && declaration.Name.Contains("collapse", StringComparison.Ordinal) == false));
    }

    /// <summary>
    /// Read the declarations of a rule body into a map, a later declaration overriding an earlier one
    /// </summary>
    /// <param name="body">Rule body</param>
    /// <returns>Property name to collapsed value</returns>
    private static Dictionary<string, string> ToDeclarationMap(string body)
    {
        var declarations = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (name, value) in StylesheetReader.GetDeclarationList(body))
        {
            declarations[name] = value;
        }

        return declarations;
    }

    /// <summary>
    /// Pick the background declaration of a rule, as <c>background</c>, whichever of <c>background</c> and <c>background-color</c> it uses
    /// </summary>
    /// <param name="declarations">Declarations of the rule</param>
    /// <returns>Map with the <c>background</c> entry, empty when the rule sets none</returns>
    private static Dictionary<string, string> ReadBackground(Dictionary<string, string> declarations)
    {
        var background = new Dictionary<string, string>(StringComparer.Ordinal);

        if (declarations.TryGetValue("background-color", out var color))
        {
            background["background"] = color;
        }
        else if (declarations.TryGetValue("background", out var shorthand))
        {
            background["background"] = shorthand;
        }

        return background;
    }

    /// <summary>
    /// Tell whether a rule body sets a color of a button
    /// </summary>
    /// <param name="body">Rule body</param>
    /// <returns><c>true</c> when a declaration sets a text, background or border color</returns>
    private static bool HasColorProperty(string body)
    {
        return StylesheetReader.GetDeclarationList(body)
                               .Any(declaration => _buttonColorProperties.Contains(declaration.Name));
    }

    /// <summary>
    /// Normalize a length of a declaration: pixels and rem to pixels, a box shorthand to four values
    /// </summary>
    /// <param name="name">Property name</param>
    /// <param name="value">Declaration value</param>
    /// <returns>Normalized value</returns>
    private static string NormalizeLength(string name, string value)
    {
        var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                         .Select(NormalizeLengthToken)
                         .ToList();

        if (name is "padding" or "margin")
        {
            parts = ExpandBox(parts);
        }

        return string.Join(' ', parts);
    }

    /// <summary>
    /// Normalize one token of a length declaration
    /// </summary>
    /// <param name="token">Token</param>
    /// <returns>Number of pixels, or the token when it is not a length</returns>
    private static string NormalizeLengthToken(string token)
    {
        var match = _lengthPattern.Match(token);

        if (match.Success == false)
        {
            return token;
        }

        var number = decimal.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);

        if (match.Groups[2].Value == "rem")
        {
            number *= 16;
        }

        return number.ToString("0.###", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Expand the one to four values of a box shorthand to top, right, bottom and left
    /// </summary>
    /// <param name="parts">Values</param>
    /// <returns>Four values, or the values when there are not one to four</returns>
    private static List<string> ExpandBox(List<string> parts)
    {
        return parts.Count switch
               {
                   1 => [parts[0], parts[0], parts[0], parts[0]],
                   2 => [parts[0], parts[1], parts[0], parts[1]],
                   3 => [parts[0], parts[1], parts[2], parts[1]],
                   _ => parts,
               };
    }

    /// <summary>
    /// Read the top margin in pixels and the left and right margin of a rule, a longhand or the logical property overriding the shorthand
    /// </summary>
    /// <param name="declarations">Declarations of the rule</param>
    /// <returns>Top margin in pixels (null when not declared), left margin and right margin as normalized text</returns>
    private static (decimal? Top, string Left, string Right) ReadMargin(Dictionary<string, string> declarations)
    {
        var box = declarations.TryGetValue("margin", out var shorthand) ? ExpandBox([.. shorthand.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(NormalizeLengthToken)]) : [string.Empty, string.Empty, string.Empty, string.Empty];
        var top = ReadFirstToken(declarations, "margin-top", "margin-block-start", "margin-block") ?? (box[0].Length == 0 ? null : box[0]);
        var left = ReadFirstToken(declarations, "margin-left", "margin-inline-start", "margin-inline") ?? box[3];
        var right = ReadFirstToken(declarations, "margin-right", "margin-inline-end", "margin-inline") ?? box[1];

        return (ToPixels(top), left, right);
    }

    /// <summary>
    /// Read the top padding of a rule in pixels
    /// </summary>
    /// <param name="declarations">Declarations of the rule</param>
    /// <returns>Top padding in pixels, null when not declared</returns>
    private static decimal? ReadTopPadding(Dictionary<string, string> declarations)
    {
        return ToPixels(ReadFirstToken(declarations, "padding-top", "padding-block-start", "padding-block", "padding"));
    }

    /// <summary>
    /// Read the first value token of the first declared property of a list
    /// </summary>
    /// <param name="declarations">Declarations of the rule</param>
    /// <param name="names">Property names, most specific first</param>
    /// <returns>Normalized first token, null when none is declared</returns>
    private static string? ReadFirstToken(Dictionary<string, string> declarations, params string[] names)
    {
        var name = names.FirstOrDefault(declarations.ContainsKey);

        return name is null ? null : NormalizeLengthToken(declarations[name].Split(' ', StringSplitOptions.RemoveEmptyEntries)[0]);
    }

    /// <summary>
    /// Convert a normalized length token to pixels
    /// </summary>
    /// <param name="token">Normalized token</param>
    /// <returns>Pixels, null when the token is missing or not a number</returns>
    private static decimal? ToPixels(string? token)
    {
        return decimal.TryParse(token, NumberStyles.Number, CultureInfo.InvariantCulture, out var pixels) ? pixels : null;
    }

    /// <summary>
    /// Compare declarations with expected values exactly, ignoring the letter case
    /// </summary>
    /// <param name="subject">Name of what is checked</param>
    /// <param name="actual">Declared properties</param>
    /// <param name="expected">Expected property and value pairs</param>
    /// <returns>One text per missing or different declaration</returns>
    private static List<string> FindExactMismatches(string subject, Dictionary<string, string> actual, (string Name, string Value)[] expected)
    {
        return FindMismatches(subject, actual, expected, (name, value) => value);
    }

    /// <summary>
    /// Compare declarations with expected lengths, pixels and rem counting alike
    /// </summary>
    /// <param name="subject">Name of what is checked</param>
    /// <param name="actual">Declared properties</param>
    /// <param name="expected">Expected property and length pairs</param>
    /// <returns>One text per missing or different declaration</returns>
    private static List<string> FindLengthMismatches(string subject, Dictionary<string, string> actual, (string Name, string Value)[] expected)
    {
        return FindMismatches(subject, actual, expected, NormalizeLength);
    }

    /// <summary>
    /// Compare declarations with expected values after a normalization
    /// </summary>
    /// <param name="subject">Name of what is checked</param>
    /// <param name="actual">Declared properties</param>
    /// <param name="expected">Expected property and value pairs</param>
    /// <param name="normalize">Normalization of a property name and value</param>
    /// <returns>One text per missing or different declaration</returns>
    private static List<string> FindMismatches(string subject,
                                               Dictionary<string, string> actual,
                                               (string Name, string Value)[] expected,
                                               Func<string, string, string> normalize)
    {
        var mismatches = new List<string>();

        foreach (var (name, value) in expected)
        {
            if (actual.TryGetValue(name, out var declared) == false)
            {
                mismatches.Add($"{subject}: {name} is missing");
            }
            else if (string.Equals(normalize(name, declared), normalize(name, value), StringComparison.OrdinalIgnoreCase) == false)
            {
                mismatches.Add($"{subject}: {name} is '{declared}', expected '{value}'");
            }
        }

        return mismatches;
    }

    /// <summary>
    /// Compare one declaration with a set of accepted values
    /// </summary>
    /// <param name="subject">Name of what is checked</param>
    /// <param name="actual">Declared properties</param>
    /// <param name="name">Property name</param>
    /// <param name="allowed">Accepted values</param>
    /// <returns>One text when the declaration is missing or not accepted</returns>
    private static IEnumerable<string> FindAnyOfMismatches(string subject, Dictionary<string, string> actual, string name, params string[] allowed)
    {
        if (actual.TryGetValue(name, out var declared) == false)
        {
            return [$"{subject}: {name} is missing"];
        }

        return allowed.Contains(declared, StringComparer.OrdinalIgnoreCase) ? [] : [$"{subject}: {name} is '{declared}', expected one of {string.Join(", ", allowed)}"];
    }

    /// <summary>
    /// Compare the border of a rule: either a 1 px solid border of the token, or a border color of the token
    /// </summary>
    /// <param name="subject">Name of what is checked</param>
    /// <param name="actual">Declared properties</param>
    /// <param name="token">Border color token</param>
    /// <returns>One text when neither declaration uses the token</returns>
    private static IEnumerable<string> FindBorderMismatches(string subject, Dictionary<string, string> actual, string token)
    {
        var shorthand = actual.GetValueOrDefault("border");
        var color = actual.GetValueOrDefault("border-color");

        if (shorthand == $"1px solid var({token})" || color == $"var({token})")
        {
            return [];
        }

        return [$"{subject}: border is '{shorthand}' and border-color '{color}', expected a 1px solid border of var({token})"];
    }

    /// <summary>
    /// Compare the background of a severity segment with its token
    /// </summary>
    /// <param name="severity">Severity name</param>
    /// <returns>One text per missing or different declaration</returns>
    private static IEnumerable<string> FindSeverityColorMismatches(string severity)
    {
        var selector = $".dug-severity__segment--{severity}";

        return FindExactMismatches(selector, ReadBackground(GetDeclarations(selector)), [("background", $"var(--dug-sev-{severity})")]);
    }

    /// <summary>
    /// Find the missing background of a hovered body row
    /// </summary>
    /// <returns>One text when no hover rule of a table row sets the subtle surface</returns>
    private static IEnumerable<string> FindHoverRowMismatches()
    {
        var hovered = GetEntries().Where(rule => rule.Context.Length == 0
                                                 && rule.Entry.Contains(".section-table", StringComparison.Ordinal)
                                                 && rule.Entry.Contains("mud-table-row", StringComparison.Ordinal)
                                                 && rule.Entry.Contains(":hover", StringComparison.Ordinal))
                                  .Select(rule => ReadBackground(ToDeclarationMap(rule.Body)).GetValueOrDefault("background"))
                                  .ToList();

        return hovered.Contains("var(--dug-surface-subtle)") ? [] : [".section-table: a hovered body row must take var(--dug-surface-subtle)"];
    }

    /// <summary>
    /// Tell whether a selector is a first or last body cell of a table
    /// </summary>
    /// <param name="entry">Selector</param>
    /// <returns><c>true</c> for a first or last child body cell selector</returns>
    private static bool IsBodyEdgeCellEntry(string entry)
    {
        return entry.Contains(".mud-table-body", StringComparison.Ordinal)
               && entry.Contains(".mud-table-cell", StringComparison.Ordinal)
               && _edgePattern.IsMatch(entry);
    }

    /// <summary>
    /// Find the missing 20 px padding of the first and the last body cell
    /// </summary>
    /// <param name="edgeRules">Rules of first and last body cells that set a padding</param>
    /// <returns>One text per missing side</returns>
    private static IEnumerable<string> FindMissingEdgePadding(List<(string Entry, string Body, string Context)> edgeRules)
    {
        foreach (var edge in new[] { "first", "last" })
        {
            var found = edgeRules.Where(rule => rule.Context != RowCardContext && rule.Entry.Contains($":{edge}-", StringComparison.Ordinal))
                                 .SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body))
                                 .Any(declaration => declaration.Name.StartsWith("padding", StringComparison.Ordinal) && NormalizeLength(declaration.Name, declaration.Value).Contains("20", StringComparison.Ordinal));

            if (found == false)
            {
                yield return $"No rule gives the {edge} body cell 20px padding";
            }
        }
    }

    /// <summary>
    /// Check a selector of a button color rule: it names a color the rule styles, no other, and excludes disabled buttons
    /// </summary>
    /// <param name="entry">Selector</param>
    /// <returns>One text per problem</returns>
    private static List<string> FindButtonSelectorMismatches(string entry)
    {
        var mismatches = new List<string>();
        var colors = _buttonColorPattern.Matches(entry)
                                        .Select(match => (Variant: match.Groups[1].Value, Color: match.Groups[2].Value))
                                        .ToList();

        if (colors.Count == 0)
        {
            mismatches.Add($"{entry} sets a button color without naming a color");
        }

        mismatches.AddRange(colors.Where(color => IsStyledColor(color.Variant, color.Color) == false)
                                  .Select(color => $"{entry} matches {color.Variant} buttons of the color {color.Color}"));

        if (entry.Contains(EnabledOnly, StringComparison.Ordinal) == false)
        {
            mismatches.Add($"{entry} does not exclude disabled buttons");
        }

        return mismatches;
    }

    /// <summary>
    /// Tell whether the stylesheet styles buttons of a variant and color
    /// </summary>
    /// <param name="variant">Variant class suffix</param>
    /// <param name="color">Color class suffix</param>
    /// <returns><c>true</c> for filled primary, outlined default and outlined primary</returns>
    private static bool IsStyledColor(string variant, string color)
    {
        return (variant == "filled" && color == "primary")
               || (variant == "outlined" && color is "default" or "primary");
    }

    /// <summary>
    /// Find the missing color rule of a variant and color
    /// </summary>
    /// <param name="buttonRules">Color rules of buttons</param>
    /// <param name="variant">Variant class suffix</param>
    /// <param name="color">Color class suffix</param>
    /// <returns>One text when no rule names the variant and color</returns>
    private static IEnumerable<string> FindMissingButtonRule(List<(string Entry, string Body, string Context)> buttonRules, string variant, string color)
    {
        var found = buttonRules.Any(rule => IsButtonKind(rule.Entry, variant, color));

        return found ? [] : [$"No color rule matches {variant} buttons of the color {color}"];
    }

    /// <summary>
    /// Tell whether a selector names the button class of a variant and color
    /// </summary>
    /// <param name="entry">Selector</param>
    /// <param name="variant">Variant class suffix</param>
    /// <param name="color">Color class suffix</param>
    /// <returns><c>true</c> when the selector names <c>.mud-button-{variant}-{color}</c></returns>
    private static bool IsButtonKind(string entry, string variant, string color)
    {
        return Regex.IsMatch(entry, $@"\.mud-button-{variant}-{color}(?![\w-])", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));
    }

    /// <summary>
    /// Tell whether a selector applies to a button in a state: its positive state pseudo classes are at most the state, and it does not negate the state
    /// </summary>
    /// <param name="entry">Selector</param>
    /// <param name="state">State pseudo class, empty for the resting state</param>
    /// <returns><c>true</c> when the rule reaches a button in that state</returns>
    private static bool AppliesToState(string entry, string state)
    {
        var negated = _notGroupPattern.Matches(entry)
                                      .Select(match => match.Groups[1].Value)
                                      .ToList();

        if (state.Length > 0 && negated.Contains(state))
        {
            return false;
        }

        var positive = _notGroupPattern.Replace(entry, string.Empty);

        return _interactionStates.Where(pseudo => positive.Contains(pseudo, StringComparison.Ordinal))
                                 .All(pseudo => pseudo == state);
    }

    /// <summary>
    /// Find the background a button of a variant and color gets from the stylesheet in a state
    /// </summary>
    /// <param name="variant">Variant class suffix</param>
    /// <param name="color">Color class suffix</param>
    /// <param name="state">State pseudo class, empty for the resting state</param>
    /// <returns>Background value, <c>null</c> when no rule of the stylesheet sets one in that state</returns>
    private static string? FindStateBackground(string variant, string color, string state)
    {
        var candidates = GetEntries().Where(rule => rule.Context.Length == 0
                                                    && IsButtonKind(rule.Entry, variant, color)
                                                    && AppliesToState(rule.Entry, state)
                                                    && ReadBackground(ToDeclarationMap(rule.Body)).Count > 0)
                                     .ToList();

        var specific = candidates.Where(rule => state.Length > 0 && _notGroupPattern.Replace(rule.Entry, string.Empty).Contains(state, StringComparison.Ordinal))
                                 .ToList();

        var chosen = specific.Count > 0 ? specific : candidates;

        return chosen.Count == 0 ? null : ReadBackground(ToDeclarationMap(chosen[^1].Body))["background"];
    }

    /// <summary>
    /// Find the states of a button kind whose background the stylesheet sets to the resting one
    /// </summary>
    /// <param name="variant">Variant class suffix</param>
    /// <param name="color">Color class suffix</param>
    /// <returns>One text per state that shows no feedback, and one when the resting background is missing</returns>
    private static IEnumerable<string> FindFeedbackMismatches(string variant, string color)
    {
        var resting = FindStateBackground(variant, color, string.Empty);

        if (resting is null)
        {
            return [$"{variant} {color} buttons have no resting background rule"];
        }

        return _interactionStates.Where(state => FindStateBackground(variant, color, state) == resting)
                                 .Select(state => $"{variant} {color} buttons keep the resting background {resting} in the state {state}");
    }

    /// <summary>
    /// Merge the declarations of the rules that style a button of a variant and color at rest
    /// </summary>
    /// <param name="variant">Variant class suffix</param>
    /// <param name="color">Color class suffix</param>
    /// <returns>Property name to value</returns>
    private static Dictionary<string, string> GetRestingButtonDeclarations(string variant, string color)
    {
        var declarations = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var rule in GetEntries().Where(rule => rule.Context.Length == 0 && IsButtonKind(rule.Entry, variant, color) && AppliesToState(rule.Entry, string.Empty)))
        {
            foreach (var (name, value) in ToDeclarationMap(rule.Body))
            {
                declarations[name] = value;
            }
        }

        return declarations;
    }

    /// <summary>
    /// Find the differences of the shape rules of a button kind: the rules without the enabled-only exclusion carry the shape, those with it carry none
    /// </summary>
    /// <param name="variant">Variant class suffix</param>
    /// <param name="color">Color class suffix</param>
    /// <returns>One text per missing or different declaration or misplaced shape declaration</returns>
    private static IEnumerable<string> FindShapeMismatches(string variant, string color)
    {
        var subject = $"{variant} {color} button";
        var kindRules = GetEntries().Where(rule => rule.Context.Length == 0 && IsButtonKind(rule.Entry, variant, color) && AppliesToState(rule.Entry, string.Empty))
                                    .ToList();

        var shape = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (name, value) in kindRules.Where(rule => rule.Entry.Contains(EnabledOnly, StringComparison.Ordinal) == false).SelectMany(rule => ToDeclarationMap(rule.Body)))
        {
            shape[name] = value;
        }

        var padding = GetHorizontalPadding(shape);
        var misplaced = kindRules.Where(rule => rule.Entry.Contains(EnabledOnly, StringComparison.Ordinal))
                                 .SelectMany(rule => ToDeclarationMap(rule.Body).Keys.Where(IsShapeProperty).Select(name => $"{rule.Entry} sets {name}, which belongs in a rule that reaches disabled buttons"));

        return FindLengthMismatches(subject, shape, [("min-height", "44px")]).Concat(FindExactMismatches(subject, shape, [("border-radius", "var(--dug-radius-md)"), ("font-weight", "600")]))
                                                                             .Concat(padding == ("18", "18") ? [] : [$"{subject}: horizontal padding is {padding}, expected 18px on both sides"])
                                                                             .Concat(misplaced);
    }

    /// <summary>
    /// Tell whether a property belongs to the shape of a button
    /// </summary>
    /// <param name="name">Property name</param>
    /// <returns><c>true</c> for height, padding, radius and weight</returns>
    private static bool IsShapeProperty(string name)
    {
        return name.StartsWith("padding", StringComparison.Ordinal) || name is "min-height" or "height" or "border-radius" or "font-weight";
    }

    /// <summary>
    /// Find the differences of the primary button from the issue
    /// </summary>
    /// <param name="primary">Declarations of the primary button at rest</param>
    /// <returns>One text per missing or different declaration</returns>
    private static IEnumerable<string> FindPrimaryButtonMismatches(Dictionary<string, string> primary)
    {
        return FindExactMismatches("filled primary button", ReadBackground(primary), [("background", "var(--dug-primary)")]).Concat(FindExactMismatches("filled primary button", primary, [("color", "var(--dug-on-primary)")]));
    }

    /// <summary>
    /// Find the differences of a secondary button from the issue
    /// </summary>
    /// <param name="color">Color class suffix of the outlined button</param>
    /// <returns>One text per missing or different declaration</returns>
    private static IEnumerable<string> FindSecondaryButtonMismatches(string color)
    {
        var subject = $"outlined {color} button";
        var secondary = GetRestingButtonDeclarations("outlined", color);

        return FindExactMismatches(subject, ReadBackground(secondary), [("background", "var(--dug-surface)")]).Concat(FindExactMismatches(subject, secondary, [("color", "var(--dug-text)")]))
                                                                                                              .Concat(FindBorderMismatches(subject, secondary, "--dug-border-control"));
    }

    /// <summary>
    /// Resolve the left and right padding of a rule
    /// </summary>
    /// <param name="declarations">Declarations</param>
    /// <returns>Left and right padding in pixels, empty where none is declared</returns>
    private static (string Left, string Right) GetHorizontalPadding(Dictionary<string, string> declarations)
    {
        var left = string.Empty;
        var right = string.Empty;

        if (declarations.TryGetValue("padding", out var padding))
        {
            var box = NormalizeLength("padding", padding).Split(' ');

            left = box[^1];
            right = box[Math.Min(1, box.Length - 1)];
        }

        if (declarations.TryGetValue("padding-inline", out var inline))
        {
            var pair = NormalizeLength(string.Empty, inline).Split(' ');

            left = pair[0];
            right = pair[^1];
        }

        left = declarations.TryGetValue("padding-left", out var paddingLeft) ? NormalizeLength(string.Empty, paddingLeft) : left;
        right = declarations.TryGetValue("padding-right", out var paddingRight) ? NormalizeLength(string.Empty, paddingRight) : right;

        return (left, right);
    }

    /// <summary>
    /// Tell whether a selector styles an icon button outside the body rows of a table and apart from the shared class
    /// </summary>
    /// <param name="entry">Selector</param>
    /// <returns><c>true</c> when the selector names MudBlazor's icon button class without a body row or the shared class</returns>
    private static bool IsOutsideBodyRows(string entry)
    {
        return entry.Contains(".mud-icon-button", StringComparison.Ordinal)
               && entry.Contains(".section-table .mud-table-body ", StringComparison.Ordinal) == false
               && entry.Contains(SharedIconButton, StringComparison.Ordinal) == false;
    }

    /// <summary>
    /// Find the differences of an icon button family from the issue: 44 px, hairline border, radius and icon color, and that a rule of the family exists
    /// </summary>
    /// <param name="entries">Icon button selectors with their rule bodies</param>
    /// <param name="prefix">Selector prefix of the family</param>
    /// <returns>One text per missing or different declaration</returns>
    private static IEnumerable<string> FindIconButtonMismatches(List<(string Entry, string Body, string Context)> entries, string prefix)
    {
        var family = entries.Where(rule => rule.Entry.StartsWith(prefix, StringComparison.Ordinal)).ToList();

        if (family.Count == 0)
        {
            return [$"No rule styles {prefix}"];
        }

        var declarations = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (name, value) in family.SelectMany(rule => ToDeclarationMap(rule.Body)))
        {
            declarations[name] = value;
        }

        var sized = (declarations.ContainsKey("width") && declarations.ContainsKey("height")) ? ("width", "height") : ("min-width", "min-height");

        return FindLengthMismatches(prefix, declarations, [(sized.Item1, "44px"), (sized.Item2, "44px")]).Concat(FindExactMismatches(prefix, declarations, [("border", HairlineBorder), ("border-radius", "var(--dug-radius-md)"), ("color", "var(--dug-icon)")]));
    }

    /// <summary>
    /// Assert there is nothing to report
    /// </summary>
    /// <param name="mismatches">Findings</param>
    /// <param name="message">What must hold</param>
    private static void AssertNoMismatches(IEnumerable<string> mismatches, string message)
    {
        Assert.AreEqual(string.Empty, string.Join("; ", mismatches), message);
    }

    #endregion // Helper methods
}