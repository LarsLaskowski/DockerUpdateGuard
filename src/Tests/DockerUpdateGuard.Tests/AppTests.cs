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
    private const string InterPreload = "<link rel=\"preload\" href=\"@Assets[\"fonts/InterVariable.woff2\"]\" as=\"font\" type=\"font/woff2\" crossorigin />";

    /// <summary>
    /// Preload line of the Space Grotesk font
    /// </summary>
    private const string SpaceGroteskPreload = "<link rel=\"preload\" href=\"@Assets[\"fonts/SpaceGrotesk-Variable-latin.woff2\"]\" as=\"font\" type=\"font/woff2\" crossorigin />";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Asset path of a preload line
    /// </summary>
    private static readonly Regex _preloadPathPattern = new("<link rel=\"preload\" href=\"@Assets\\[\"(?<path>[^\"]+)\"\\]\"",
                                                            RegexOptions.CultureInvariant,
                                                            TimeSpan.FromSeconds(5));

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify the document preloads Space Grotesk after Inter, in the same form, and every preloaded asset exists
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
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

    #endregion // Methods
}