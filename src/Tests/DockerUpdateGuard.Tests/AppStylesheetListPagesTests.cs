using System.Text.RegularExpressions;

using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the rules of <c>wwwroot/app.css</c> that style the list pages My Images, Observed Images, Base Images, Docker Instances and Scan History
/// </summary>
[TestClass]
public partial class AppStylesheetListPagesTests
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
    /// Media context of the narrow table layout below 1200 px
    /// </summary>
    private const string NarrowTableContext = "@media (min-width: 960.02px) and (max-width: 1199.98px)";

    /// <summary>
    /// Media context of the one-row registration form, which starts at 960 px
    /// </summary>
    private const string RegisterRowContext = "@media (min-width: 960px)";

    /// <summary>
    /// Media context of the stacked registration form, which ends below 960 px
    /// </summary>
    private const string RegisterStackContext = "@media (max-width: 959.98px)";

    /// <summary>
    /// Media context of the card layout of table rows
    /// </summary>
    private const string CardContext = "@media (max-width: 960px)";

    /// <summary>
    /// Selector of MudBlazor 9.14.0's card cell rule below 960 px, which sets <c>align-items: center</c>
    /// </summary>
    private const string MudBlazorCardCell = ".mud-sm-table .mud-table-cell";

    /// <summary>
    /// Media context below 600 px
    /// </summary>
    private const string PhoneContext = "@media (max-width: 599.98px)";

    /// <summary>
    /// Selector of the registration form row
    /// </summary>
    private const string RegisterForm = ".register-image-form";

    /// <summary>
    /// Selector of the submit button of the registration form
    /// </summary>
    private const string RegisterSubmit = ".register-image-form__submit";

    /// <summary>
    /// Class selector suffix of the span that keeps one network rate on one line
    /// </summary>
    private const string RateClass = ".docker-instances-table__rate";

    /// <summary>
    /// Time limit of the column pattern in milliseconds
    /// </summary>
    private const int RegexTimeoutMilliseconds = 5000;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Column templates that stack the fields in one column
    /// </summary>
    private static readonly string[] _stackedColumns = ["1fr", "minmax(0, 1fr)"];

    #endregion // Fields

    #region Static methods

    /// <summary>
    /// Read the horizontal padding a rule's declarations give a cell
    /// </summary>
    /// <param name="declarations">Merged declarations</param>
    /// <returns>Left and right padding, or null where none is set</returns>
    private static (string? Left, string? Right) GetHorizontalPadding(Dictionary<string, string> declarations)
    {
        var shorthand = declarations.GetValueOrDefault("padding")?.Split(' ');
        var fromShorthand = shorthand?[Math.Min(1, shorthand.Length - 1)];
        var inline = declarations.GetValueOrDefault("padding-inline") ?? fromShorthand;

        return (declarations.GetValueOrDefault("padding-left") ?? inline, declarations.GetValueOrDefault("padding-right") ?? inline);
    }

    /// <summary>
    /// Match the value of a percentage width
    /// </summary>
    /// <returns>Regular expression</returns>
    [GeneratedRegex(@"^(\d+(\.\d+)?)%$", RegexOptions.None, RegexTimeoutMilliseconds)]
    private static partial Regex CreatePercentPattern();

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify the registration form is one grid row from 960 px, with the widths of the issue, and the button lines up with the inputs
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void AppStylesheetListPagesRegisterFormIsOneRowFrom960Px()
    {
        var row = GetDeclarations(rule => IsRegisterRowOrTopLevel(rule.Context) && rule.Entry.EndsWith(RegisterForm, StringComparison.Ordinal));
        var submit = GetDeclarations(rule => IsRegisterRowOrTopLevel(rule.Context) && rule.Entry.EndsWith(RegisterSubmit, StringComparison.Ordinal));
        var offset = submit.GetValueOrDefault("margin-top") ?? submit.GetValueOrDefault("padding-top") ?? "0";

        Assert.AreEqual("grid", row.GetValueOrDefault("display"), "The form row must be a grid");
        Assert.AreEqual("1fr 2fr 2fr auto", row.GetValueOrDefault("grid-template-columns"), "The row must give the fields their proportions and the button its own width");
        Assert.AreEqual("start", row.GetValueOrDefault("align-items"), "The fields must start at the top so a validation message lengthens only its own cell, not the button's position");
        Assert.IsTrue(offset.Length > 0 && char.IsDigit(offset[0]) && offset.StartsWith('0') == false, $"The button must be offset from the top by the label height to line up with the inputs, but its offset is '{offset}'");
    }

    /// <summary>
    /// Verify the muted optional hint of the registration form stays on the line of its label
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void AppStylesheetListPagesOptionalHintStaysOnLabelLine()
    {
        var hint = GetDeclarations(rule => rule.Context.Length == 0 && rule.Entry == ".register-image-form__label .table-secondary");

        Assert.AreEqual("inline", hint.GetValueOrDefault("display"), "The hint must be inline so the label keeps one line");
        Assert.AreEqual("0", hint.GetValueOrDefault("margin-top"), "The hint must not push the label to a second line height");
    }

    /// <summary>
    /// Verify the instance name of a base image container stands beside the container link
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void AppStylesheetListPagesInstanceNameStandsBesideLink()
    {
        var instance = GetDeclarations(rule => rule.Context.Length == 0 && rule.Entry == ".base-images-table__lines .table-secondary");

        Assert.AreEqual("inline", instance.GetValueOrDefault("display"), "The instance name must be inline so it stands beside the link");
        Assert.AreEqual("0.35rem", instance.GetValueOrDefault("margin-left"), "The instance name must be separated from the link by 0.35rem");
    }

    /// <summary>
    /// Verify the fields stack in one column below 960 px
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void AppStylesheetListPagesRegisterFormStacksBelow960Px()
    {
        var row = GetDeclarations(rule => rule.Context == RegisterStackContext && rule.Entry.EndsWith(RegisterForm, StringComparison.Ordinal));
        var submit = GetDeclarations(rule => rule.Context == RegisterStackContext && rule.Entry.EndsWith(RegisterSubmit, StringComparison.Ordinal));

        Assert.Contains(row.GetValueOrDefault("grid-template-columns") ?? string.Empty, _stackedColumns, "The fields must stack in one column below 960 px");
        Assert.IsTrue(submit.GetValueOrDefault("margin-top") is null or "0", "Stacked, the button must need no label offset");
    }

    /// <summary>
    /// Verify the button takes the full width below 600 px
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void AppStylesheetListPagesRegisterButtonIsFullWidthBelow600Px()
    {
        var submit = GetDeclarations(rule => rule.Context == PhoneContext && rule.Entry.EndsWith(RegisterSubmit, StringComparison.Ordinal));

        Assert.AreEqual("100%", submit.GetValueOrDefault("width"), "The button must take the full width below 600 px");
    }

    /// <summary>
    /// Verify the memory meter is a 6 px high bar of at most 140 px that takes its colors from tokens
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void AppStylesheetListPagesMemoryMeterUsesTokensAndSize()
    {
        var track = GetDeclarations(rule => rule.Context.Length == 0 && rule.Entry.EndsWith(".dug-meter", StringComparison.Ordinal));
        var fill = GetDeclarations(rule => rule.Context.Length == 0 && rule.Entry.EndsWith(".dug-meter__fill", StringComparison.Ordinal));

        Assert.AreEqual("6px", track.GetValueOrDefault("height"), "The meter must be 6 px high");
        Assert.AreEqual("140px", track.GetValueOrDefault("max-width"), "The meter must be at most 140 px wide");
        Assert.AreEqual("var(--dug-border-inner)", track.GetValueOrDefault("background"), "The track must use the inner border token");
        Assert.AreEqual("var(--dug-chart-memory)", fill.GetValueOrDefault("background"), "The fill must use the memory chart token");
        Assert.AreEqual("var(--dug-radius-sm)", track.GetValueOrDefault("border-radius"), "The track must use the small radius token");
        Assert.AreEqual("var(--dug-radius-sm)", fill.GetValueOrDefault("border-radius"), "The fill must use the small radius token");
    }

    /// <summary>
    /// Verify the endpoint is shown in a 13 px monospace font
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void AppStylesheetListPagesEndpointIsMonospaceSmall()
    {
        var endpoint = GetDeclarations(rule => rule.Context.Length == 0 && rule.Entry.EndsWith("docker-instances-table__endpoint", StringComparison.Ordinal));

        Assert.AreEqual("var(--dug-font-mono)", endpoint.GetValueOrDefault("font-family"), "The endpoint must use the monospace font token");
        Assert.AreEqual("13px", endpoint.GetValueOrDefault("font-size"), "The endpoint must be 13 px");
    }

    /// <summary>
    /// Verify the error text of a failed run takes the danger token
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetListPagesFailedErrorUsesDangerToken()
    {
        var failed = GetDeclarations(rule => rule.Context.Length == 0 && rule.Entry.EndsWith("scan-history-table__error--failed", StringComparison.Ordinal));

        Assert.AreEqual("var(--dug-danger)", failed.GetValueOrDefault("color"), "The error of a failed run must use the danger token");
    }

    /// <summary>
    /// Verify long values of the cells that hold them wrap in the table and in the card, instead of widening the page
    /// </summary>
    /// <param name="tableClass">Class of the page's table</param>
    /// <param name="column">Column class suffix of the cell with the long value</param>
    [TestMethod]
    [TestCategory("AC10")]
    [DataRow("my-images-table", "image")]
    [DataRow("observed-images-table", "image")]
    [DataRow("base-images-table", "base-image")]
    [DataRow("docker-instances-table", "endpoint")]
    [DataRow("scan-history-table", "error")]
    public void AppStylesheetListPagesCardCellsWrapLongValues(string tableClass, string column)
    {
        var cell = GetDeclarations(rule => IsTableOrTopLevel(rule.Context) && rule.Entry.EndsWith($"{tableClass}__{column}", StringComparison.Ordinal));

        Assert.AreEqual("anywhere", cell.GetValueOrDefault("overflow-wrap"), $"The {column} cell of the table must break long values anywhere from 960 px");
    }

    /// <summary>
    /// Verify the tables are laid out fixed inside their panel from 960 px, and the column widths of each page add up to at most the full width
    /// </summary>
    /// <param name="tableClass">Class of the page's table</param>
    /// <param name="columnCount">Number of columns that have a width</param>
    /// <param name="isSingle">Whether the widths are those of the single-instance modifier</param>
    [TestMethod]
    [TestCategory("AC10")]
    [DataRow("my-images-table", 7, false)]
    [DataRow("observed-images-table", 7, false)]
    [DataRow("base-images-table", 5, false)]
    [DataRow("docker-instances-table", 8, false)]
    [DataRow("docker-instances-table", 5, true)]
    [DataRow("scan-history-table", 6, false)]
    public void AppStylesheetListPagesTablesStayInsidePanelFrom960Px(string tableClass, int columnCount, bool isSingle)
    {
        var layout = GetDeclarations(rule => IsTableContext(rule.Context) && rule.Entry.EndsWith(".dug-list-table .mud-table-root", StringComparison.Ordinal));
        var columnPattern = new Regex($@"{Regex.Escape(tableClass)}__([a-z0-9-]+)", RegexOptions.None, TimeSpan.FromMilliseconds(RegexTimeoutMilliseconds));
        var widths = new Dictionary<string, double>();

        foreach (var rule in GetEntries().Where(rule => IsTableContext(rule.Context) && rule.Entry.Contains("--single", StringComparison.Ordinal) == isSingle))
        {
            var match = columnPattern.Match(rule.Entry);
            var width = StylesheetReader.GetDeclarationList(rule.Body).FirstOrDefault(declaration => declaration.Name == "width").Value;
            var percent = CreatePercentPattern().Match(width ?? string.Empty);

            if (match.Success && percent.Success)
            {
                widths[match.Groups[1].Value] = double.Parse(percent.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        Assert.AreEqual("fixed", layout.GetValueOrDefault("table-layout"), "From 960 px the table layout must be fixed");
        Assert.AreEqual("100%", layout.GetValueOrDefault("width"), "From 960 px the table must not be wider than its panel");
        Assert.HasCount(columnCount, widths, $"Every column of {tableClass} must have a percentage width from 960 px");
        Assert.IsLessThanOrEqualTo(100.01, widths.Values.Sum(), "The column widths must not add up to more than the panel");
    }

    /// <summary>
    /// Verify head and body cells of the list tables break unbreakable words anywhere from the top-level rule, and no list table rule sets another value
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void AppStylesheetListPagesCellsBreakWordsAnywhere()
    {
        var cell = GetDeclarations(rule => rule.Context.Length == 0 && rule.Entry == ".dug-list-table .mud-table-cell");
        var others = GetEntries().Where(rule => IsTableOrTopLevel(rule.Context) && IsListTableEntry(rule.Entry))
                                 .SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body)
                                                                     .Where(declaration => declaration.Name == "overflow-wrap" && declaration.Value != "anywhere")
                                                                     .Select(declaration => $"{rule.Entry} {{ overflow-wrap: {declaration.Value} }}"))
                                 .ToList();

        Assert.AreEqual("anywhere", cell.GetValueOrDefault("overflow-wrap"), "The top-level cell rule of the list tables must break words anywhere, heads included");
        Assert.IsEmpty(others, $"No list table rule may set another overflow-wrap value: {string.Join(" | ", others)}");
    }

    /// <summary>
    /// Verify no list table rule sets <c>white-space: nowrap</c> on a cell at the top level or above 960 px, the rate span excepted
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void AppStylesheetListPagesCellsSetNoNowrap()
    {
        var offenders = GetEntries().Where(rule => IsTableOrTopLevel(rule.Context)
                                                   && IsListTableEntry(rule.Entry)
                                                   && rule.Entry.EndsWith(RateClass, StringComparison.Ordinal) == false
                                                   && StylesheetReader.GetDeclarationList(rule.Body).Any(declaration => declaration.Name == "white-space" && declaration.Value == "nowrap"))
                                    .Select(rule => rule.Entry)
                                    .ToList();

        Assert.IsEmpty(offenders, $"No cell of a list table may be nowrap, but these are: {string.Join(" | ", offenders)}");
    }

    /// <summary>
    /// Verify the column shares above 960 px are exactly the planned ones, per page and for the single-instance modifier
    /// </summary>
    /// <param name="tableClass">Class of the page's table</param>
    /// <param name="isSingle">Whether the shares are those of the single-instance modifier</param>
    /// <param name="columns">Column class suffixes in column order, comma separated</param>
    /// <param name="shares">Expected percentage shares in column order, comma separated</param>
    [TestMethod]
    [TestCategory("AC2")]
    [TestCategory("AC16")]
    [DataRow("my-images-table", false, "name,image,status,scan,running,runtime,vulnerabilities", "13,17,12.5,13,10,9,25.5")]
    [DataRow("observed-images-table", false, "name,image,status,scan,updates,runtime,vulnerabilities", "13,18,12.5,13,8,10,25.5")]
    [DataRow("base-images-table", false, "base-image,parents,containers,observed,vulnerabilities", "19,28.2,23.7,11.1,18")]
    [DataRow("docker-instances-table", false, "name,endpoint,connection,scan,cpu,memory,network,containers", "10,13.5,12.5,14,10,10,18,12")]
    [DataRow("docker-instances-table", true, "name,endpoint,connection,scan,containers", "18,30,14,22,16")]
    [DataRow("scan-history-table", false, "type,status,trigger,target,started,error", "18,14,11.5,16.5,13,27")]
    public void AppStylesheetListPagesColumnSharesFrom960Px(string tableClass, bool isSingle, string columns, string shares)
    {
        var names = columns.Split(',');
        var expected = shares.Split(',').Select(share => double.Parse(share, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        var actual = GetColumnShares(tableClass, isSingle);

        Assert.HasCount(names.Length, actual, $"Every column of {tableClass} must have a percentage share");

        for (var index = 0; index < names.Length; index++)
        {
            Assert.AreEqual(expected[index], actual.GetValueOrDefault(names[index]), 0.001, $"The {names[index]} column of {tableClass} (single: {isSingle}) must have the planned share");
        }

        Assert.AreEqual(100.0, expected.Sum(), 0.001, "The planned shares must add up to the full width");
    }

    /// <summary>
    /// Verify between 960.02 and 1199.98 px the cells of the two image tables have 8 px of inner padding
    /// </summary>
    /// <param name="tableClass">Class of the page's table</param>
    [TestMethod]
    [TestCategory("AC16")]
    [DataRow("my-images-table")]
    [DataRow("observed-images-table")]
    public void AppStylesheetListPagesImageTablesNarrowPaddingBelow1200Px(string tableClass)
    {
        var cell = GetDeclarations(rule => rule.Context == NarrowTableContext
                                           && rule.Entry.Contains($".{tableClass} ", StringComparison.Ordinal)
                                           && rule.Entry.EndsWith(".mud-table-cell", StringComparison.Ordinal));
        var (left, right) = GetHorizontalPadding(cell);

        Assert.AreEqual("8px", left, $"The cells of {tableClass} must have 8 px of left padding between 960.02 and 1199.98 px");
        Assert.AreEqual("8px", right, $"The cells of {tableClass} must have 8 px of right padding between 960.02 and 1199.98 px");
    }

    /// <summary>
    /// Verify the status chip of the two image tables may wrap at its spaces
    /// </summary>
    /// <param name="tableClass">Class of the page's table</param>
    [TestMethod]
    [TestCategory("AC16")]
    [DataRow("my-images-table")]
    [DataRow("observed-images-table")]
    public void AppStylesheetListPagesStatusChipMayWrap(string tableClass)
    {
        var chip = GetDeclarations(rule => IsTableOrTopLevel(rule.Context)
                                           && rule.Entry.Contains(tableClass, StringComparison.Ordinal)
                                           && rule.Entry.EndsWith(".dug-chip", StringComparison.Ordinal));

        Assert.AreEqual("normal", chip.GetValueOrDefault("white-space"), $"The status chip of {tableClass} must be allowed to wrap");
    }

    /// <summary>
    /// Verify each network rate span stays on one line
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void AppStylesheetListPagesNetworkRateStaysOnOneLine()
    {
        var rate = GetDeclarations(rule => rule.Context.Length == 0 && rule.Entry.EndsWith(RateClass, StringComparison.Ordinal));

        Assert.AreEqual("nowrap", rate.GetValueOrDefault("white-space"), "Each network rate must stay on one line");
    }

    /// <summary>
    /// Verify the card cells that hold several lines stack them left aligned, and the rescan control takes the full width of the card
    /// </summary>
    [TestMethod]
    [TestCategory("AC10")]
    public void AppStylesheetListPagesStackedCellsStackLinesAndRescanIsFullWidth()
    {
        var stacked = GetDeclarations(rule => rule.Context == CardContext && rule.Entry.EndsWith(".mud-table-cell.dug-list-table__stacked", StringComparison.Ordinal));
        var rescan = GetDeclarations(rule => rule.Context == CardContext && rule.Entry.EndsWith(".dug-list-table .dug-list-table__stacked .vulnerability-rescan-control", StringComparison.Ordinal));

        Assert.AreEqual("column", stacked.GetValueOrDefault("flex-direction"), "A stacked cell must stack its lines in the card");
        Assert.AreEqual("flex-start", stacked.GetValueOrDefault("align-items"), "A stacked cell must align its lines to the left");
        Assert.IsTrue(stacked.ContainsKey("gap"), "A stacked cell must space its lines");
        Assert.AreEqual("100%", rescan.GetValueOrDefault("width"), "The rescan control must take the full width of the card");
    }

    /// <summary>
    /// Verify the rule that stacks a list page card cell outranks every card rule that centers cells, and MudBlazor's own card cell rule
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void AppStylesheetListPagesStackedCellRuleOutranksCardCellRules()
    {
        var stacked = GetEntries().Where(rule => rule.Context == CardContext
                                                 && rule.Entry.EndsWith("dug-list-table__stacked", StringComparison.Ordinal)
                                                 && rule.Body.Contains("flex-direction", StringComparison.Ordinal))
                                  .Select(rule => rule.Entry)
                                  .ToList();
        var competitors = GetEntries().Where(rule => rule.Context == CardContext
                                                     && rule.Entry.EndsWith(".mud-table-cell", StringComparison.Ordinal)
                                                     && StylesheetReader.GetDeclarationList(rule.Body).Any(declaration => declaration.Name == "align-items"))
                                      .Select(rule => rule.Entry)
                                      .Append(MudBlazorCardCell)
                                      .ToList();

        Assert.HasCount(1, stacked, "Exactly one card rule must stack the cells of the list pages");

        var stackedSpecificity = StylesheetReader.GetSpecificity(stacked[0]);
        var outranked = competitors.Where(entry => stackedSpecificity.CompareTo(StylesheetReader.GetSpecificity(entry)) <= 0)
                                   .ToList();

        Assert.IsEmpty(outranked, $"'{stacked[0]}' must outrank every card cell rule that sets align-items, but does not outrank: {string.Join(" | ", outranked)}");
    }

    #endregion // Methods

    #region Helper methods

    /// <summary>
    /// Determine whether a media context is the table layout above 960 px
    /// </summary>
    /// <param name="context">Media context, empty at the top level</param>
    /// <returns><c>true</c> for the table layout context</returns>
    private static bool IsTableContext(string context)
    {
        return context == TableContext;
    }

    /// <summary>
    /// Determine whether a media context is the top level or the table layout from 960 px
    /// </summary>
    /// <param name="context">Media context, empty at the top level</param>
    /// <returns><c>true</c> for the top level or the table layout context</returns>
    private static bool IsTableOrTopLevel(string context)
    {
        return context.Length == 0 || IsTableContext(context);
    }

    /// <summary>
    /// Determine whether a media context is the top level or the one-row registration form from 960 px
    /// </summary>
    /// <param name="context">Media context, empty at the top level</param>
    /// <returns><c>true</c> for the top level or the one-row form context</returns>
    private static bool IsRegisterRowOrTopLevel(string context)
    {
        return context.Length == 0 || context == RegisterRowContext;
    }

    /// <summary>
    /// Determine whether a selector belongs to one of the five list tables
    /// </summary>
    /// <param name="entry">Selector</param>
    /// <returns><c>true</c> for a selector naming the list table class or a page's table class</returns>
    private static bool IsListTableEntry(string entry)
    {
        return entry.Contains(".dug-list-table", StringComparison.Ordinal)
               || entry.Contains("my-images-table", StringComparison.Ordinal)
               || entry.Contains("observed-images-table", StringComparison.Ordinal)
               || entry.Contains("base-images-table", StringComparison.Ordinal)
               || entry.Contains("docker-instances-table", StringComparison.Ordinal)
               || entry.Contains("scan-history-table", StringComparison.Ordinal);
    }

    /// <summary>
    /// Read the percentage widths of the columns of a table above 960 px
    /// </summary>
    /// <param name="tableClass">Class of the page's table</param>
    /// <param name="isSingle">Whether the widths are those of the single-instance modifier</param>
    /// <returns>Column class suffix to percentage</returns>
    private static Dictionary<string, double> GetColumnShares(string tableClass, bool isSingle)
    {
        var columnPattern = new Regex($@"{Regex.Escape(tableClass)}__([a-z0-9-]+)", RegexOptions.None, TimeSpan.FromMilliseconds(RegexTimeoutMilliseconds));
        var widths = new Dictionary<string, double>();

        foreach (var rule in GetEntries().Where(rule => IsTableContext(rule.Context) && rule.Entry.Contains("--single", StringComparison.Ordinal) == isSingle))
        {
            var match = columnPattern.Match(rule.Entry);
            var width = StylesheetReader.GetDeclarationList(rule.Body).FirstOrDefault(declaration => declaration.Name == "width").Value;
            var percent = CreatePercentPattern().Match(width ?? string.Empty);

            if (match.Success && percent.Success)
            {
                widths[match.Groups[1].Value] = double.Parse(percent.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        return widths;
    }

    /// <summary>
    /// Merge the declarations of the rules matching the predicate
    /// </summary>
    /// <param name="match">Rule predicate</param>
    /// <returns>Property name to value, later rules winning</returns>
    private static Dictionary<string, string> GetDeclarations(Func<(string Entry, string Body, string Context), bool> match)
    {
        var merged = new Dictionary<string, string>();

        foreach (var rule in GetEntries().Where(match))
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