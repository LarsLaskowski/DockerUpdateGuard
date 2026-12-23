using System.Text;
using System.Text.RegularExpressions;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Reads a shipped file of the host project and the rules of a stylesheet, for tests of the files themselves
/// </summary>
internal static partial class StylesheetReader
{
    #region Constants

    /// <summary>
    /// Time limit of the stylesheet patterns in milliseconds
    /// </summary>
    private const int RegexTimeoutMilliseconds = 5000;

    #endregion // Constants

    #region Static methods

    /// <summary>
    /// Match a CSS comment
    /// </summary>
    /// <returns>Regular expression</returns>
    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline, RegexTimeoutMilliseconds)]
    private static partial Regex CreateCommentPattern();

    /// <summary>
    /// Match a run of white space
    /// </summary>
    /// <returns>Regular expression</returns>
    [GeneratedRegex(@"\s+", RegexOptions.None, RegexTimeoutMilliseconds)]
    private static partial Regex CreateWhitespacePattern();

    /// <summary>
    /// Match an attribute selector
    /// </summary>
    /// <returns>Regular expression</returns>
    [GeneratedRegex(@"\[[^\]]*\]", RegexOptions.None, RegexTimeoutMilliseconds)]
    private static partial Regex CreateAttributePattern();

    /// <summary>
    /// Match a pseudo-element
    /// </summary>
    /// <returns>Regular expression</returns>
    [GeneratedRegex(@"::[\w-]+", RegexOptions.None, RegexTimeoutMilliseconds)]
    private static partial Regex CreatePseudoElementPattern();

    /// <summary>
    /// Match an id selector
    /// </summary>
    /// <returns>Regular expression</returns>
    [GeneratedRegex(@"#[\w-]+", RegexOptions.None, RegexTimeoutMilliseconds)]
    private static partial Regex CreateIdPattern();

    /// <summary>
    /// Match a class selector
    /// </summary>
    /// <returns>Regular expression</returns>
    [GeneratedRegex(@"\.[\w-]+", RegexOptions.None, RegexTimeoutMilliseconds)]
    private static partial Regex CreateClassPattern();

    /// <summary>
    /// Match a pseudo-class and capture its name
    /// </summary>
    /// <returns>Regular expression</returns>
    [GeneratedRegex(@":(?<name>[\w-]+)", RegexOptions.None, RegexTimeoutMilliseconds)]
    private static partial Regex CreatePseudoClassPattern();

    /// <summary>
    /// Match a type selector
    /// </summary>
    /// <returns>Regular expression</returns>
    [GeneratedRegex(@"[A-Za-z_][\w-]*", RegexOptions.None, RegexTimeoutMilliseconds)]
    private static partial Regex CreateTypePattern();

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Read a file of the host project with line endings normalized to <c>\n</c>
    /// </summary>
    /// <param name="relativePath">Path below the host project directory, with forward slashes</param>
    /// <returns>File text</returns>
    internal static string ReadHostFile(string relativePath)
    {
        var path = Path.Combine(HostProjectDirectory.GetPath(), relativePath);

        Assert.IsTrue(File.Exists(path), $"The host file '{relativePath}' must exist");

        return NormalizeLineEndings(File.ReadAllText(path, Encoding.UTF8));
    }

    /// <summary>
    /// Replace <c>\r\n</c> line endings with <c>\n</c>, because a checkout may carry either
    /// </summary>
    /// <param name="text">Text to normalize</param>
    /// <returns>Text with <c>\n</c> line endings</returns>
    internal static string NormalizeLineEndings(string text)
    {
        return text.Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    /// <summary>
    /// Replace every run of white space with one space and trim the text
    /// </summary>
    /// <param name="text">Text to collapse</param>
    /// <returns>Collapsed text</returns>
    internal static string CollapseWhitespace(string text)
    {
        return CreateWhitespacePattern().Replace(text, " ").Trim();
    }

    /// <summary>
    /// Remove the comments of a stylesheet
    /// </summary>
    /// <param name="css">Stylesheet text</param>
    /// <returns>Stylesheet text without comments</returns>
    internal static string StripComments(string css)
    {
        return CreateCommentPattern().Replace(css, string.Empty);
    }

    /// <summary>
    /// Split a text at a separator that is outside parentheses and quotes, trimming and dropping empty parts
    /// </summary>
    /// <param name="text">Text to split</param>
    /// <param name="separator">Separator character</param>
    /// <returns>Collapsed parts</returns>
    internal static List<string> SplitTopLevel(string text, char separator)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        var depth = 0;
        var quote = '\0';

        foreach (var character in text)
        {
            quote = GetQuoteAfter(quote, character);
            depth += GetDepthChange(quote, character);

            if (character == separator && depth == 0 && quote == '\0')
            {
                AddPart(parts, current);

                continue;
            }

            current.Append(character);
        }

        AddPart(parts, current);

        return parts;
    }

    /// <summary>
    /// Get all rules of a stylesheet, those inside <c>@media</c>, <c>@supports</c> and <c>@layer</c> blocks included
    /// </summary>
    /// <param name="css">Stylesheet text</param>
    /// <returns>Rules in file order: collapsed selector (or <c>@font-face</c>), body, and the collapsed prelude of the enclosing at-rule (empty at the top level)</returns>
    internal static IReadOnlyList<(string Selector, string Body, string Context)> GetRules(string css)
    {
        var rules = new List<(string Selector, string Body, string Context)>();

        CollectRules(StripComments(NormalizeLineEndings(css)), string.Empty, rules);

        return rules;
    }

    /// <summary>
    /// Get the body of the first top-level rule whose whole selector text equals the given one (white space collapsed)
    /// </summary>
    /// <param name="css">Stylesheet text</param>
    /// <param name="selector">Exact selector text</param>
    /// <returns>Rule body, or <c>null</c> when no top-level rule has that selector</returns>
    internal static string? GetRuleBody(string css, string selector)
    {
        var wanted = CollapseWhitespace(selector);

        foreach (var rule in GetRules(css))
        {
            if (rule.Context.Length == 0 && rule.Selector == wanted)
            {
                return rule.Body;
            }
        }

        return null;
    }

    /// <summary>
    /// Get the declarations of every top-level rule whose selector list contains the given selector, a later rule overriding an earlier one
    /// </summary>
    /// <param name="css">Stylesheet text</param>
    /// <param name="selector">One selector of a rule's selector list</param>
    /// <returns>Property name to collapsed value, empty when no rule names the selector</returns>
    internal static Dictionary<string, string> GetDeclarations(string css, string selector)
    {
        var wanted = CollapseWhitespace(selector);
        var declarations = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var rule in GetRules(css))
        {
            if (rule.Context.Length == 0 && SplitTopLevel(rule.Selector, ',').Contains(wanted))
            {
                MergeDeclarations(declarations, rule.Body);
            }
        }

        return declarations;
    }

    /// <summary>
    /// Get every selector of every rule of a stylesheet, in every media context
    /// </summary>
    /// <param name="css">Stylesheet text</param>
    /// <returns>Selector, rule body, media context and rule index</returns>
    internal static List<(string Entry, string Body, string Context, int Order)> GetEntries(string css)
    {
        return [.. GetRules(css).SelectMany((rule, order) => SplitTopLevel(rule.Selector, ',').Select(entry => (entry, rule.Body, rule.Context, order)))];
    }

    /// <summary>
    /// Merge the declarations of the rules of one selector in one media context
    /// </summary>
    /// <param name="css">Stylesheet text</param>
    /// <param name="context">Media context, empty at the top level</param>
    /// <param name="selector">Exact selector</param>
    /// <returns>Property name to value, later rules winning</returns>
    internal static Dictionary<string, string> GetContextDeclarations(string css, string context, string selector)
    {
        var merged = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var rule in GetEntries(css).Where(rule => rule.Context == context && rule.Entry == selector))
        {
            MergeDeclarations(merged, rule.Body);
        }

        return merged;
    }

    /// <summary>
    /// Get the file position of the last rule of one selector in one media context
    /// </summary>
    /// <param name="css">Stylesheet text</param>
    /// <param name="context">Media context, empty at the top level</param>
    /// <param name="selector">Exact selector</param>
    /// <returns>Rule index, or <c>-1</c> when the stylesheet has no such rule</returns>
    internal static int GetLastOrder(string css, string context, string selector)
    {
        return GetEntries(css).Where(rule => rule.Context == context && rule.Entry == selector)
                              .Select(rule => rule.Order)
                              .DefaultIfEmpty(-1)
                              .Max();
    }

    /// <summary>
    /// Determine whether a rule body sets a padding
    /// </summary>
    /// <param name="body">Rule body</param>
    /// <returns><c>true</c> for any <c>padding</c> property</returns>
    internal static bool SetsPadding(string body)
    {
        return GetDeclarationList(body).Any(declaration => declaration.Name.StartsWith("padding", StringComparison.Ordinal));
    }

    /// <summary>
    /// Assert that the cell padding of a selector beats the base cell padding of a section table and loses to the outer padding of its first and last column
    /// </summary>
    /// <param name="css">Stylesheet text</param>
    /// <param name="context">Media context of the selector</param>
    /// <param name="selector">Selector that sets the cell padding</param>
    /// <param name="section">Table section, head or body</param>
    /// <param name="outerContext">Media context of the outer padding</param>
    internal static void AssertPaddingBetweenBaseAndOuter(string css, string context, string selector, string section, string outerContext)
    {
        var baseSelector = $".section-table .mud-table-{section} .mud-table-cell";
        var order = GetLastOrder(css, context, selector);

        Assert.IsTrue(Overrides(selector, order, baseSelector, GetLastOrder(css, string.Empty, baseSelector)), $"'{selector}' must beat the base padding of '{baseSelector}'");

        foreach (var edge in new[] { $"{baseSelector}:first-child", $"{baseSelector}:last-child" })
        {
            Assert.IsTrue(Overrides(edge, GetLastOrder(css, outerContext, edge), selector, order), $"The outer padding of '{edge}' must beat '{selector}'");
        }
    }

    /// <summary>
    /// Get the declarations of a rule body as name and collapsed value, in file order
    /// </summary>
    /// <param name="body">Rule body</param>
    /// <returns>Declarations</returns>
    internal static IReadOnlyList<(string Name, string Value)> GetDeclarationList(string body)
    {
        var declarations = new List<(string Name, string Value)>();

        foreach (var part in SplitTopLevel(body, ';'))
        {
            var colon = part.IndexOf(':', StringComparison.Ordinal);

            if (colon > 0)
            {
                declarations.Add((part[..colon].Trim(), CollapseWhitespace(part[(colon + 1)..])));
            }
        }

        return declarations;
    }

    /// <summary>
    /// Get the custom properties (<c>--name</c>) of a rule body
    /// </summary>
    /// <param name="body">Rule body</param>
    /// <returns>Custom property name to collapsed value</returns>
    internal static Dictionary<string, string> GetCustomProperties(string body)
    {
        var properties = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (name, value) in GetDeclarationList(body))
        {
            if (name.StartsWith("--", StringComparison.Ordinal))
            {
                properties[name] = value;
            }
        }

        return properties;
    }

    /// <summary>
    /// Get the specificity of one complex selector: the number of id selectors, of class, attribute and pseudo-class selectors, and of type selectors and pseudo-elements; the functional pseudo-class <c>:not</c> counts its single argument, not itself; other functional pseudo-classes and a selector list inside <c>:not</c> are not supported
    /// </summary>
    /// <param name="selector">One complex selector, without a comma</param>
    /// <returns>Counts in the order that compares with <see cref="ValueTuple{T1, T2, T3}.CompareTo(ValueTuple{T1, T2, T3})"/>: ids, classes, types</returns>
    internal static (int Ids, int Classes, int Types) GetSpecificity(string selector)
    {
        var text = CollapseWhitespace(selector);

        (var attributes, text) = CountAndBlank(CreateAttributePattern(), text);
        (var elements, text) = CountAndBlank(CreatePseudoElementPattern(), text);
        (var ids, text) = CountAndBlank(CreateIdPattern(), text);
        (var classSelectors, text) = CountAndBlank(CreateClassPattern(), text);

        var pseudoClasses = 0;

        foreach (var match in CreatePseudoClassPattern().Matches(text).Cast<Match>())
        {
            EnsureSupportedPseudoClass(match, text);

            if (match.Groups["name"].Value != "not")
            {
                pseudoClasses++;
            }
        }

        text = CreatePseudoClassPattern().Replace(text, " ");

        var types = CreateTypePattern().Count(text);

        return (ids, attributes + classSelectors + pseudoClasses, types + elements);
    }

    /// <summary>
    /// Tell whether one rule wins the cascade over another for a property both set: higher specificity wins, at equal specificity the later rule
    /// </summary>
    /// <param name="selector">Complex selector of the rule that should win</param>
    /// <param name="order">Index of that rule in <see cref="GetRules"/></param>
    /// <param name="otherSelector">Complex selector of the competing rule</param>
    /// <param name="otherOrder">Index of the competing rule in <see cref="GetRules"/></param>
    /// <returns><c>true</c> when the first rule wins</returns>
    internal static bool Overrides(string selector, int order, string otherSelector, int otherOrder)
    {
        var comparison = GetSpecificity(selector).CompareTo(GetSpecificity(otherSelector));

        return comparison > 0 || (comparison == 0 && order > otherOrder);
    }

    /// <summary>
    /// Throw when a pseudo-class takes an argument the specificity count does not support
    /// </summary>
    /// <param name="match">Pseudo-class match</param>
    /// <param name="text">Text the match was found in</param>
    /// <exception cref="NotSupportedException">A pseudo-class other than <c>:not</c> takes an argument, or the argument of <c>:not</c> is a list</exception>
    private static void EnsureSupportedPseudoClass(Match match, string text)
    {
        var end = match.Index + match.Length;

        if (end >= text.Length || text[end] != '(')
        {
            return;
        }

        if (match.Groups["name"].Value != "not")
        {
            throw new NotSupportedException($"The functional pseudo-class ':{match.Groups["name"].Value}' is not supported by the specificity count");
        }

        var close = text.IndexOf(')', end);
        var argument = close < 0 ? text[end..] : text[end..close];

        if (argument.Contains(',', StringComparison.Ordinal))
        {
            throw new NotSupportedException("A selector list inside ':not' is not supported by the specificity count");
        }
    }

    /// <summary>
    /// Count the matches of a pattern and replace each with a space
    /// </summary>
    /// <param name="pattern">Pattern</param>
    /// <param name="text">Text</param>
    /// <returns>Number of matches and the text with the matches blanked</returns>
    private static (int Count, string Text) CountAndBlank(Regex pattern, string text)
    {
        return (pattern.Count(text), pattern.Replace(text, " "));
    }

    /// <summary>
    /// Collect the rules of a stylesheet text, descending into grouping at-rules
    /// </summary>
    /// <param name="css">Stylesheet text without comments</param>
    /// <param name="context">Preludes of the enclosing at-rules joined by one space, outermost first, empty at the top level</param>
    /// <param name="rules">Collected rules</param>
    private static void CollectRules(string css, string context, List<(string Selector, string Body, string Context)> rules)
    {
        var position = 0;

        while (position < css.Length)
        {
            var open = css.IndexOf('{', position);

            if (open < 0)
            {
                return;
            }

            var close = FindClosingBrace(css, open);
            var prelude = GetPrelude(css[position..open]);
            var body = css[(open + 1)..close];

            position = close + 1;

            if (IsGroupingAtRule(prelude))
            {
                CollectRules(body, context.Length == 0 ? prelude : $"{context} {prelude}", rules);
            }
            else
            {
                rules.Add((prelude, body, context));
            }
        }
    }

    /// <summary>
    /// Get the prelude of a block: the text after the last statement that ended with a semicolon, collapsed
    /// </summary>
    /// <param name="segment">Text between the previous block and the opening brace</param>
    /// <returns>Collapsed prelude</returns>
    private static string GetPrelude(string segment)
    {
        var semicolon = segment.LastIndexOf(';');

        return CollapseWhitespace(semicolon >= 0 ? segment[(semicolon + 1)..] : segment);
    }

    /// <summary>
    /// Tell whether a prelude opens a block that holds rules
    /// </summary>
    /// <param name="prelude">Collapsed prelude</param>
    /// <returns><c>true</c> for <c>@media</c>, <c>@supports</c>, <c>@container</c> and <c>@layer</c></returns>
    private static bool IsGroupingAtRule(string prelude)
    {
        return prelude.StartsWith("@media", StringComparison.Ordinal)
               || prelude.StartsWith("@supports", StringComparison.Ordinal)
               || prelude.StartsWith("@container", StringComparison.Ordinal)
               || prelude.StartsWith("@layer", StringComparison.Ordinal);
    }

    /// <summary>
    /// Find the brace that closes the block opened at a position
    /// </summary>
    /// <param name="css">Stylesheet text</param>
    /// <param name="open">Index of the opening brace</param>
    /// <returns>Index of the closing brace, or the end of the text for an unclosed block</returns>
    private static int FindClosingBrace(string css, int open)
    {
        var depth = 0;

        for (var index = open; index < css.Length; index++)
        {
            depth += css[index] switch
                     {
                         '{' => 1,
                         '}' => -1,
                         _ => 0,
                     };

            if (depth == 0)
            {
                return index;
            }
        }

        return css.Length;
    }

    /// <summary>
    /// Merge the declarations of a rule body into a declaration map
    /// </summary>
    /// <param name="declarations">Map to extend</param>
    /// <param name="body">Rule body</param>
    private static void MergeDeclarations(Dictionary<string, string> declarations, string body)
    {
        foreach (var (name, value) in GetDeclarationList(body))
        {
            declarations[name] = value;
        }
    }

    /// <summary>
    /// Get the quote state after a character
    /// </summary>
    /// <param name="quote">Open quote character, or <c>\0</c> outside a string</param>
    /// <param name="character">Next character</param>
    /// <returns>New quote state</returns>
    private static char GetQuoteAfter(char quote, char character)
    {
        if (quote == '\0')
        {
            return character is '"' or '\'' ? character : '\0';
        }

        return character == quote ? '\0' : quote;
    }

    /// <summary>
    /// Get the change of the parenthesis depth a character causes outside a string
    /// </summary>
    /// <param name="quote">Open quote character, or <c>\0</c> outside a string</param>
    /// <param name="character">Character</param>
    /// <returns>Change of the depth</returns>
    private static int GetDepthChange(char quote, char character)
    {
        if (quote != '\0')
        {
            return 0;
        }

        return character switch
               {
                   '(' => 1,
                   ')' => -1,
                   _ => 0,
               };
    }

    /// <summary>
    /// Add the collected characters as a part when they are not blank, and clear the collector
    /// </summary>
    /// <param name="parts">Parts</param>
    /// <param name="current">Collected characters</param>
    private static void AddPart(List<string> parts, StringBuilder current)
    {
        var part = CollapseWhitespace(current.ToString());

        current.Clear();

        if (part.Length > 0)
        {
            parts.Add(part);
        }
    }

    #endregion // Methods
}