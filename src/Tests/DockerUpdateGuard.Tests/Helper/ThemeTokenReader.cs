namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Reads the design tokens of the shipped stylesheet <c>wwwroot/app.css</c> as a theme resolves them
/// </summary>
internal static class ThemeTokenReader
{
    #region Constants

    /// <summary>
    /// Selector of the dark token block: it reaches the document root while the layout is dark
    /// </summary>
    private const string DarkBlockSelector = ":is(.dug-dark, :root:has(.dug-dark))";

    /// <summary>
    /// Shipped stylesheet below the host project directory
    /// </summary>
    private const string StylesheetPath = "wwwroot/app.css";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Read the custom properties of the :root block, the light theme
    /// </summary>
    /// <returns>Custom property name to value</returns>
    internal static Dictionary<string, string> ReadLightTokens()
    {
        var body = StylesheetReader.GetRuleBody(StylesheetReader.ReadHostFile(StylesheetPath), ":root");

        Assert.IsNotNull(body, "The stylesheet must have a :root block");

        return StylesheetReader.GetCustomProperties(body);
    }

    /// <summary>
    /// Read the custom properties of the dark token block only
    /// </summary>
    /// <returns>Custom property name to value</returns>
    internal static Dictionary<string, string> ReadDarkBlockTokens()
    {
        var body = StylesheetReader.GetRuleBody(StylesheetReader.ReadHostFile(StylesheetPath), DarkBlockSelector);

        Assert.IsNotNull(body, "The stylesheet must have the dark token block");

        return StylesheetReader.GetCustomProperties(body);
    }

    /// <summary>
    /// Read the tokens a dark layout resolves: the light tokens overridden by the dark block
    /// </summary>
    /// <returns>Custom property name to value</returns>
    internal static Dictionary<string, string> ReadDarkTokens()
    {
        var tokens = ReadLightTokens();

        foreach (var (name, value) in ReadDarkBlockTokens())
        {
            tokens[name] = value;
        }

        return tokens;
    }

    /// <summary>
    /// Read a color token, failing the test when it is missing
    /// </summary>
    /// <param name="tokens">Resolved tokens</param>
    /// <param name="name">Token name</param>
    /// <returns>Color as #RRGGBB</returns>
    internal static string GetColor(Dictionary<string, string> tokens, string name)
    {
        if (tokens.TryGetValue(name, out var value) == false)
        {
            Assert.Fail($"The token {name} must be declared");
        }

        return value;
    }

    /// <summary>
    /// Read a font stack token as its families, without quotes
    /// </summary>
    /// <param name="tokens">Resolved tokens</param>
    /// <param name="name">Token name</param>
    /// <returns>Font families in order</returns>
    internal static string[] GetFontStack(Dictionary<string, string> tokens, string name)
    {
        if (tokens.TryGetValue(name, out var value) == false)
        {
            Assert.Fail($"The token {name} must be declared");
        }

        return [.. StylesheetReader.SplitTopLevel(value, ',').Select(family => family.Trim().Trim('"', '\'').Trim())];
    }

    #endregion // Methods
}