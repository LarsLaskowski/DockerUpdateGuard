using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="StylesheetReader"/>
/// </summary>
[TestClass]
public class StylesheetReaderTests
{
    #region Constants

    /// <summary>
    /// Stylesheet with a comment, a grouped selector over two lines, a media block and a font face
    /// </summary>
    private const string SampleCss = """
                                     /* header { color: red; } */
                                     @font-face {
                                         font-family: "Demo";
                                         src: url("fonts/a;b.woff2") format("woff2");
                                     }

                                     :root {
                                         --dug-a: #AABBCC;
                                         --dug-b: Inter, "Segoe UI",   sans-serif;
                                         color: var(--dug-a);
                                     }

                                     .one,
                                     .two:is(.x, .y) {
                                         margin: 0;
                                     }

                                     .one {
                                         margin: 4px;
                                         padding: 1px
                                     }

                                     @media (max-width: 960px) {
                                         .one {
                                             margin: 9px;
                                         }
                                     }
                                     """;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Parts expected from splitting the sample list
    /// </summary>
    private static readonly string[] _expectedSplitParts = ["a:is(b, c)", "\"d,e\"", "f"];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify CRLF and LF text both come out with LF only
    /// </summary>
    [TestMethod]
    public void StylesheetReaderNormalizeLineEndingsWithCrlfInputReturnsLfOnly()
    {
        var normalized = StylesheetReader.NormalizeLineEndings("a {\r\n    b: c;\r\n}\r\n");

        Assert.AreEqual("a {\n    b: c;\n}\n", normalized, "Every CRLF must become LF");
        Assert.AreEqual("a\nb", StylesheetReader.NormalizeLineEndings("a\nb"), "LF text must stay unchanged");
    }

    /// <summary>
    /// Verify the app stylesheet is read without carriage returns even when it is checked out with CRLF
    /// </summary>
    [TestMethod]
    public void StylesheetReaderReadHostFileReturnsTextWithoutCarriageReturns()
    {
        var css = StylesheetReader.ReadHostFile("wwwroot/app.css");

        Assert.DoesNotContain("\r", css, "The stylesheet text must carry no carriage return");
        Assert.Contains(":root", css, "The stylesheet text must be the content of app.css");
    }

    /// <summary>
    /// Verify a rule is found by its exact selector text whatever the line breaks between its selectors, and a comment is ignored
    /// </summary>
    [TestMethod]
    public void StylesheetReaderGetRuleBodyFindsRuleByExactSelectorText()
    {
        var crlfCss = StylesheetReader.NormalizeLineEndings(SampleCss).Replace("\n", "\r\n", StringComparison.Ordinal);

        var body = StylesheetReader.GetRuleBody(crlfCss, ".one, .two:is(.x, .y)");

        Assert.IsNotNull(body, "A grouped selector list must be found by its collapsed text");
        Assert.AreEqual("margin: 0;", StylesheetReader.CollapseWhitespace(body), "The body of the first matching rule must be returned");
        Assert.IsNull(StylesheetReader.GetRuleBody(crlfCss, "header"), "A rule inside a comment must not be found");
        Assert.IsNull(StylesheetReader.GetRuleBody(crlfCss, ".two"), "A part of a selector list is not the exact selector text");
    }

    /// <summary>
    /// Verify rules inside a media block carry its prelude as context and are not top-level rules
    /// </summary>
    [TestMethod]
    public void StylesheetReaderGetRulesReportsMediaContext()
    {
        var rules = StylesheetReader.GetRules(SampleCss);

        var mediaRules = rules.Where(rule => rule.Context == "@media (max-width: 960px)").ToList();

        Assert.HasCount(1, mediaRules, "The media block must hold one rule");
        Assert.AreEqual(".one", mediaRules[0].Selector, "The rule of the media block must keep its selector");
        Assert.HasCount(5, rules, "The font face, :root, the grouped rule, .one and the media rule must be found");
        Assert.AreEqual("@font-face", rules[0].Selector, "The font face must be reported with its at-rule name");
    }

    /// <summary>
    /// Verify rules inside nested at-rules, a container query in a media block, carry the preludes joined by one space, outermost first
    /// </summary>
    [TestMethod]
    public void StylesheetReaderGetRulesReadsNestedContainerRules()
    {
        const string css = """
                           .a { color: red; }
                           @media (min-width: 960px) {
                               .a { color: green; }
                               @container box (min-width: 660px) {
                                   .a { color: blue; }
                               }
                           }
                           @container box (min-width: 100px) {
                               .b { color: pink; }
                           }
                           """;

        var rules = StylesheetReader.GetRules(css);

        Assert.HasCount(4, rules, "The four rules must be found, the at-rules themselves are not rules");
        Assert.AreEqual(string.Empty, rules[0].Context, "A top-level rule must have no context");
        Assert.AreEqual("@media (min-width: 960px)", rules[1].Context, "A rule under one at-rule must keep that prelude as context");
        Assert.AreEqual("@media (min-width: 960px) @container box (min-width: 660px)", rules[2].Context, "A nested rule must carry both preludes, outermost first");
        Assert.AreEqual("@container box (min-width: 100px)", rules[3].Context, "A rule in a container query alone must carry its prelude");
        Assert.AreEqual(".a", rules[2].Selector, "The nested rule must keep its selector");
    }

    /// <summary>
    /// Verify the declarations of every top-level rule that names the selector are merged, a later one overriding an earlier one
    /// </summary>
    [TestMethod]
    public void StylesheetReaderGetDeclarationsMergesTopLevelRulesNamingTheSelector()
    {
        var declarations = StylesheetReader.GetDeclarations(SampleCss, ".one");

        Assert.AreEqual("4px", declarations["margin"], "The later top-level rule must override the earlier one and the media rule must not count");
        Assert.AreEqual("1px", declarations["padding"], "A last declaration without a semicolon must be read");
        Assert.HasCount(2, declarations, "Only margin and padding must be declared");
    }

    /// <summary>
    /// Verify custom properties are read with collapsed values and semicolons inside strings or parentheses do not split a declaration
    /// </summary>
    [TestMethod]
    public void StylesheetReaderGetCustomPropertiesReturnsOnlyCustomProperties()
    {
        var body = StylesheetReader.GetRuleBody(SampleCss, ":root");

        var properties = StylesheetReader.GetCustomProperties(body!);

        Assert.HasCount(2, properties, "The plain color declaration must not be a custom property");
        Assert.AreEqual("#AABBCC", properties["--dug-a"], "A value must be read as written");
        Assert.AreEqual("Inter, \"Segoe UI\", sans-serif", properties["--dug-b"], "White space inside a value must collapse");

        var fontFace = StylesheetReader.GetRules(SampleCss)[0];
        var declarations = StylesheetReader.GetDeclarationList(fontFace.Body);

        Assert.AreEqual("url(\"fonts/a;b.woff2\") format(\"woff2\")", declarations[1].Value, "A semicolon inside parentheses must not split the declaration");
    }

    /// <summary>
    /// Verify splitting honors parentheses and quotes
    /// </summary>
    [TestMethod]
    public void StylesheetReaderSplitTopLevelKeepsNestedAndQuotedSeparators()
    {
        var parts = StylesheetReader.SplitTopLevel("a:is(b, c), \"d,e\" ,, f", ',');

        Assert.AreSequenceEqual(_expectedSplitParts, parts, "Only separators outside parentheses and quotes may split");
    }

    /// <summary>
    /// Verify the cascade comparison: higher specificity wins whatever the order, equal specificity is decided by the later rule, and an equal earlier rule loses
    /// </summary>
    /// <param name="selector">Selector of the rule asked about</param>
    /// <param name="order">Order of that rule</param>
    /// <param name="otherSelector">Selector of the competing rule</param>
    /// <param name="otherOrder">Order of the competing rule</param>
    /// <param name="expected">Expected result</param>
    [TestMethod]
    [DataRow(".a .b", 1, ".c", 9, true)]
    [DataRow(".c", 9, ".a .b", 1, false)]
    [DataRow(".a .b", 5, ".c .d", 2, true)]
    [DataRow(".a .b", 2, ".c .d", 5, false)]
    [DataRow(".a .b", 3, ".c .d", 3, false)]
    [DataRow(".a:not(.b)", 1, ".c", 0, true)]
    [DataRow(".b", 7, "td.a", 1, false)]
    public void StylesheetReaderOverridesComparesSpecificityThenOrder(string selector, int order, string otherSelector, int otherOrder, bool expected)
    {
        var actual = StylesheetReader.Overrides(selector, order, otherSelector, otherOrder);

        Assert.AreEqual(expected, actual, $"'{selector}' (order {order}) against '{otherSelector}' (order {otherOrder})");
    }

    /// <summary>
    /// Verify the specificity counts ids, classes with attribute selectors and pseudo-classes, and types with pseudo-elements
    /// </summary>
    /// <param name="selector">Complex selector</param>
    /// <param name="ids">Expected id count</param>
    /// <param name="classes">Expected class count</param>
    /// <param name="types">Expected type count</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow(".a .b .c.d", 0, 4, 0)]
    [DataRow("#x .a::before", 1, 1, 1)]
    [DataRow("td.a:hover", 0, 2, 1)]
    [DataRow(".a[href=\"x y\"]", 0, 2, 0)]
    [DataRow("a:not(.b)", 0, 1, 1)]
    [DataRow(".a   >   .b", 0, 2, 0)]
    public void StylesheetReaderGetSpecificityCountsSelectorParts(string selector, int ids, int classes, int types)
    {
        var specificity = StylesheetReader.GetSpecificity(selector);

        Assert.AreEqual((ids, classes, types), specificity, $"The specificity of '{selector}' must be counted by its parts");
    }

    /// <summary>
    /// Verify the specificity rejects functional pseudo-classes other than a single-argument <c>:not</c>
    /// </summary>
    /// <param name="selector">Complex selector</param>
    [TestMethod]
    [DataRow("li:nth-child(2n+1)")]
    [DataRow(":where(.a .b)")]
    [DataRow(":is(.a, #b)")]
    [DataRow(":not(.a, .b)")]
    public void StylesheetReaderGetSpecificityUnsupportedPseudoClassThrows(string selector)
    {
        Assert.ThrowsExactly<NotSupportedException>(() => StylesheetReader.GetSpecificity(selector), $"The selector '{selector}' must not be counted silently");
    }

    #endregion // Methods
}