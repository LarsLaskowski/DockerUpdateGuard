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
    /// Verify the embedded assessment and its text lines wrap unbreakable text such as a scanner error with a registry URL instead of widening the details column
    /// </summary>
    [TestMethod]
    public void AppStylesheetEmbeddedAssessmentWrapsUnbreakableTextWithinItsColumn()
    {
        var container = GetDeclarations(".dug-assessment-embedded");
        var text = GetDeclarations(".dug-assessment-embedded .table-secondary");
        var remediation = GetDeclarations(".dug-assessment-embedded .summary-remediation");

        Assert.AreEqual("0", container.GetValueOrDefault("min-width"), "The embedded assessment must be allowed to shrink below its content");
        Assert.AreEqual("100%", container.GetValueOrDefault("max-width"), "The embedded assessment must not grow wider than its column");
        Assert.AreEqual("anywhere", text.GetValueOrDefault("overflow-wrap"), "Secondary lines of the embedded assessment must wrap anywhere");
        Assert.AreEqual("anywhere", remediation.GetValueOrDefault("overflow-wrap"), "The remediation line of the embedded assessment must wrap anywhere");
    }

    /// <summary>
    /// Verify the secondary lines of the split layout's details part, such as a rescan error, wrap anywhere
    /// </summary>
    [TestMethod]
    public void AppStylesheetRescanControlSplitDetailsLinesWrapAnywhere()
    {
        var declarations = GetDeclarations($".{SplitClass} .vulnerability-rescan-control__details .table-secondary");

        Assert.AreEqual("anywhere", declarations.GetValueOrDefault("overflow-wrap"), "The secondary lines of the split layout's details part must wrap anywhere");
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

    /// <summary>
    /// Read the declarations of every rule whose selector list contains the given selector as one of its entries
    /// </summary>
    /// <param name="selector">Selector to look up</param>
    /// <returns>Declaration values by name</returns>
    private static Dictionary<string, string> GetDeclarations(string selector)
    {
        return StylesheetReader.GetRules(StylesheetReader.ReadHostFile(StylesheetPath))
                               .Where(rule => StylesheetReader.SplitTopLevel(rule.Selector, ',').Any(entry => entry.Trim() == selector))
                               .SelectMany(rule => StylesheetReader.GetDeclarationList(rule.Body))
                               .GroupBy(declaration => declaration.Name)
                               .ToDictionary(group => group.Key, group => group.Last().Value);
    }

    #endregion // Helper methods
}