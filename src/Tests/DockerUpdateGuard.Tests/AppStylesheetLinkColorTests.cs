using System.Text.RegularExpressions;

using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests that every classed <c>MudLink</c> of the host project sets MudBlazor's default color
/// </summary>
[TestClass]
public partial class AppStylesheetLinkColorTests
{
    #region Constants

    /// <summary>
    /// Time limit of the markup patterns in milliseconds
    /// </summary>
    private const int RegexTimeoutMilliseconds = 5000;

    #endregion // Constants

    #region Static methods

    /// <summary>
    /// Match the start tag of a MudLink
    /// </summary>
    /// <returns>Regular expression</returns>
    [GeneratedRegex(@"<MudLink\b[^>]*>", RegexOptions.None, RegexTimeoutMilliseconds)]
    private static partial Regex CreateLinkTagPattern();

    /// <summary>
    /// Match a class attribute, its name in any case
    /// </summary>
    /// <returns>Regular expression</returns>
    [GeneratedRegex(@"(?i)\bclass\s*=", RegexOptions.None, RegexTimeoutMilliseconds)]
    private static partial Regex CreateClassAttributePattern();

    /// <summary>
    /// Match the default color attribute exactly
    /// </summary>
    /// <returns>Regular expression</returns>
    [GeneratedRegex(@"\bColor=""@?Color\.Default""", RegexOptions.None, RegexTimeoutMilliseconds)]
    private static partial Regex CreateDefaultColorPattern();

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify the helper patterns accept a tag with the default color and reject one without or with another color
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void AppStylesheetLinkColorPatternsRecognizeClassAndDefaultColor()
    {
        var withColor = "<MudLink Href=\"/a\" Color=\"Color.Default\" Class=\"table-link\">";
        var withBoundColor = "<MudLink Href=\"/a\" Color=\"@Color.Default\" class=\"table-link\">";
        var inherit = "<MudLink Href=\"/a\" Color=\"Color.Inherit\" Class=\"table-link\">";

        Assert.IsTrue(CreateLinkTagPattern().IsMatch(withColor), "The tag pattern must match a link start tag");
        Assert.IsTrue(CreateClassAttributePattern().IsMatch(withBoundColor), "The class pattern must ignore the case of the attribute name");
        Assert.IsTrue(CreateDefaultColorPattern().IsMatch(withColor), "The color pattern must accept the literal form");
        Assert.IsTrue(CreateDefaultColorPattern().IsMatch(withBoundColor), "The color pattern must accept the bound form");
        Assert.IsFalse(CreateDefaultColorPattern().IsMatch(inherit), "The color pattern must reject another color");
    }

    /// <summary>
    /// Verify every MudLink with a class attribute sets the default color, so MudBlazor's primary color class does not override the class
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void AppStylesheetClassedMudLinksSetDefaultColor()
    {
        var componentsDirectory = Path.Combine(HostProjectDirectory.GetPath(), "Components");
        var files = Directory.EnumerateFiles(componentsDirectory, "*.razor", SearchOption.AllDirectories)
                             .Select(file => Path.GetRelativePath(HostProjectDirectory.GetPath(), file).Replace('\\', '/'))
                             .Order(StringComparer.Ordinal)
                             .ToList();
        var offenders = new List<string>();
        var checkedInCell = 0;

        foreach (var file in files)
        {
            var tags = CreateLinkTagPattern().Matches(StylesheetReader.ReadHostFile(file))
                                             .Select(match => match.Value)
                                             .Where(tag => CreateClassAttributePattern().IsMatch(tag))
                                             .ToList();

            if (file.EndsWith("/RuntimeContainerCell.razor", StringComparison.Ordinal))
            {
                checkedInCell += tags.Count;
            }

            offenders.AddRange(tags.Where(tag => CreateDefaultColorPattern().IsMatch(tag) == false)
                                   .Select(tag => $"{file}: {tag}"));
        }

        Assert.IsGreaterThanOrEqualTo(2, checkedInCell, "The guard must see the two classed links of the runtime container cell");
        Assert.IsEmpty(offenders, $"Every classed MudLink must set Color=\"Color.Default\": {string.Join(" | ", offenders)}");
    }

    #endregion // Methods
}