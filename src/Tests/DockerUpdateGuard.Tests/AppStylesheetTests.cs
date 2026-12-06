using System.Reflection;
using System.Text.RegularExpressions;

using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the shipped stylesheet <c>wwwroot/app.css</c>: tokens, banned constructs, fonts and the rules of the flat refresh
/// </summary>
[TestClass]
public class AppStylesheetTests
{
    #region Constants

    /// <summary>
    /// Selector of the dark token block: it reaches the document root while the layout is dark
    /// </summary>
    private const string DarkBlockSelector = ":is(.dug-dark, :root:has(.dug-dark))";

    /// <summary>
    /// Minimum contrast of a text against its background (WCAG AA for normal text)
    /// </summary>
    private const double MinimumContrast = 4.5;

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

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Tokens of issue #451 section 1 with the severity, scan and network values of issue #631: name, light value, dark value (null when the table gives none)
    /// </summary>
    private static readonly (string Name, string Light, string? Dark)[] _tokens = [
                                                                                      ("--dug-bg-page", "#F6F7F9", "#0F1216"),
                                                                                      ("--dug-surface", "#FFFFFF", "#171B21"),
                                                                                      ("--dug-surface-subtle", "#FAFBFC", "#1B2027"),
                                                                                      ("--dug-border", "#E3E6EB", "#272D36"),
                                                                                      ("--dug-border-inner", "#EEF0F3", "#20262E"),
                                                                                      ("--dug-border-control", "#C9CED6", "#3A424E"),
                                                                                      ("--dug-text", "#16191D", "#E7EAEE"),
                                                                                      ("--dug-text-muted", "#5B6471", "#9BA5B3"),
                                                                                      ("--dug-icon", "#3D4551", "#C5CCD6"),
                                                                                      ("--dug-primary", "#2563EB", "#7AA7FF"),
                                                                                      ("--dug-on-primary", "#FFFFFF", "#0F1216"),
                                                                                      ("--dug-link", "#1D4ED8", "#7AA7FF"),
                                                                                      ("--dug-attention", "#B54708", "#F2A54A"),
                                                                                      ("--dug-danger", "#B42318", "#FF8A80"),
                                                                                      ("--dug-success", "#067647", "#5FD39A"),
                                                                                      ("--dug-info", "#1D4ED8", "#9CC0FF"),
                                                                                      ("--dug-sev-critical", "#66180F", "#FFC3BE"),
                                                                                      ("--dug-sev-high", "#94310A", "#E8975E"),
                                                                                      ("--dug-sev-medium", "#9A6412", "#AC8120"),
                                                                                      ("--dug-sev-low", "#8692A3", "#5E6A7B"),
                                                                                      ("--dug-scan-succeeded", "#7B93AD", "#576A84"),
                                                                                      ("--dug-scan-partial", "#9A6412", "#AC8120"),
                                                                                      ("--dug-scan-failed", "#66180F", "#FFC3BE"),
                                                                                      ("--dug-scan-pending", "#5B6471", "#9BA5B3"),
                                                                                      ("--dug-chart-cpu", "#2563EB", "#7AA7FF"),
                                                                                      ("--dug-chart-cpu-fill", "#E8EFFD", "#172A4D"),
                                                                                      ("--dug-chart-memory", "#6D4AC4", "#A98BEB"),
                                                                                      ("--dug-chart-memory-fill", "#EFEAFA", "#2A2145"),
                                                                                      ("--dug-chart-net-rx", "#0B554F", "#4FD1C5"),
                                                                                      ("--dug-chart-net-tx", "#B54708", "#DB7E10"),
                                                                                      ("--dug-radius-lg", "8px", null),
                                                                                      ("--dug-radius-md", "6px", null),
                                                                                      ("--dug-radius-xs", "2px", null),
                                                                                      ("--dug-radius-sm", "4px", null),
                                                                                      ("--dug-font-text", "Inter, \"Segoe UI\", Arial, Helvetica, sans-serif", null),
                                                                                      ("--dug-font-display", "\"Space Grotesk\", Inter, \"Segoe UI\", Arial, sans-serif", null),
                                                                                      ("--dug-font-mono", "ui-monospace, SFMono-Regular, Menlo, Consolas, monospace", null),
                                                                                      ("--dug-transition", "0.18s ease", null),
                                                                                  ];

    /// <summary>
    /// Chip tokens of issue #451 section 1: chip name, light background, light text, dark background, dark text
    /// </summary>
    private static readonly (string Chip, string LightBackground, string LightText, string DarkBackground, string DarkText)[] _chips = [
                                                                                                                                           ("critical", "#7A1C12", "#FFFFFF", "#FF7B72", "#1A0B0A"),
                                                                                                                                           ("high", "#FFF1E6", "#9A3D00", "#3A2413", "#FFB877"),
                                                                                                                                           ("medium", "#FDF3D7", "#7A5200", "#3A3013", "#F0CF7A"),
                                                                                                                                           ("low", "#EEF0F3", "#3D4551", "#272D36", "#C5CCD6"),
                                                                                                                                           ("success", "#E6F4EC", "#05603A", "#12301F", "#7BD8A4"),
                                                                                                                                           ("info", "#E8EFFD", "#1D4ED8", "#172A4D", "#9CC0FF"),
                                                                                                                                       ];

    /// <summary>
    /// Text tokens whose contrast is checked on each ground
    /// </summary>
    private static readonly string[] _textTokens = [
                                                       "--dug-text",
                                                       "--dug-text-muted",
                                                       "--dug-icon",
                                                       "--dug-primary",
                                                       "--dug-link",
                                                       "--dug-attention",
                                                       "--dug-danger",
                                                       "--dug-success",
                                                       "--dug-info",
                                                   ];

    /// <summary>
    /// Classes of the assessment card that must stay in the stylesheet
    /// </summary>
    private static readonly string[] _assessmentCardClasses = [".summary-card__detail-toggle", ".summary-card__detail", ".summary-remediation"];

    /// <summary>
    /// Selectors the wide layout hides
    /// </summary>
    private static readonly string[] _wideHiddenSelectors = [".app-header__menu-button", ".app-drawer", ".mud-drawer-overlay"];

    /// <summary>
    /// Accepted spellings of 14 px
    /// </summary>
    private static readonly string[] _linkFontSizes = ["14px", "0.875rem"];

    /// <summary>
    /// Accepted spellings of 16 px
    /// </summary>
    private static readonly string[] _titleFontSizes = ["16px", "1rem"];

    /// <summary>
    /// Selectors that share the side padding of the content
    /// </summary>
    private static readonly string[] _paddedSelectors = [".page-container", ".app-header__inner"];

    /// <summary>
    /// Ground tokens text is drawn on
    /// </summary>
    private static readonly string[] _groundTokens = [
                                                         "--dug-bg-page",
                                                         "--dug-surface",
                                                         "--dug-surface-subtle",
                                                     ];

    /// <summary>
    /// Tokens removed by the refresh
    /// </summary>
    private static readonly string[] _removedTokens = [
                                                          "--dug-secondary",
                                                          "--dug-primary-strong",
                                                          "--dug-warning",
                                                          "--dug-shadow-card",
                                                          "--dug-shadow-hover",
                                                          "--dug-blur",
                                                          "--dug-bg-gradient",
                                                          "--dug-surface-solid",
                                                          "--dug-text-faint",
                                                      ];

    /// <summary>
    /// Properties that take a color
    /// </summary>
    private static readonly Regex _colorPropertyPattern = new("^(color|background|background-color|border|border-(top|right|bottom|left)(-color)?|border-color|outline|outline-color|fill|stroke|text-decoration|text-decoration-color|caret-color|accent-color|column-rule)$",
                                                              RegexOptions.CultureInvariant,
                                                              TimeSpan.FromSeconds(5));

    /// <summary>
    /// Color notations and hexadecimal colors a rule outside the token blocks may not carry
    /// </summary>
    private static readonly Regex _colorLiteralPattern = new(@"#[0-9a-fA-F]{3,8}\b|\b(rgb|rgba|hsl|hsla|hwb|lab|lch|oklab|oklch|color)\(",
                                                             RegexOptions.CultureInvariant,
                                                             TimeSpan.FromSeconds(5));

    /// <summary>
    /// Named colors a color property of a rule outside the token blocks may not carry
    /// </summary>
    private static readonly Regex _namedColorPattern = new("(?<![\\w-])(white|black|red|green|blue|gray|grey|orange|yellow|purple|pink|silver|navy|teal|cyan|magenta|brown|maroon|lime|olive|aqua|gold|indigo|violet|coral|crimson|salmon|tomato)(?![\\w-])",
                                                           RegexOptions.CultureInvariant | RegexOptions.IgnoreCase,
                                                           TimeSpan.FromSeconds(5));

    /// <summary>
    /// Reference to a design token, written as var(--dug-name
    /// </summary>
    private static readonly Regex _tokenReferencePattern = new(@"var\(\s*(?<name>--dug-[\w-]+)",
                                                               RegexOptions.CultureInvariant,
                                                               TimeSpan.FromSeconds(5));

    /// <summary>
    /// Token value that is a hexadecimal color
    /// </summary>
    private static readonly Regex _hexColorPattern = new(@"^#[0-9a-fA-F]{3,8}$",
                                                         RegexOptions.CultureInvariant,
                                                         TimeSpan.FromSeconds(5));

    /// <summary>
    /// Box shadow declaration of a stylesheet
    /// </summary>
    private static readonly Regex _boxShadowPattern = new(@"box-shadow\s*:\s*([^;}]+)",
                                                          RegexOptions.CultureInvariant,
                                                          TimeSpan.FromSeconds(5));

    /// <summary>
    /// An http(s) address or a protocol-relative url() target
    /// </summary>
    private static readonly Regex _externalAddressPattern = new(@"https?://|url\(\s*[""']?//",
                                                                RegexOptions.CultureInvariant | RegexOptions.IgnoreCase,
                                                                TimeSpan.FromSeconds(5));

    #endregion // Fields

    #region Static methods

    /// <summary>
    /// Contrast pairs of both themes: theme, text token, ground token
    /// </summary>
    /// <returns>Rows of theme, text token and ground token</returns>
    public static IEnumerable<object[]> GetContrastPairs()
    {
        foreach (var theme in new[] { "light", "dark" })
        {
            foreach (var textToken in _textTokens)
            {
                foreach (var groundToken in _groundTokens)
                {
                    yield return [theme, textToken, groundToken];
                }
            }

            yield return [theme, "--dug-on-primary", "--dug-primary"];

            yield return [theme, "--dug-chip-high-fg", "--dug-surface"];

            foreach (var chip in _chips)
            {
                yield return [theme, $"--dug-chip-{chip.Chip}-fg", $"--dug-chip-{chip.Chip}-bg"];
            }
        }
    }

    /// <summary>
    /// Name a contrast row by its pair
    /// </summary>
    /// <param name="methodInfo">Test method</param>
    /// <param name="data">Data row</param>
    /// <returns>Display name</returns>
    public static string GetPairDisplayName(MethodInfo methodInfo, object?[] data)
    {
        return $"{methodInfo.Name} ({data[0]}: {data[1]} on {data[2]})";
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify the stylesheet carries no blur, no gradient and no box shadow that is neither <c>none</c> nor an inset line
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void AppStylesheetContainsNoBlurGradientOrElevationShadow()
    {
        var css = StylesheetReader.StripComments(ReadStylesheet());

        Assert.DoesNotContain("backdrop-filter", css, "The stylesheet must not blur what is behind a surface");
        Assert.DoesNotContain("blur(", css, "The stylesheet must not blur anything");
        Assert.DoesNotContain("gradient(", css, "The stylesheet must not draw a gradient");
        AssertNoMismatches(FindElevationShadows(css), "Every box-shadow must be none or an inset line");
    }

    /// <summary>
    /// Verify a rule removes the elevation shadow of each switch thumb size of MudBlazor (<c>box-shadow: none</c>), matching the thumb class as a whole name
    /// </summary>
    /// <param name="size">Thumb size suffix</param>
    [TestMethod]
    [TestCategory("AC11")]
    [DataRow("small")]
    [DataRow("medium")]
    [DataRow("large")]
    public void AppStylesheetSwitchThumbHasNoElevationShadow(string size)
    {
        var thumbClass = $"mud-switch-thumb-{size}";
        var pattern = new Regex($@"(?<![A-Za-z0-9_-])\.{Regex.Escape(thumbClass)}(?![A-Za-z0-9_-])", RegexOptions.None, TimeSpan.FromSeconds(5));

        var flattened = StylesheetReader.GetRules(StylesheetReader.StripComments(ReadStylesheet()))
                                        .Where(rule => StylesheetReader.SplitTopLevel(rule.Selector, ',').Any(entry => pattern.IsMatch(entry)))
                                        .Any(rule => StylesheetReader.GetDeclarationList(rule.Body).Any(declaration => declaration.Name == "box-shadow" && declaration.Value == "none"));

        Assert.IsTrue(flattened, $"A rule must set box-shadow: none for .{thumbClass}, because MudBlazor draws an elevation shadow on the thumb");
    }

    /// <summary>
    /// Verify none of the removed tokens is declared or used
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    [TestCategory("AC4")]
    public void AppStylesheetContainsNoRemovedToken()
    {
        var css = StylesheetReader.StripComments(ReadStylesheet());

        var found = _removedTokens.Where(token => Regex.IsMatch(css, Regex.Escape(token) + @"(?![\w-])", RegexOptions.None, TimeSpan.FromSeconds(5)))
                                  .ToList();

        AssertNoMismatches(found, "No removed token may remain declared or referenced");
    }

    /// <summary>
    /// Verify no rule styles a class the refresh removed, matching whole class names only (<c>.summary-card</c> is not <c>.summary-card__detail</c>, <c>.page-header</c> is not <c>.dug-page-header</c>); a name ending in an asterisk stands for every class that starts with it
    /// </summary>
    /// <param name="className">Class name without the dot</param>
    [TestMethod]
    [TestCategory("AC10")]
    [DataRow("hero-panel")]
    [DataRow("hero-description")]
    [DataRow("hero-meta-card")]
    [DataRow("metric-card*")]
    [DataRow("metric-label")]
    [DataRow("metric-value")]
    [DataRow("summary-card")]
    [DataRow("summary-grid")]
    [DataRow("summary-label")]
    [DataRow("summary-value")]
    [DataRow("page-eyebrow")]
    [DataRow("section-eyebrow")]
    [DataRow("details-grid")]
    [DataRow("dug-skeleton-card")]
    [DataRow("centered-panel")]
    [DataRow("muted-text")]
    [DataRow("page-description")]
    [DataRow("page-header")]
    [DataRow("section-description")]
    [DataRow("section-header")]
    [DataRow("section-paper")]
    public void AppStylesheetContainsNoRuleForRemovedClass(string className)
    {
        var isPrefix = className.EndsWith('*');
        var name = className.TrimEnd('*');

        var found = GetStyledClassNames().Where(styled => isPrefix ? styled.StartsWith(name, StringComparison.Ordinal) : styled == name)
                                         .Select(styled => $".{styled}")
                                         .ToList();

        AssertNoMismatches(found, $"No selector may name the removed class .{className}");
    }

    /// <summary>
    /// Verify every class the stylesheet styles (MudBlazor's own excepted) is used by the application: its whole name occurs in a razor, C# or JavaScript file of the host project, or the part of a modifier name up to its last double dash does
    /// </summary>
    [TestMethod]
    [TestCategory("AC10")]
    public void AppStylesheetEveryStyledClassIsUsedByTheApplication()
    {
        var sources = ReadHostSources();

        var unused = GetStyledClassNames().Where(name => name.StartsWith("mud-", StringComparison.Ordinal) == false)
                                          .Where(name => IsClassUsed(sources, name) == false)
                                          .Select(name => $".{name}")
                                          .ToList();

        AssertNoMismatches(unused, "Every styled class must be used by the application");
    }

    /// <summary>
    /// Verify the only rule that names the dark class is the dark token block, and it holds nothing but custom properties
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    [TestCategory("AC2")]
    public void AppStylesheetHasNoDarkRuleBesideTokenBlock()
    {
        var darkRules = StylesheetReader.GetRules(ReadStylesheet())
                                        .Where(rule => rule.Selector.Contains(".dug-dark", StringComparison.Ordinal))
                                        .ToList();

        Assert.HasCount(1, darkRules, "Exactly one rule may name .dug-dark: the dark token block");
        Assert.AreEqual(DarkBlockSelector, darkRules[0].Selector, "The dark token block must use the document-wide selector");

        var declarations = StylesheetReader.GetDeclarationList(darkRules[0].Body);
        var customProperties = StylesheetReader.GetCustomProperties(darkRules[0].Body);

        Assert.HasCount(declarations.Count, customProperties, "The dark token block must hold only custom properties");
    }

    /// <summary>
    /// Verify the light root declares the light color scheme through a token and the dark token block switches the token to dark
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void AppStylesheetDarkThemeSetsDarkColorScheme()
    {
        var css = ReadStylesheet();
        var root = StylesheetReader.GetDeclarations(css, ":root");
        var dark = StylesheetReader.GetDeclarations(css, DarkBlockSelector);

        Assert.AreEqual("light", root.GetValueOrDefault("--dug-color-scheme"), ":root must declare the light color scheme token");
        Assert.AreEqual("var(--dug-color-scheme)", root.GetValueOrDefault("color-scheme"), ":root must apply the color scheme token to the browser");
        Assert.AreEqual("dark", dark.GetValueOrDefault("--dug-color-scheme"), "The dark token block must switch the color scheme token to dark");
    }

    /// <summary>
    /// Verify rules outside the two token blocks use no color literal, only token references, inherit, transparent, currentColor or a color-mix of tokens
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void AppStylesheetRulesOutsideTokenBlocksUseOnlyTokenColors()
    {
        var offenders = GetRulesOutsideTokenBlocks().SelectMany(FindColorLiterals).ToList();

        AssertNoMismatches(offenders, "Outside the token blocks every color must be a token reference");
    }

    /// <summary>
    /// Verify every radius declaration outside the token blocks is a radius token reference, 0 or 50%
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void AppStylesheetRulesOutsideTokenBlocksUseOnlyTokenRadii()
    {
        var offenders = GetRulesOutsideTokenBlocks().SelectMany(FindRadiusLiterals).ToList();

        AssertNoMismatches(offenders, "Outside the token blocks every radius must be a radius token reference, 0 or 50%");
    }

    /// <summary>
    /// Verify every font-family and font declaration outside the token blocks is a font token reference or inherit
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void AppStylesheetRulesOutsideTokenBlocksUseOnlyTokenFonts()
    {
        var offenders = GetRulesOutsideTokenBlocks().SelectMany(FindFontLiterals).ToList();

        AssertNoMismatches(offenders, "Outside the token blocks every font family must be a font token reference or inherit");
    }

    /// <summary>
    /// Verify every token the stylesheet references is declared in :root, every dark token is declared in :root, and every light color token has a dark value
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void AppStylesheetEveryReferencedTokenIsDeclaredForBothThemes()
    {
        var light = ThemeTokenReader.ReadLightTokens();
        var dark = ThemeTokenReader.ReadDarkBlockTokens();

        var referenced = _tokenReferencePattern.Matches(StylesheetReader.StripComments(ReadStylesheet()))
                                               .Select(match => match.Groups["name"].Value)
                                               .Distinct()
                                               .ToList();

        var undeclared = referenced.Where(name => light.ContainsKey(name) == false)
                                   .Select(name => $"{name} is referenced but not declared in :root");

        var darkOnly = dark.Keys.Where(name => light.ContainsKey(name) == false)
                                .Select(name => $"{name} is declared in the dark block but not in :root");

        var lightOnly = light.Where(token => _hexColorPattern.IsMatch(token.Value) && dark.ContainsKey(token.Key) == false)
                             .Select(token => $"{token.Key} is a color of :root without a dark value");

        AssertNoMismatches(undeclared.Concat(darkOnly).Concat(lightOnly), "Every referenced token must be declared, and every color token must exist in both themes");
    }

    /// <summary>
    /// Verify :root holds every light token of the issue's tables with its light value
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    [TestCategory("AC4")]
    [TestCategory("AC3")]
    public void AppStylesheetRootBlockHoldsEveryLightToken()
    {
        var properties = ThemeTokenReader.ReadLightTokens();

        var expected = _tokens.Select(token => (token.Name, token.Light))
                              .Concat(_chips.SelectMany(chip => new[] { ($"--dug-chip-{chip.Chip}-bg", chip.LightBackground), ($"--dug-chip-{chip.Chip}-fg", chip.LightText) }));

        AssertNoMismatches(FindTokenMismatches(properties, expected), "The :root block must hold every light token");
    }

    /// <summary>
    /// Verify the dark block holds every token of the issue's tables that has a dark value, with that value
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    [TestCategory("AC4")]
    public void AppStylesheetDarkBlockHoldsEveryDarkToken()
    {
        var properties = ThemeTokenReader.ReadDarkBlockTokens();

        var expected = _tokens.Where(token => token.Dark is not null)
                              .Select(token => (token.Name, token.Dark!))
                              .Concat(_chips.SelectMany(chip => new[] { ($"--dug-chip-{chip.Chip}-bg", chip.DarkBackground), ($"--dug-chip-{chip.Chip}-fg", chip.DarkText) }));

        AssertNoMismatches(FindTokenMismatches(properties, expected), "The dark block must hold every dark token");
    }

    /// <summary>
    /// Verify the dark block reaches the whole document while the layout carries the dark class and wins over :root
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void AppStylesheetDarkBlockAppliesToDocumentWhileLayoutIsDark()
    {
        var rules = StylesheetReader.GetRules(ReadStylesheet()).ToList();

        var rootIndex = rules.FindIndex(rule => rule.Selector == ":root");
        var darkIndex = rules.FindIndex(rule => rule.Selector == DarkBlockSelector);

        Assert.IsGreaterThanOrEqualTo(0, rootIndex, "The :root block must exist");
        Assert.IsGreaterThan(rootIndex, darkIndex, "The dark block must follow :root so that it wins at equal specificity");
    }

    /// <summary>
    /// Verify Space Grotesk is declared as a variable latin font face with a swap display, after Inter's
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void AppStylesheetDeclaresSpaceGroteskFontFace()
    {
        var fontFaces = StylesheetReader.GetRules(ReadStylesheet())
                                        .Where(rule => rule.Selector == "@font-face")
                                        .Select(rule => StylesheetReader.GetDeclarationList(rule.Body).ToDictionary(declaration => declaration.Name, declaration => declaration.Value))
                                        .ToList();

        var interIndex = fontFaces.FindIndex(face => face.GetValueOrDefault("font-family") == "\"Inter\"");
        var groteskIndex = fontFaces.FindIndex(face => face.GetValueOrDefault("font-family") == "\"Space Grotesk\"");

        Assert.IsGreaterThanOrEqualTo(0, interIndex, "Inter's font face must stay");
        Assert.IsGreaterThan(interIndex, groteskIndex, "The Space Grotesk font face must be declared after Inter's");

        var grotesk = fontFaces[groteskIndex];
        var expected = new (string Name, string Value)[]
                       {
                           ("src", "url(\"fonts/SpaceGrotesk-Variable-latin.woff2\") format(\"woff2\")"),
                           ("font-weight", "300 700"),
                           ("font-style", "normal"),
                           ("font-display", "swap")
                       };

        AssertNoMismatches(FindDeclarationMismatches("@font-face Space Grotesk", grotesk, expected), "The Space Grotesk font face must name the shipped file, its weights and swap");
    }

    /// <summary>
    /// Verify the body uses the text font at 14 px with a line height of 1.45 and figures and the product name use the display font
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void AppStylesheetSetsTextAndDisplayFonts()
    {
        var css = ReadStylesheet();

        var mismatches = FindDeclarationMismatches("body",
                                                   StylesheetReader.GetDeclarations(css, "body"),
                                                   [("font-family", "var(--dug-font-text)"), ("font-size", "0.875rem"), ("line-height", "1.45")]).Concat(FindDeclarationMismatches(".dug-inventory__value",
                                                                                                                                                                                   StylesheetReader.GetDeclarations(css, ".dug-inventory__value"),
                                                                                                                                                                                   [("font-family", "var(--dug-font-display)"), ("font-weight", "600")]))
                                                                                                                                                 .Concat(FindDeclarationMismatches(".app-brand__title",
                                                                                                                                                                                   StylesheetReader.GetDeclarations(css, ".app-brand__title"),
                                                                                                                                                                                   [("font-family", "var(--dug-font-display)"), ("font-weight", "700")]))
                                                                                                                                                 .ToList();

        AssertNoMismatches(mismatches, "Text, figures and the product name must use the fonts of the refresh");
    }

    /// <summary>
    /// Verify the classes of the assessment card, which pages still use, stay in the stylesheet
    /// </summary>
    [TestMethod]
    [TestCategory("AC10")]
    public void AppStylesheetKeepsAssessmentCardClasses()
    {
        var selectors = StylesheetReader.GetRules(ReadStylesheet())
                                        .Select(rule => rule.Selector)
                                        .ToList();
        var missing = _assessmentCardClasses.Where(name => selectors.Any(selector => selector.Contains(name, StringComparison.Ordinal)) == false)
                                            .ToList();

        AssertNoMismatches(missing, "The assessment card classes must stay in the stylesheet");
    }

    /// <summary>
    /// Verify the dead heading rules that match no element are deleted, because the theme sizes the headings
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void AppStylesheetHasNoRuleForHeadingsThatDoNotExist()
    {
        var selectors = StylesheetReader.GetRules(ReadStylesheet())
                                        .Select(rule => rule.Selector)
                                        .Where(selector => selector.Contains(".page-header h1", StringComparison.Ordinal) || selector.Contains(".section-header h2", StringComparison.Ordinal))
                                        .ToList();

        AssertNoMismatches(selectors, "No rule may target .page-header h1 or .section-header h2");
    }

    /// <summary>
    /// Verify each text and chip pair of the token tables reaches the minimum contrast in the theme
    /// </summary>
    /// <param name="theme">Theme: light or dark</param>
    /// <param name="textToken">Text token</param>
    /// <param name="groundToken">Ground token</param>
    [TestMethod]
    [TestCategory("AC6")]
    [DynamicData(nameof(GetContrastPairs), DynamicDataDisplayName = nameof(GetPairDisplayName))]
    public void AppStylesheetTokenPairsReachMinimumContrast(string theme, string textToken, string groundToken)
    {
        var tokens = theme == "dark" ? ThemeTokenReader.ReadDarkTokens() : ThemeTokenReader.ReadLightTokens();

        var ratio = ContrastRatio.Calculate(ThemeTokenReader.GetColor(tokens, textToken), ThemeTokenReader.GetColor(tokens, groundToken));

        Assert.IsGreaterThanOrEqualTo(MinimumContrast, ratio, $"{textToken} on {groundToken} in the {theme} theme has a contrast of {ratio:0.00}:1");
    }

    /// <summary>
    /// Verify no hover or active rule moves, scales or rotates an element
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void AppStylesheetInteractionRulesNeitherMoveNorScale()
    {
        string[] movingProperties = ["transform", "translate", "scale", "rotate"];

        var offenders = StylesheetReader.GetRules(ReadStylesheet())
                                        .Where(rule => rule.Selector.Contains(":hover", StringComparison.Ordinal) || rule.Selector.Contains(":active", StringComparison.Ordinal))
                                        .SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body)
                                                                            .Where(declaration => movingProperties.Contains(declaration.Name))
                                                                            .Select(declaration => $"{rule.Selector} sets {declaration.Name}"))
                                        .ToList();

        AssertNoMismatches(offenders, "Hovering or pressing must neither move nor scale anything");
    }

    /// <summary>
    /// Verify transitions animate only border and background colors
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void AppStylesheetTransitionsAnimateOnlyBorderAndBackgroundColors()
    {
        string[] allowed = ["border-color", "background-color", "none"];

        var offenders = StylesheetReader.GetRules(ReadStylesheet())
                                        .SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body)
                                                                            .Where(declaration => declaration.Name is "transition" or "transition-property")
                                                                            .SelectMany(declaration => StylesheetReader.SplitTopLevel(declaration.Value, ',')
                                                                                                                       .Select(part => part.Split(' ')[0])
                                                                                                                       .Where(property => allowed.Contains(property) == false)
                                                                                                                       .Select(property => $"{rule.Selector} transitions {property}")))
                                        .ToList();

        AssertNoMismatches(offenders, "Only border-color and background-color may transition");
    }

    /// <summary>
    /// Verify each panel is an opaque surface with a hairline border and the large radius, and the page ground is the plain page color
    /// </summary>
    /// <param name="selector">Panel selector</param>
    [TestMethod]
    [TestCategory("AC7")]
    [DataRow(".empty-state-panel")]
    public void AppStylesheetPanelsAreOpaqueSurfacesWithHairlineBorder(string selector)
    {
        var declarations = StylesheetReader.GetDeclarations(ReadStylesheet(), selector);
        var mismatches = FindDeclarationMismatches(selector, declarations, [("border", HairlineBorder), ("border-radius", "var(--dug-radius-lg)")]).ToList();

        mismatches.AddRange(FindDeclarationMismatches(selector, ReadBackground(declarations), [("background", "var(--dug-surface)")]));

        AssertNoMismatches(mismatches, $"{selector} must be a flat surface panel");
    }

    /// <summary>
    /// Verify the layout ground is the plain page color
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void AppStylesheetLayoutGroundIsPlainPageColor()
    {
        var declarations = StylesheetReader.GetDeclarations(ReadStylesheet(), ".app-layout");

        var mismatches = FindDeclarationMismatches(".app-layout", ReadBackground(declarations), [("background", "var(--dug-bg-page)")]);

        AssertNoMismatches(mismatches, "The layout must have the plain page ground");
    }

    /// <summary>
    /// Verify the drawer is a surface-colored panel with a hairline on its right and no shadow, and the navigation entries and the version line use the token colors
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void AppStylesheetDrawerIsSurfacePanelWithTokenTexts()
    {
        var css = ReadStylesheet();

        var drawer = StylesheetReader.GetDeclarations(css, ".app-drawer .mud-drawer-content");
        var link = StylesheetReader.GetDeclarations(css, ".app-nav__link");
        var hoverLink = StylesheetReader.GetDeclarations(css, ".app-nav__link:hover");
        var activeLink = StylesheetReader.GetDeclarations(css, ".app-nav__link--active");
        var drawerActiveLink = StylesheetReader.GetDeclarations(css, ".app-drawer .app-nav__link--active");

        var mismatches = FindDeclarationMismatches("drawer", ReadBackground(drawer), [("background", "var(--dug-surface)")]).Concat(FindDeclarationMismatches("drawer", drawer, [("border-right", HairlineBorder)]))
                                                                                                                            .Concat(FindDeclarationMismatches("inactive entry", link, [("color", "var(--dug-text-muted)")]))
                                                                                                                            .Concat(FindDeclarationMismatches("hovered entry", hoverLink, [("color", "var(--dug-link)")]))
                                                                                                                            .Concat(FindDeclarationMismatches("active entry", activeLink, [("color", "var(--dug-text)"), ("font-weight", "600"), ("box-shadow", "inset 0 -2px 0 var(--dug-primary)")]))
                                                                                                                            .Concat(FindDeclarationMismatches("active entry in the drawer", ReadBackground(drawerActiveLink), [("background", "var(--dug-surface-subtle)")]))
                                                                                                                            .Concat(FindDeclarationMismatches(".app-version", StylesheetReader.GetDeclarations(css, ".app-version"), [("color", "var(--dug-text-muted)"), ("font-size", "13px")]))
                                                                                                                            .Concat(FindDeclarationMismatches(".app-brand__title", StylesheetReader.GetDeclarations(css, ".app-brand__title"), [("color", "var(--dug-text)")]))
                                                                                                                            .ToList();

        Assert.IsFalse(drawer.TryGetValue("box-shadow", out var shadow) && shadow != "none", "The drawer must have no shadow");
        AssertNoMismatches(mismatches, "The drawer must be a flat surface panel with token texts, the entries and the version line included");
    }

    /// <summary>
    /// Verify links use the link color and the sparklines the four chart line colors
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void AppStylesheetLinksAndSparklinesUseTokenColors()
    {
        var css = ReadStylesheet();
        const string sparkline = ".runtime-containers-table .runtime-containers-table__sparkline-line--";

        var mismatches = FindDeclarationMismatches(".table-link", StylesheetReader.GetDeclarations(css, ".table-link"), [("color", "var(--dug-link)")]).Concat(FindDeclarationMismatches(".table-link:hover", StylesheetReader.GetDeclarations(css, ".table-link:hover"), [("color", "var(--dug-link)"), ("text-decoration", "underline")]))
                                                                                                                                                       .Concat(FindDeclarationMismatches("cpu sparkline", StylesheetReader.GetDeclarations(css, sparkline + "cpu"), [("stroke", "var(--dug-chart-cpu)")]))
                                                                                                                                                       .Concat(FindDeclarationMismatches("memory sparkline", StylesheetReader.GetDeclarations(css, sparkline + "memory"), [("stroke", "var(--dug-chart-memory)")]))
                                                                                                                                                       .Concat(FindDeclarationMismatches("received sparkline", StylesheetReader.GetDeclarations(css, sparkline + "network-rx"), [("stroke", "var(--dug-chart-net-rx)")]))
                                                                                                                                                       .Concat(FindDeclarationMismatches("sent sparkline", StylesheetReader.GetDeclarations(css, sparkline + "network-tx"), [("stroke", "var(--dug-chart-net-tx)")]))
                                                                                                                                                       .ToList();

        AssertNoMismatches(mismatches, "Links and sparklines must use the link and chart tokens");
    }

    /// <summary>
    /// Verify below 960 px a table row is a flat card: surface, hairline border, panel radius
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void AppStylesheetRowCardsBelowBreakpointAreFlatSurfaceCards()
    {
        var body = StylesheetReader.GetRules(ReadStylesheet())
                                   .Where(rule => rule.Context == RowCardContext && rule.Selector == ".section-table .mud-table-body .mud-table-row")
                                   .Select(rule => rule.Body)
                                   .FirstOrDefault();

        Assert.IsNotNull(body, "The row card rule must stay below 960 px");

        var declarations = StylesheetReader.GetDeclarationList(body).ToDictionary(declaration => declaration.Name, declaration => declaration.Value);

        var mismatches = FindDeclarationMismatches("row card", declarations, [("border", HairlineBorder), ("border-radius", "var(--dug-radius-lg)")]).Concat(FindDeclarationMismatches("row card", ReadBackground(declarations), [("background", "var(--dug-surface)")]))
                                                                                                                                                     .ToList();

        AssertNoMismatches(mismatches, "A row card must be flat");
    }

    /// <summary>
    /// Verify filled buttons show no shadow in any state and popovers other than tooltips and dialogs get a hairline border
    /// </summary>
    [TestMethod]
    [TestCategory("AC8")]
    public void AppStylesheetFlattensFilledButtonsAndBordersFloatingLayers()
    {
        var css = ReadStylesheet();
        string[] buttonSelectors = [".mud-button-filled", ".mud-button-filled:hover", ".mud-button-filled:active", ".mud-button-filled:focus-visible"];

        var mismatches = buttonSelectors.SelectMany(selector => FindDeclarationMismatches(selector, StylesheetReader.GetDeclarations(css, selector), [("box-shadow", "none")]))
                                        .Concat(FindDeclarationMismatches(".mud-dialog", StylesheetReader.GetDeclarations(css, ".mud-dialog"), [("border", HairlineBorder)]))
                                        .ToList();

        var popover = StylesheetReader.GetDeclarations(css, ".mud-popover:not(.mud-tooltip)");

        if (popover.Count == 0)
        {
            popover = StylesheetReader.GetDeclarations(css, ".mud-popover");
        }

        mismatches.AddRange(FindDeclarationMismatches(".mud-popover", popover, [("border", HairlineBorder)]));

        AssertNoMismatches(mismatches, "Filled buttons must be flat and floating layers must be bordered");
    }

    /// <summary>
    /// Verify the reduced-motion media rule stays and zeroes the transition and animation durations of every element
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void AppStylesheetKeepsReducedMotionRule()
    {
        const string context = "@media (prefers-reduced-motion: reduce)";

        var declarations = StylesheetReader.GetRules(ReadStylesheet())
                                           .Where(rule => rule.Context == context && rule.Selector == "*, *::before, *::after")
                                           .SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body))
                                           .ToList();

        Assert.AreSequenceEqual([("transition-duration", "0.01ms !important"), ("animation-duration", "0.01ms !important")],
                                declarations,
                                "The reduced-motion rule must set both durations to 0.01ms !important for every element and pseudo-element");
    }

    /// <summary>
    /// Verify from 1360 px the menu button, the drawer and its overlay are hidden, and below it the navigation row of the header
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void AppStylesheetWideLayoutHidesMenuButtonAndDrawer()
    {
        var css = ReadStylesheet();

        var mismatches = _wideHiddenSelectors.Select(selector => FindHiddenIn(css, "@media (min-width: 1360px)", selector))
                                             .Append(FindHiddenIn(css, "@media (max-width: 1359.98px)", ".app-header .app-nav"))
                                             .OfType<string>()
                                             .ToList();

        AssertNoMismatches(mismatches, "The wide layout must hide the menu button, the drawer and the overlay, the narrow layout the navigation row, at the two sides of the 1360 px breakpoint");
    }

    /// <summary>
    /// Verify the header is a sticky surface with a hairline below it, below the drawer, and its row is one non-wrapping line of the content width
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void AppStylesheetHeaderRowIsOneNonWrappingLineOfContentWidth()
    {
        var css = ReadStylesheet();

        var header = StylesheetReader.GetDeclarations(css, ".app-header");
        var inner = StylesheetReader.GetDeclarations(css, ".app-header__inner");
        var row = StylesheetReader.GetDeclarations(css, ".app-nav");
        var link = StylesheetReader.GetDeclarations(css, ".app-nav__link");

        var mismatches = FindDeclarationMismatches(".app-header", header, [("position", "sticky"), ("top", "0"), ("border-bottom", HairlineBorder)]).Concat(FindDeclarationMismatches(".app-header", ReadBackground(header), [("background", "var(--dug-surface)")]))
                                                                                                                                                    .Concat(FindDeclarationMismatches(".app-header__inner", inner, [("display", "flex"), ("flex-wrap", "nowrap"), ("align-items", "center"), ("max-width", "1344px"), ("margin-inline", "auto"), ("padding-inline", "32px")]))
                                                                                                                                                    .Concat(FindDeclarationMismatches(".app-header__inner", ReadGap(inner), [("gap", "28px")]))
                                                                                                                                                    .Concat(FindDeclarationMismatches(".app-nav", row, [("display", "flex"), ("flex-wrap", "nowrap")]))
                                                                                                                                                    .Concat(FindDeclarationMismatches(".app-nav__link", link, [("padding", "0 10px")]))
                                                                                                                                                    .ToList();

        AssertNoMismatches(mismatches, "The header must be a sticky flat bar and its row one line of the content width that never wraps");
        Assert.AreEqual(60d, ReadPixels(link, "min-height", "height"), "A link of the row must be 60 px high, the height of the header");
        Assert.IsTrue(int.TryParse(header.GetValueOrDefault("z-index"), out var zIndex) && zIndex is > 0 and <= 1100, "The header must stack above the page and below the overlay and the drawer of MudBlazor, which start at 1101");
        Assert.Contains(link.GetValueOrDefault("font-size") ?? string.Empty, _linkFontSizes, "A link of the row must be 14 px");
    }

    /// <summary>
    /// Verify the document root keeps a scroll padding the height of the sticky header, so a focused element is scrolled clear of it
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void AppStylesheetRootScrollPaddingClearsStickyHeader()
    {
        var root = StylesheetReader.GetDeclarations(ReadStylesheet(), "html");

        Assert.AreEqual("61px", root.GetValueOrDefault("scroll-padding-top"), "The html rule must pad the scroll by 61 px: the 60 px of the header row and the 1 px hairline below it");
    }

    /// <summary>
    /// Verify the content container has the content width, the padding of the issue and the narrower padding below 960 px and 600 px
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetContentContainerHasContentWidthAndPadding()
    {
        var css = ReadStylesheet();

        var container = StylesheetReader.GetDeclarations(css, ".page-container");

        var mismatches = FindDeclarationMismatches(".page-container", container, [("max-width", "1344px"), ("margin-inline", "auto"), ("padding-inline", "32px"), ("padding-block", "36px 48px")]).Concat(FindNarrowPaddingMismatches(css, "@media (max-width: 960px)", ["16px", "1rem"]))
                                                                                                                                                                                                  .Concat(FindNarrowPaddingMismatches(css, "@media (max-width: 599.98px)", ["12px", "0.75rem"]))
                                                                                                                                                                                                  .ToList();

        Assert.DoesNotContain("padding", container.Keys, "The container must set its padding by direction only, so no shorthand overrides the side padding");
        AssertNoMismatches(mismatches, "The content must be centered with 1280 px of content and 32 px at the sides, narrower below 960 px and 600 px, with the same side padding in the header");
    }

    /// <summary>
    /// Verify inline code in the content wraps anywhere, so a long digest or reference cannot widen the page
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetContentCodeWrapsAnywhere()
    {
        var declarations = StylesheetReader.GetDeclarations(ReadStylesheet(), ".page-container code");

        Assert.IsTrue(declarations.TryGetValue("overflow-wrap", out var value), "The rule for code in the content must declare overflow-wrap");
        Assert.AreEqual("anywhere", value, "Code in the content must wrap anywhere");
    }

    /// <summary>
    /// Verify every control of the header and the drawer is at least 44 px high and the links draw the 2 px primary outline on keyboard focus
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetHeaderControlsMeetTargetSizeAndFocusOutline()
    {
        var css = ReadStylesheet();

        var sizes = new (string Selector, string[] Width, string[] Height)[]
                    {
                        (".app-header__menu-button", ["width", "min-width"], ["height", "min-height"]),
                        (".app-topbar__theme-toggle", ["width", "min-width"], ["height", "min-height"]),
                        (".app-brand", ["min-width"], ["height", "min-height"]),
                        (".app-nav__link", ["min-width"], ["height", "min-height"]),
                        (".app-drawer .app-nav__link", ["min-width"], ["height", "min-height"])
                    };

        var tooSmall = sizes.Where(size => ReadPixels(StylesheetReader.GetDeclarations(css, size.Selector), size.Height) < 44d)
                            .Select(size => $"{size.Selector} is lower than 44 px")
                            .Concat(sizes.Where(size => size.Selector is ".app-header__menu-button" or ".app-topbar__theme-toggle" && ReadPixels(StylesheetReader.GetDeclarations(css, size.Selector), size.Width) < 44d)
                                         .Select(size => $"{size.Selector} is narrower than 44 px"))
                            .ToList();

        var mismatches = FindDeclarationMismatches(".app-nav__link:focus-visible", StylesheetReader.GetDeclarations(css, ".app-nav__link:focus-visible"), [("outline", "2px solid var(--dug-primary)"), ("outline-offset", "2px")]).Concat(FindDeclarationMismatches(".app-brand:focus-visible", StylesheetReader.GetDeclarations(css, ".app-brand:focus-visible"), [("outline", "2px solid var(--dug-primary)"), ("outline-offset", "2px")]))
                                                                                                                                                                                                                                   .Concat(FindDeclarationMismatches(".mud-button-root:focus-visible", StylesheetReader.GetDeclarations(css, ".mud-button-root:focus-visible"), [("outline", "2px solid var(--dug-primary)"), ("outline-offset", "2px")]))
                                                                                                                                                                                                                                   .Concat(tooSmall)
                                                                                                                                                                                                                                   .ToList();

        AssertNoMismatches(mismatches, "The header and drawer controls must be 44 px targets with the focus outline of the refresh");
    }

    /// <summary>
    /// Verify below 400 px the product name next to the shield is hidden
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetNarrowestLayoutHidesProductName()
    {
        var hidden = FindHiddenIn(ReadStylesheet(), "@media (max-width: 399.98px)", ".app-brand__title");

        Assert.IsNull(hidden, "Below 400 px the product name must be hidden and the shield stay");
    }

    /// <summary>
    /// Verify the closed drawer is hidden from keyboard focus and assistive technology
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetClosedDrawerIsHiddenFromFocusAndAssistiveTechnology()
    {
        var css = ReadStylesheet();

        var hiding = StylesheetReader.GetRules(css)
                                     .Where(rule => StylesheetReader.SplitTopLevel(rule.Selector, ',').Any(selector => selector.Contains(".app-drawer", StringComparison.Ordinal) && selector.Contains(".mud-drawer--closed", StringComparison.Ordinal)))
                                     .SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body))
                                     .Where(declaration => declaration.Name == "visibility")
                                     .Select(declaration => declaration.Value)
                                     .ToList();

        Assert.Contains("hidden", hiding, "The closed drawer must have visibility hidden, so its links cannot be focused and are not exposed as a second navigation");
    }

    /// <summary>
    /// Verify the brand mark takes the primary color token of the active theme
    /// </summary>
    [TestMethod]
    [TestCategory("AC8")]
    public void AppStylesheetBrandMarkUsesPrimaryColorToken()
    {
        var mismatches = FindDeclarationMismatches(".app-brand__mark", StylesheetReader.GetDeclarations(ReadStylesheet(), ".app-brand__mark"), [("color", "var(--dug-primary)")]);

        AssertNoMismatches(mismatches, "The inline shield fills with the current color, which must be the primary token so it follows the theme");
    }

    /// <summary>
    /// Verify the dark-mode toggle keeps the text color and its 44 px size and has the hairline frame with the medium radius
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void AppStylesheetThemeToggleHasHairlineFrame()
    {
        var toggle = StylesheetReader.GetDeclarations(ReadStylesheet(), ".app-topbar__theme-toggle");

        var mismatches = FindDeclarationMismatches(".app-topbar__theme-toggle", toggle, [("border", HairlineBorder), ("border-radius", "var(--dug-radius-md)"), ("color", "var(--dug-text)")]).ToList();

        AssertNoMismatches(mismatches, "The toggle must have a 1 px token border, the medium radius and the text color");
        Assert.AreEqual(44d, ReadPixels(toggle, "width"), "The toggle must stay 44 px wide");
        Assert.AreEqual(44d, ReadPixels(toggle, "height"), "The toggle must stay 44 px high");
    }

    /// <summary>
    /// Verify the brand shield is 26 px wide and high in the stylesheet
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void AppStylesheetBrandMarkIs26PixelsSquare()
    {
        var mismatches = FindDeclarationMismatches(".app-brand__mark", StylesheetReader.GetDeclarations(ReadStylesheet(), ".app-brand__mark"), [("width", "26px"), ("height", "26px")]);

        AssertNoMismatches(mismatches, "The brand shield must be 26 px square");
    }

    /// <summary>
    /// Verify the product name is 16 px, bold, with a letter spacing of -0.01em
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void AppStylesheetBrandTitleHasMockupSizeAndSpacing()
    {
        var title = StylesheetReader.GetDeclarations(ReadStylesheet(), ".app-brand__title");

        var mismatches = FindDeclarationMismatches(".app-brand__title", title, [("letter-spacing", "-0.01em"), ("font-weight", "700")]);

        AssertNoMismatches(mismatches, "The product name must be bold with a letter spacing of -0.01em");
        Assert.Contains(title.GetValueOrDefault("font-size") ?? string.Empty, _titleFontSizes, "The product name must be 16 px");
    }

    /// <summary>
    /// Verify the navigation row spaces its links with a column gap of 4 px and declares neither gap nor row gap, which would also space the drawer entries
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void AppStylesheetNavigationRowSpacesLinksFourPixelsApart()
    {
        var row = StylesheetReader.GetDeclarations(ReadStylesheet(), ".app-nav");

        Assert.AreEqual("4px", row.GetValueOrDefault("column-gap"), "The navigation row must declare a column gap of 4 px");
        Assert.IsFalse(row.ContainsKey("gap"), "The navigation row must not declare gap, it would space the drawer entries");
        Assert.IsFalse(row.ContainsKey("row-gap"), "The navigation row must not declare row-gap, it would space the drawer entries");
    }

    /// <summary>
    /// Verify neither the document nor the stylesheet names an external address: no http(s) address and no protocol-relative url
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void AppAndStylesheetReferenceNoExternalAddress()
    {
        var offenders = new[] { "Components/App.razor", StylesheetPath }.SelectMany(path => FindExternalAddresses(path))
                                                                        .ToList();

        AssertNoMismatches(offenders, "App.razor and app.css must not reference an external address");
    }

    #endregion // Methods

    #region Helper methods

    /// <summary>
    /// Read the names of the classes the selectors of the stylesheet name, in every media context; comments, quoted strings and <c>url(...)</c> are removed first, so a file name in a font source is not a class
    /// </summary>
    /// <returns>Distinct class names without the dot</returns>
    private static List<string> GetStyledClassNames()
    {
        var css = StylesheetReader.StripComments(ReadStylesheet());

        css = Regex.Replace(css, @"url\([^)]*\)", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(5));
        css = Regex.Replace(css, "\"[^\"]*\"|'[^']*'", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(5));

        return [
                   .. StylesheetReader.GetRules(css)
                                      .Where(rule => rule.Selector.StartsWith('@') == false)
                                      .SelectMany(rule => Regex.Matches(rule.Selector, @"\.([A-Za-z_][A-Za-z0-9_-]*)", RegexOptions.None, TimeSpan.FromSeconds(5)))
                                      .Select(match => match.Groups[1].Value)
                                      .Distinct(StringComparer.Ordinal)
               ];
    }

    /// <summary>
    /// Read the text of every razor, C# and JavaScript file of the host project outside <c>bin</c>, <c>obj</c> and <c>wwwroot/lib</c>
    /// </summary>
    /// <returns>Concatenated text</returns>
    private static string ReadHostSources()
    {
        var root = HostProjectDirectory.GetPath();
        string[] excluded = ["bin", "obj", Path.Combine("wwwroot", "lib")];

        var files = Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
                             .Where(file => file.EndsWith(".razor", StringComparison.Ordinal) || file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".js", StringComparison.Ordinal))
                             .Where(file => excluded.Any(folder => Path.GetRelativePath(root, file).StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.Ordinal)) == false);

        return string.Join('\n', files.Select(file => File.ReadAllText(file)));
    }

    /// <summary>
    /// Tell whether a class occurs in the sources as a whole name, with no letter, digit, underscore or dash directly before or after it, or, for a modifier, whether the part up to its last double dash occurs after such a boundary (modifiers are built at runtime)
    /// </summary>
    /// <param name="sources">Text of the sources</param>
    /// <param name="name">Class name</param>
    /// <returns><c>true</c> when the class is used</returns>
    private static bool IsClassUsed(string sources, string name)
    {
        var modifierIndex = name.LastIndexOf("--", StringComparison.Ordinal);
        var whole = $"(?<![A-Za-z0-9_-]){Regex.Escape(name)}(?![A-Za-z0-9_-])";

        if (Regex.IsMatch(sources, whole, RegexOptions.None, TimeSpan.FromSeconds(30)))
        {
            return true;
        }

        return modifierIndex > 0 && Regex.IsMatch(sources, @"(?<![A-Za-z0-9_-])" + Regex.Escape(name[..(modifierIndex + 2)]), RegexOptions.None, TimeSpan.FromSeconds(30));
    }

    /// <summary>
    /// Read the shipped stylesheet with normalized line endings
    /// </summary>
    /// <returns>Stylesheet text</returns>
    private static string ReadStylesheet()
    {
        return StylesheetReader.ReadHostFile(StylesheetPath);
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
    /// Compare a token map with expected token values, ignoring the letter case of the values
    /// </summary>
    /// <param name="actual">Declared tokens</param>
    /// <param name="expected">Expected name and value pairs</param>
    /// <returns>One text per missing or different token</returns>
    private static List<string> FindTokenMismatches(Dictionary<string, string> actual, IEnumerable<(string Name, string Value)> expected)
    {
        var mismatches = new List<string>();

        foreach (var (name, value) in expected)
        {
            if (actual.TryGetValue(name, out var declared) == false)
            {
                mismatches.Add($"{name} is missing");
            }
            else if (string.Equals(declared, value, StringComparison.OrdinalIgnoreCase) == false)
            {
                mismatches.Add($"{name} is '{declared}', expected '{value}'");
            }
        }

        return mismatches;
    }

    /// <summary>
    /// Compare declarations with expected values
    /// </summary>
    /// <param name="subject">Name of what is checked</param>
    /// <param name="actual">Declared properties</param>
    /// <param name="expected">Expected property and value pairs</param>
    /// <returns>One text per missing or different declaration</returns>
    private static IEnumerable<string> FindDeclarationMismatches(string subject, Dictionary<string, string> actual, (string Name, string Value)[] expected)
    {
        return FindTokenMismatches(actual, expected).Select(mismatch => $"{subject}: {mismatch}");
    }

    /// <summary>
    /// Find the box shadows of a stylesheet that are neither <c>none</c> nor an inset line
    /// </summary>
    /// <param name="css">Stylesheet text</param>
    /// <returns>One text per offending shadow</returns>
    private static List<string> FindElevationShadows(string css)
    {
        return [
                   .. _boxShadowPattern.Matches(css)
                                       .SelectMany(match => StylesheetReader.SplitTopLevel(match.Groups[1].Value, ','))
                                       .Where(shadow => shadow != "none" && shadow.StartsWith("inset ", StringComparison.Ordinal) == false)
                                       .Select(shadow => $"box-shadow: {shadow}")
               ];
    }

    /// <summary>
    /// Get the rules outside the :root block, the dark token block and @font-face
    /// </summary>
    /// <returns>Rules in file order</returns>
    private static List<(string Selector, string Body, string Context)> GetRulesOutsideTokenBlocks()
    {
        return [
                   .. StylesheetReader.GetRules(ReadStylesheet())
                                      .Where(rule => rule.Selector != ":root" && rule.Selector != DarkBlockSelector && rule.Selector != "@font-face")
               ];
    }

    /// <summary>
    /// Find the radius declarations of a rule that are neither a radius token reference nor 0 nor 50%
    /// </summary>
    /// <param name="rule">Rule</param>
    /// <returns>One text per offending declaration</returns>
    private static IEnumerable<string> FindRadiusLiterals((string Selector, string Body, string Context) rule)
    {
        return StylesheetReader.GetDeclarationList(rule.Body)
                               .Where(declaration => declaration.Name.EndsWith("radius", StringComparison.Ordinal))
                               .Where(declaration => declaration.Value != "0" && declaration.Value != "50%" && declaration.Value.StartsWith("var(--dug-radius-", StringComparison.Ordinal) == false)
                               .Select(declaration => $"{rule.Selector} {{ {declaration.Name}: {declaration.Value} }}");
    }

    /// <summary>
    /// Find the font-family and font declarations of a rule that are neither inherit nor a font token reference
    /// </summary>
    /// <param name="rule">Rule</param>
    /// <returns>One text per offending declaration</returns>
    private static IEnumerable<string> FindFontLiterals((string Selector, string Body, string Context) rule)
    {
        return StylesheetReader.GetDeclarationList(rule.Body)
                               .Where(declaration => declaration.Name == "font-family" || declaration.Name == "font")
                               .Where(declaration => declaration.Value != "inherit" && declaration.Value.Contains("var(--dug-font-", StringComparison.Ordinal) == false)
                               .Select(declaration => $"{rule.Selector} {{ {declaration.Name}: {declaration.Value} }}");
    }

    /// <summary>
    /// Find the color literals and named colors in the declarations of a rule
    /// </summary>
    /// <param name="rule">Rule</param>
    /// <returns>One text per offending declaration</returns>
    private static IEnumerable<string> FindColorLiterals((string Selector, string Body, string Context) rule)
    {
        return StylesheetReader.GetDeclarationList(rule.Body)
                               .Where(declaration => _colorLiteralPattern.IsMatch(declaration.Value)
                                                     || (_colorPropertyPattern.IsMatch(declaration.Name) && _namedColorPattern.IsMatch(declaration.Value)))
                               .Select(declaration => $"{rule.Selector} {{ {declaration.Name}: {declaration.Value} }}");
    }

    /// <summary>
    /// Find the external addresses of a host file
    /// </summary>
    /// <param name="relativePath">Path below the host project directory</param>
    /// <returns>Findings naming the file and the address</returns>
    private static IEnumerable<string> FindExternalAddresses(string relativePath)
    {
        return _externalAddressPattern.Matches(StylesheetReader.ReadHostFile(relativePath))
                                      .Select(match => $"{relativePath} contains {match.Value}");
    }

    /// <summary>
    /// Check that a selector is hidden by the rules of a media context
    /// </summary>
    /// <param name="css">Stylesheet text</param>
    /// <param name="context">Collapsed prelude of the media rule</param>
    /// <param name="selector">Selector that must be hidden: a rule names it alone or as one compound selector that holds it</param>
    /// <returns>A text when the selector is not hidden there, otherwise null</returns>
    private static string? FindHiddenIn(string css, string context, string selector)
    {
        var display = StylesheetReader.GetRules(css)
                                      .Where(rule => rule.Context == context && StylesheetReader.SplitTopLevel(rule.Selector, ',').Any(entry => entry == selector || (entry.Contains(' ', StringComparison.Ordinal) == false && entry.Contains(selector, StringComparison.Ordinal))))
                                      .SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body))
                                      .Where(declaration => declaration.Name == "display")
                                      .Select(declaration => declaration.Value.Replace("!important", string.Empty, StringComparison.Ordinal).Trim())
                                      .ToList();

        return display.Contains("none") ? null : $"{selector} is not hidden in {context}";
    }

    /// <summary>
    /// Compare the side padding of the content container and the header row inside a media context
    /// </summary>
    /// <param name="css">Stylesheet text</param>
    /// <param name="context">Collapsed prelude of the media rule</param>
    /// <param name="accepted">Accepted spellings of the padding</param>
    /// <returns>One text per selector whose padding differs</returns>
    private static IEnumerable<string> FindNarrowPaddingMismatches(string css, string context, string[] accepted)
    {
        return _paddedSelectors.Where(selector => StylesheetReader.GetRules(css)
                                                                  .Where(rule => rule.Context == context && StylesheetReader.SplitTopLevel(rule.Selector, ',').Contains(selector))
                                                                  .SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body))
                                                                  .Where(declaration => declaration.Name == "padding-inline")
                                                                  .Select(declaration => declaration.Value)
                                                                  .Intersect(accepted)
                                                                  .Any() == false)
                               .Select(selector => $"{selector} in {context} must have a side padding of {accepted[0]}");
    }

    /// <summary>
    /// Pick the gap of a row, as <c>gap</c>, whichever of <c>gap</c> and <c>column-gap</c> it uses
    /// </summary>
    /// <param name="declarations">Declarations of the rule</param>
    /// <returns>Map with the <c>gap</c> entry, empty when the rule sets none</returns>
    private static Dictionary<string, string> ReadGap(Dictionary<string, string> declarations)
    {
        var gap = new Dictionary<string, string>(StringComparer.Ordinal);

        if (declarations.TryGetValue("column-gap", out var column))
        {
            gap["gap"] = column;
        }
        else if (declarations.TryGetValue("gap", out var shorthand))
        {
            gap["gap"] = shorthand;
        }

        return gap;
    }

    /// <summary>
    /// Read the first of the given properties that is set in pixels
    /// </summary>
    /// <param name="declarations">Declarations of the rule</param>
    /// <param name="names">Property names in the order they are tried</param>
    /// <returns>Value in pixels, or -1 when none of the properties is set in pixels</returns>
    private static double ReadPixels(Dictionary<string, string> declarations, params string[] names)
    {
        return names.Select(name => declarations.GetValueOrDefault(name) ?? string.Empty)
                    .Where(value => value.EndsWith("px", StringComparison.Ordinal))
                    .Select(value => double.TryParse(value[..^2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var pixels) ? pixels : -1d)
                    .DefaultIfEmpty(-1d)
                    .First();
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