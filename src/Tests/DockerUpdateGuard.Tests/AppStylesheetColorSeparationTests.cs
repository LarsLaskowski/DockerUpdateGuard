using System.Reflection;

using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the separation of the severity, scan and network colors of the shipped stylesheet <c>wwwroot/app.css</c> in both themes
/// </summary>
[TestClass]
public class AppStylesheetColorSeparationTests
{
    #region Constants

    /// <summary>
    /// Minimum contrast between two colors that are told apart from each other
    /// </summary>
    private const double NeighborContrast = 1.5;

    /// <summary>
    /// Minimum contrast of a graphic against the panel surface (WCAG non-text contrast)
    /// </summary>
    private const double GraphicContrast = 3.0;

    /// <summary>
    /// Token of the panel surface the graphics sit on
    /// </summary>
    private const string SurfaceToken = "--dug-surface";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Themes the tokens are checked in
    /// </summary>
    private static readonly string[] _themes = ["light", "dark"];

    /// <summary>
    /// Pairs of colors that are told apart: severity neighbors, scan results and the two network lines
    /// </summary>
    private static readonly (string First, string Second)[] _neighborPairs = [
                                                                                 ("--dug-sev-critical", "--dug-sev-high"),
                                                                                 ("--dug-sev-high", "--dug-sev-medium"),
                                                                                 ("--dug-sev-medium", "--dug-sev-low"),
                                                                                 ("--dug-scan-succeeded", "--dug-scan-partial"),
                                                                                 ("--dug-scan-partial", "--dug-scan-failed"),
                                                                                 ("--dug-scan-succeeded", "--dug-scan-failed"),
                                                                                 ("--dug-chart-net-rx", "--dug-chart-net-tx"),
                                                                             ];

    /// <summary>
    /// Graphic tokens that must stand out from the surface
    /// </summary>
    private static readonly string[] _graphicTokens = [
                                                          "--dug-sev-critical",
                                                          "--dug-sev-high",
                                                          "--dug-sev-medium",
                                                          "--dug-sev-low",
                                                          "--dug-scan-succeeded",
                                                          "--dug-scan-partial",
                                                          "--dug-scan-failed",
                                                          "--dug-scan-pending",
                                                          "--dug-chart-net-rx",
                                                          "--dug-chart-net-tx",
                                                      ];

    #endregion // Fields

    #region Static methods

    /// <summary>
    /// Get the rows of the neighbor test: theme, first token, second token
    /// </summary>
    /// <returns>Rows</returns>
    public static IEnumerable<object[]> GetNeighborPairs()
    {
        return _themes.SelectMany(theme => _neighborPairs.Select(pair => new object[] { theme, pair.First, pair.Second }));
    }

    /// <summary>
    /// Get the rows of the surface test: theme, token
    /// </summary>
    /// <returns>Rows</returns>
    public static IEnumerable<object[]> GetGraphicTokens()
    {
        return _themes.SelectMany(theme => _graphicTokens.Select(token => new object[] { theme, token }));
    }

    /// <summary>
    /// Name a neighbor row by its pair
    /// </summary>
    /// <param name="methodInfo">Test method</param>
    /// <param name="data">Row</param>
    /// <returns>Display name</returns>
    public static string GetPairDisplayName(MethodInfo methodInfo, object?[] data)
    {
        return $"{methodInfo.Name} ({data[0]}: {data[1]} and {data[2]})";
    }

    /// <summary>
    /// Name a surface row by its token
    /// </summary>
    /// <param name="methodInfo">Test method</param>
    /// <param name="data">Row</param>
    /// <returns>Display name</returns>
    public static string GetTokenDisplayName(MethodInfo methodInfo, object?[] data)
    {
        return $"{methodInfo.Name} ({data[0]}: {data[1]})";
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify two colors that are told apart differ by at least the neighbor contrast in the theme
    /// </summary>
    /// <param name="theme">Theme: light or dark</param>
    /// <param name="firstToken">First token</param>
    /// <param name="secondToken">Second token</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DynamicData(nameof(GetNeighborPairs), DynamicDataDisplayName = nameof(GetPairDisplayName))]
    public void AppStylesheetColorSeparationNeighborPairsDifferInContrast(string theme, string firstToken, string secondToken)
    {
        var tokens = ReadTheme(theme);

        var ratio = ContrastRatio.Calculate(ThemeTokenReader.GetColor(tokens, firstToken), ThemeTokenReader.GetColor(tokens, secondToken));

        Assert.IsGreaterThanOrEqualTo(NeighborContrast, ratio, $"{firstToken} and {secondToken} in the {theme} theme have a contrast of {ratio:0.00}:1");
    }

    /// <summary>
    /// Verify each severity, scan and network graphic reaches the graphic contrast against the surface in the theme
    /// </summary>
    /// <param name="theme">Theme: light or dark</param>
    /// <param name="token">Graphic token</param>
    [TestMethod]
    [TestCategory("AC2")]
    [DynamicData(nameof(GetGraphicTokens), DynamicDataDisplayName = nameof(GetTokenDisplayName))]
    public void AppStylesheetColorSeparationGraphicTokensReachContrastOnSurface(string theme, string token)
    {
        var tokens = ReadTheme(theme);

        var ratio = ContrastRatio.Calculate(ThemeTokenReader.GetColor(tokens, token), ThemeTokenReader.GetColor(tokens, SurfaceToken));

        Assert.IsGreaterThanOrEqualTo(GraphicContrast, ratio, $"{token} on {SurfaceToken} in the {theme} theme has a contrast of {ratio:0.00}:1");
    }

    /// <summary>
    /// Verify the contrast against the surface falls strictly from critical over high and medium to low in the theme
    /// </summary>
    /// <param name="theme">Theme: light or dark</param>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("light")]
    [DataRow("dark")]
    public void AppStylesheetColorSeparationSeverityContrastFallsFromCriticalToLow(string theme)
    {
        var tokens = ReadTheme(theme);

        var critical = GetSurfaceContrast(tokens, "--dug-sev-critical");
        var high = GetSurfaceContrast(tokens, "--dug-sev-high");
        var medium = GetSurfaceContrast(tokens, "--dug-sev-medium");
        var low = GetSurfaceContrast(tokens, "--dug-sev-low");

        Assert.IsGreaterThan(high, critical, $"Critical ({critical:0.00}:1) must stand out more than high ({high:0.00}:1) in the {theme} theme");
        Assert.IsGreaterThan(medium, high, $"High ({high:0.00}:1) must stand out more than medium ({medium:0.00}:1) in the {theme} theme");
        Assert.IsGreaterThan(low, medium, $"Medium ({medium:0.00}:1) must stand out more than low ({low:0.00}:1) in the {theme} theme");
    }

    #endregion // Methods

    #region Helper methods

    /// <summary>
    /// Calculate the contrast of a token against the surface
    /// </summary>
    /// <param name="tokens">Tokens of the theme</param>
    /// <param name="token">Token name</param>
    /// <returns>Contrast ratio</returns>
    private static double GetSurfaceContrast(Dictionary<string, string> tokens, string token)
    {
        return ContrastRatio.Calculate(ThemeTokenReader.GetColor(tokens, token), ThemeTokenReader.GetColor(tokens, SurfaceToken));
    }

    /// <summary>
    /// Read the tokens a theme resolves
    /// </summary>
    /// <param name="theme">Theme: light or dark</param>
    /// <returns>Custom property name to value</returns>
    private static Dictionary<string, string> ReadTheme(string theme)
    {
        return theme == "dark" ? ThemeTokenReader.ReadDarkTokens() : ThemeTokenReader.ReadLightTokens();
    }

    #endregion // Helper methods
}