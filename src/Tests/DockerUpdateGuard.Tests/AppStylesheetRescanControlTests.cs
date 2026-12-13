using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the rules of <c>wwwroot/app.css</c> that style the vulnerability rescan control
/// </summary>
[TestClass]
public class AppStylesheetRescanControlTests
{
    #region Constants

    /// <summary>
    /// Shipped stylesheet below the host project directory
    /// </summary>
    private const string StylesheetPath = "wwwroot/app.css";

    /// <summary>
    /// Class of the split layout
    /// </summary>
    private const string SplitClass = "vulnerability-rescan-control--split";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify the lines of the split layout's details part are block-level again, although the control's inline rule hits every secondary text of the control
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void AppStylesheetRescanControlSplitDetailsLinesAreBlockLevel()
    {
        var rules = StylesheetReader.GetRules(StylesheetReader.ReadHostFile(StylesheetPath))
                                    .SelectMany(rule => StylesheetReader.SplitTopLevel(rule.Selector, ',').Select(entry => (Entry: entry, rule.Body)))
                                    .Where(rule => rule.Entry.Contains("table-secondary", StringComparison.Ordinal))
                                    .ToList();
        var blockRules = rules.Where(rule => rule.Entry.Contains(SplitClass, StringComparison.Ordinal)
                                             && rule.Entry.Contains("__details", StringComparison.Ordinal)
                                             && HasDisplay(rule.Body, "block"))
                              .ToList();
        var inlineRules = rules.Where(rule => HasDisplay(rule.Body, "inline"))
                               .ToList();
        var inlineScopedAway = inlineRules.Count > 0
                               && inlineRules.All(rule => rule.Entry.Contains($":not(.{SplitClass})", StringComparison.Ordinal));

        Assert.IsTrue(blockRules.Count > 0 || inlineScopedAway, "The table-secondary lines inside the split layout's details part must be display: block, or the inline rule must exclude the split layout");
    }

    /// <summary>
    /// Verify the embedded assessment wraps unbreakable text such as a scanner error with a registry URL instead of widening the details column
    /// </summary>
    [TestMethod]
    public void AppStylesheetEmbeddedAssessmentWrapsUnbreakableTextWithinItsColumn()
    {
        var declarations = StylesheetReader.GetRules(StylesheetReader.ReadHostFile(StylesheetPath))
                                           .SelectMany(rule => StylesheetReader.SplitTopLevel(rule.Selector, ',').Select(entry => (Entry: entry.Trim(), rule.Body)))
                                           .Where(rule => rule.Entry.StartsWith(".dug-assessment-embedded", StringComparison.Ordinal))
                                           .SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body))
                                           .Select(declaration => $"{declaration.Name}: {declaration.Value}")
                                           .ToList();

        Assert.Contains("overflow-wrap: anywhere", declarations, "Text inside the embedded assessment must wrap anywhere");
        Assert.Contains("max-width: 100%", declarations, "The embedded assessment must not grow wider than its column");
    }

    #endregion // Methods

    #region Helper methods

    /// <summary>
    /// Check whether a rule body sets <c>display</c> to a value
    /// </summary>
    /// <param name="body">Rule body</param>
    /// <param name="value">Expected display value</param>
    /// <returns><c>true</c> when the body declares it</returns>
    private static bool HasDisplay(string body, string value)
    {
        return StylesheetReader.GetDeclarationList(body)
                               .Any(declaration => declaration.Name == "display" && declaration.Value == value);
    }

    #endregion // Helper methods
}