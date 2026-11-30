using System.Xml.Linq;

using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the shipped brand assets <c>wwwroot/favicon.svg</c> and <c>wwwroot/logo-dg-shield.svg</c>
/// </summary>
[TestClass]
public class AppBrandAssetsTests
{
    #region Constants

    /// <summary>
    /// Outer shield path of the brand
    /// </summary>
    private const string ShieldPath = "M64 8c20 14 37 18 52 20v34c0 28-18 47-52 58C30 109 12 90 12 62V28c15-2 32-6 52-20Z";

    /// <summary>
    /// Light accent color of the brand, the only color of the flat shield
    /// </summary>
    private const string AccentColor = "#2563EB";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Local names of the elements of a gradient, a letter or a second layer, which the flat shield must not have
    /// </summary>
    private static readonly string[] _bannedElements = ["linearGradient", "radialGradient", "stop", "defs", "text", "filter"];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify an asset is the flat one-color shield, a single outer shield path in the accent color without gradient, letters or opacity
    /// </summary>
    /// <param name="path">Path of the asset below the host project directory</param>
    /// <param name="title">Expected accessible title, or null when the asset has none</param>
    /// <param name="description">Expected accessible description, or null when the asset has none</param>
    [TestMethod]
    [TestCategory("AC8")]
    [DataRow("wwwroot/favicon.svg", null, null)]
    [DataRow("wwwroot/logo-dg-shield.svg", "DockerUpdateGuard logo", "Shield icon")]
    public void AppBrandAssetsAreFlatOneColorShield(string path, string? title, string? description)
    {
        var document = XDocument.Parse(StylesheetReader.ReadHostFile(path));
        var mismatches = FindShieldMismatches(document).Concat(FindTextMismatches(document, "title", title))
                                                       .Concat(FindTextMismatches(document, "desc", description))
                                                       .ToList();

        Assert.AreEqual(string.Empty, string.Join("; ", mismatches), $"{path} must be the flat one-color shield");
    }

    /// <summary>
    /// Find the differences of a document from the flat one-color shield
    /// </summary>
    /// <param name="document">Parsed asset</param>
    /// <returns>One text per difference</returns>
    private static IEnumerable<string> FindShieldMismatches(XDocument document)
    {
        var elements = document.Descendants().ToList();
        var paths = elements.Where(element => element.Name.LocalName == "path").ToList();

        if (document.Root?.Attribute("viewBox")?.Value != "0 0 128 128")
        {
            yield return "the view box is not 0 0 128 128";
        }

        if (paths.Count != 1)
        {
            yield return $"the asset has {paths.Count} paths instead of the one outer shield";
        }

        foreach (var path in paths.Where(path => path.Attribute("d")?.Value != ShieldPath || string.Equals(path.Attribute("fill")?.Value, AccentColor, StringComparison.OrdinalIgnoreCase) == false))
        {
            yield return $"the path is not the outer shield filled {AccentColor}: d={path.Attribute("d")?.Value}, fill={path.Attribute("fill")?.Value}";
        }

        foreach (var banned in elements.Where(element => _bannedElements.Contains(element.Name.LocalName)))
        {
            yield return $"the asset has a {banned.Name.LocalName} element";
        }

        foreach (var attribute in elements.Attributes().Where(attribute => attribute.Name.LocalName is "opacity" or "fill-opacity" or "stroke"))
        {
            yield return $"the asset has the attribute {attribute.Name.LocalName}";
        }
    }

    /// <summary>
    /// Compare the text of an element with the expected one, or require the element to be absent
    /// </summary>
    /// <param name="document">Parsed asset</param>
    /// <param name="name">Local name of the element</param>
    /// <param name="expected">Expected text, or null when there is no such element</param>
    /// <returns>One text per difference</returns>
    private static IEnumerable<string> FindTextMismatches(XDocument document, string name, string? expected)
    {
        var actual = document.Descendants().SingleOrDefault(element => element.Name.LocalName == name)?.Value;

        if (actual != expected)
        {
            yield return $"the {name} is '{actual}' instead of '{expected}'";
        }
    }

    #endregion // Methods
}