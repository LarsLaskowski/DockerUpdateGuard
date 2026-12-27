using System.Text.RegularExpressions;

using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the shipped document <c>Components/App.razor</c> and the static assets it points at
/// </summary>
[TestClass]
public class AppTests
{
    #region Constants

    /// <summary>
    /// Document component below the host project directory
    /// </summary>
    private const string AppPath = "Components/App.razor";

    /// <summary>
    /// Preload line of the Inter font
    /// </summary>
    private const string InterPreload = "<link rel=\"preload\" href=\"fonts/InterVariable.woff2\" as=\"font\" type=\"font/woff2\" crossorigin />";

    /// <summary>
    /// Preload line of the Space Grotesk font
    /// </summary>
    private const string SpaceGroteskPreload = "<link rel=\"preload\" href=\"fonts/SpaceGrotesk-Variable-latin.woff2\" as=\"font\" type=\"font/woff2\" crossorigin />";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Address of a preload line
    /// </summary>
    private static readonly Regex _preloadPathPattern = new("<link rel=\"preload\" href=\"(?<path>[^\"]+)\"",
                                                            RegexOptions.CultureInvariant,
                                                            TimeSpan.FromSeconds(5));

    /// <summary>
    /// Address of a font preload line: the href of a link that preloads as a font
    /// </summary>
    private static readonly Regex _fontPreloadHrefPattern = new("<link\\s+rel=\"preload\"[^>]*\\sas=\"font\"[^>]*\\shref=\"(?<href>[^\"]+)\"|<link\\s+rel=\"preload\"[^>]*\\shref=\"(?<href>[^\"]+)\"[^>]*\\sas=\"font\"",
                                                                RegexOptions.CultureInvariant,
                                                                TimeSpan.FromSeconds(5));

    /// <summary>
    /// Address inside the url() of a font source
    /// </summary>
    private static readonly Regex _fontUrlPattern = new("url\\(\\s*[\"']?(?<url>[^\"')]+)[\"']?\\s*\\)",
                                                        RegexOptions.CultureInvariant,
                                                        TimeSpan.FromSeconds(5));

    /// <summary>
    /// Opening tag of a script element
    /// </summary>
    private static readonly Regex _scriptTagPattern = new("<script\\b[^>]*>",
                                                          RegexOptions.CultureInvariant | RegexOptions.IgnoreCase,
                                                          TimeSpan.FromSeconds(5));

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify the document preloads Space Grotesk after Inter, in the same form, and every preloaded asset exists
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    [TestCategory("AC1")]
    public void AppPreloadsShippedSpaceGroteskFont()
    {
        var lines = StylesheetReader.ReadHostFile(AppPath)
                                    .Split('\n')
                                    .Select(line => line.Trim())
                                    .ToList();

        var interIndex = lines.IndexOf(InterPreload);
        var groteskIndex = lines.IndexOf(SpaceGroteskPreload);

        Assert.IsGreaterThanOrEqualTo(0, interIndex, "The preload of Inter must stay");
        Assert.IsGreaterThan(interIndex, groteskIndex, "The preload of Space Grotesk must follow Inter's in the same form");

        var missing = lines.Select(line => _preloadPathPattern.Match(line))
                           .Where(match => match.Success)
                           .Select(match => match.Groups["path"].Value)
                           .Where(path => File.Exists(Path.Combine(HostProjectDirectory.GetPath(), "wwwroot", path)) == false)
                           .ToList();

        Assert.AreEqual(string.Empty, string.Join(", ", missing), "Every preload must point at an existing asset of wwwroot");
    }

    /// <summary>
    /// Verify the document preloads each font of an @font-face rule exactly once under the address the stylesheet loads it from, so the browser requests it once
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void AppPreloadsEveryFontUnderItsFontFaceUrl()
    {
        var css = StylesheetReader.ReadHostFile("wwwroot/app.css");
        var app = StylesheetReader.ReadHostFile(AppPath);

        var fontUrls = StylesheetReader.GetRules(css)
                                       .Where(rule => rule.Selector == "@font-face")
                                       .SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body))
                                       .Where(declaration => declaration.Name == "src")
                                       .SelectMany(declaration => _fontUrlPattern.Matches(declaration.Value))
                                       .Select(match => match.Groups["url"].Value)
                                       .Order(StringComparer.Ordinal)
                                       .ToList();

        var preloads = app.Split('\n')
                          .Select(line => _fontPreloadHrefPattern.Match(line.Trim()))
                          .Where(match => match.Success)
                          .Select(match => match.Groups["href"].Value)
                          .Order(StringComparer.Ordinal)
                          .ToList();

        Assert.IsNotEmpty(fontUrls, "The stylesheet must declare at least one font");
        Assert.AreEqual(string.Join(", ", fontUrls), string.Join(", ", preloads), "Every font of an @font-face rule must be preloaded exactly once under the url() text of the rule");
        Assert.Contains("<base href=\"/\" />", app, StringComparison.Ordinal, "The base address must stay, it makes the equal text an equal address");
        Assert.Contains("<link rel=\"stylesheet\" href=\"@Assets[\"app.css\"]\" />", app, StringComparison.Ordinal, "The stylesheet must be linked from the wwwroot root");
    }

    /// <summary>
    /// Verify the variable latin font and its license text are shipped in wwwroot/fonts
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void AppShipsSpaceGroteskFontWithItsLicense()
    {
        var fontPath = Path.Combine(HostProjectDirectory.GetPath(), "wwwroot", "fonts", "SpaceGrotesk-Variable-latin.woff2");

        Assert.IsTrue(File.Exists(fontPath), "The Space Grotesk font file must be in wwwroot/fonts");

        var header = File.ReadAllBytes(fontPath).Take(4).ToArray();

        Assert.AreSequenceEqual("wOF2"u8.ToArray(), header, "The font file must be a woff2 file");

        var license = StylesheetReader.ReadHostFile("wwwroot/fonts/SpaceGrotesk-OFL.txt");

        Assert.Contains("SIL OPEN FONT LICENSE Version 1.1", license, StringComparison.OrdinalIgnoreCase, "The license text must be the SIL Open Font License 1.1 and sit next to the font");
    }

    /// <summary>
    /// Verify the document renders the connection notice before the interactive routes and without a render mode, so it exists without a circuit
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void AppRendersConnectionNoticeOutsideInteractiveRoutes()
    {
        var lines = StylesheetReader.ReadHostFile(AppPath)
                                    .Split('\n')
                                    .Select(line => line.Trim())
                                    .ToList();

        var noticeIndex = lines.IndexOf("<ConnectionNotice />");
        var routesIndex = lines.FindIndex(line => line.StartsWith("<Routes @rendermode=", StringComparison.Ordinal));

        Assert.IsGreaterThan(0, noticeIndex, "The notice must be rendered statically, without a render mode");
        Assert.IsGreaterThan(noticeIndex, routesIndex, "The routes must stay, with a render mode, and follow the notice");
    }

    /// <summary>
    /// Verify the document renders the circuit error notice before the connection notice and without a render mode, so every page holds it outside the interactive routes
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void AppRendersCircuitErrorNoticeOutsideInteractiveRoutes()
    {
        var lines = StylesheetReader.ReadHostFile(AppPath)
                                    .Split('\n')
                                    .Select(line => line.Trim())
                                    .ToList();

        var connectionIndex = lines.IndexOf("<ConnectionNotice />");
        var circuitErrorIndex = lines.IndexOf("<CircuitErrorNotice />");

        Assert.IsGreaterThan(0, circuitErrorIndex, "The notice must be rendered statically, without a render mode");
        Assert.IsGreaterThan(circuitErrorIndex, connectionIndex, "The connection notice must stay and follow the notice");
    }

    /// <summary>
    /// Verify every script element of the document loads a file, so none carries an inline script; the import map is rendered by the framework component and is not a script element here
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void AppLoadsEveryScriptFromFile()
    {
        var scripts = _scriptTagPattern.Matches(StylesheetReader.ReadHostFile(AppPath))
                                       .Select(match => match.Value)
                                       .ToList();

        var inline = scripts.Where(script => script.Contains(" src=\"", StringComparison.Ordinal) == false)
                            .ToList();

        Assert.IsNotEmpty(scripts, "The document must load its scripts");
        Assert.AreEqual(string.Empty, string.Join(", ", inline), "Every script element must name a file in src");
    }

    #endregion // Methods
}