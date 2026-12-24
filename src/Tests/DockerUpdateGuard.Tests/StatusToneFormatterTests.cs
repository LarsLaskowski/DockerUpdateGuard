using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="StatusToneFormatter"/>
/// </summary>
[TestClass]
public class StatusToneFormatterTests
{
    #region Methods

    /// <summary>
    /// Verify every status value of the mapping table maps to its tone, in any letter case
    /// </summary>
    /// <param name="status">Status text</param>
    /// <param name="expectedTone">Expected tone</param>
    [TestMethod]
    [TestCategory("AC1")]
    [TestCategory("AC11")]
    [DataRow("Succeeded", StatusTone.Success)]
    [DataRow("Partial", StatusTone.Warning)]
    [DataRow("Failed", StatusTone.Danger)]
    [DataRow("Running", StatusTone.Info)]
    [DataRow("Pending", StatusTone.Neutral)]
    [DataRow("NotSet", StatusTone.Neutral)]
    [DataRow("NotScanned", StatusTone.Neutral)]
    [DataRow("Update available", StatusTone.Warning)]
    [DataRow("Up to date", StatusTone.Success)]
    [DataRow("Manual review required", StatusTone.Info)]
    [DataRow("No tag data", StatusTone.Neutral)]
    [DataRow("Not evaluated", StatusTone.Neutral)]
    [DataRow("Unsupported", StatusTone.Neutral)]
    [DataRow("No findings", StatusTone.Success)]
    [DataRow("Not scanned", StatusTone.Neutral)]
    [DataRow("Not configured", StatusTone.Neutral)]
    [DataRow("Unavailable", StatusTone.Neutral)]
    [DataRow("Paused", StatusTone.Warning)]
    [DataRow("Restarting", StatusTone.Warning)]
    [DataRow("Exited", StatusTone.Neutral)]
    [DataRow("Dead", StatusTone.Neutral)]
    [DataRow("Requested", StatusTone.Warning)]
    public void StatusToneFormatterGetStatusToneKnownValueReturnsTone(string status, StatusTone expectedTone)
    {
        var exact = StatusToneFormatter.GetStatusTone(status);
        var upper = StatusToneFormatter.GetStatusTone(status.ToUpperInvariant());
        var lower = StatusToneFormatter.GetStatusTone(status.ToLowerInvariant());

        Assert.AreEqual(expectedTone, exact, $"Status '{status}' must map to {expectedTone}");
        Assert.AreEqual(expectedTone, upper, $"Upper-case status '{status}' must map to {expectedTone}");
        Assert.AreEqual(expectedTone, lower, $"Lower-case status '{status}' must map to {expectedTone}");
    }

    /// <summary>
    /// Verify the status texts of observed images map to the tone of their chip
    /// </summary>
    /// <param name="status">Status text</param>
    /// <param name="expectedTone">Expected tone</param>
    [TestMethod]
    [TestCategory("AC12")]
    [DataRow("Enabled", StatusTone.Success)]
    [DataRow("Disabled", StatusTone.Neutral)]
    [DataRow("Missing from account", StatusTone.Warning)]
    public void StatusToneFormatterGetStatusToneObservedImageStateReturnsTone(string status, StatusTone expectedTone)
    {
        var tone = StatusToneFormatter.GetStatusTone(status);

        Assert.AreEqual(expectedTone, tone, $"Status '{status}' must map to {expectedTone}");
    }

    /// <summary>
    /// Verify status values in mixed letter case map to their tone
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void StatusToneFormatterGetStatusToneMixedCaseValueReturnsTone()
    {
        Assert.AreEqual(StatusTone.Danger, StatusToneFormatter.GetStatusTone("fAiLeD"), "Mixed-case 'Failed' must be Danger");
        Assert.AreEqual(StatusTone.Warning, StatusToneFormatter.GetStatusTone("uPdAtE aVaIlAbLe"), "Mixed-case 'Update available' must be Warning");
        Assert.AreEqual(StatusTone.Info, StatusToneFormatter.GetStatusTone("rUnNiNg"), "Mixed-case 'Running' must be Info");
    }

    /// <summary>
    /// Verify unknown, empty and missing values map to the neutral tone
    /// </summary>
    /// <param name="status">Status text</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow(null)]
    [DataRow("")]
    [DataRow(" ")]
    [DataRow("NotSet")]
    [DataRow("Completed")]
    public void StatusToneFormatterGetStatusToneUnknownOrEmptyValueReturnsNeutral(string? status)
    {
        var tone = StatusToneFormatter.GetStatusTone(status);

        Assert.AreEqual(StatusTone.Neutral, tone, $"Status '{status}' must map to Neutral");
    }

    /// <summary>
    /// Verify the four known severities map to the same severity tone, in any letter case
    /// </summary>
    /// <param name="severity">Severity text</param>
    /// <param name="expectedTone">Expected tone</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("Critical", StatusTone.Critical)]
    [DataRow("High", StatusTone.High)]
    [DataRow("Medium", StatusTone.Medium)]
    [DataRow("Low", StatusTone.Low)]
    public void StatusToneFormatterGetSeverityToneKnownSeverityReturnsSameSeverity(string severity, StatusTone expectedTone)
    {
        var exact = StatusToneFormatter.GetSeverityTone(severity);
        var upper = StatusToneFormatter.GetSeverityTone(severity.ToUpperInvariant());
        var lower = StatusToneFormatter.GetSeverityTone(severity.ToLowerInvariant());

        Assert.AreEqual(expectedTone, exact, $"Severity '{severity}' must map to {expectedTone}");
        Assert.AreEqual(expectedTone, upper, $"Upper-case severity '{severity}' must map to {expectedTone}");
        Assert.AreEqual(expectedTone, lower, $"Lower-case severity '{severity}' must map to {expectedTone}");
    }

    /// <summary>
    /// Verify every other severity value maps to the low tone
    /// </summary>
    /// <param name="severity">Severity text</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("Unknown")]
    [DataRow("Negligible")]
    public void StatusToneFormatterGetSeverityToneOtherValueReturnsLow(string? severity)
    {
        var tone = StatusToneFormatter.GetSeverityTone(severity);

        Assert.AreEqual(StatusTone.Low, tone, $"Severity '{severity}' must map to Low");
    }

    /// <summary>
    /// Verify detected findings take the tone of the highest severity with a count above zero
    /// </summary>
    /// <param name="critical">Critical count</param>
    /// <param name="high">High count</param>
    /// <param name="medium">Medium count</param>
    /// <param name="low">Low count</param>
    /// <param name="other">Other count</param>
    /// <param name="expectedTone">Expected tone</param>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow(1, 0, 0, 0, 0, StatusTone.Critical)]
    [DataRow(2, 9, 14, 6, 3, StatusTone.Critical)]
    [DataRow(0, 1, 0, 0, 0, StatusTone.High)]
    [DataRow(0, 3, 5, 7, 0, StatusTone.High)]
    [DataRow(0, 0, 1, 0, 0, StatusTone.Medium)]
    [DataRow(0, 0, 4, 2, 1, StatusTone.Medium)]
    [DataRow(0, 0, 0, 1, 0, StatusTone.Low)]
    [DataRow(0, 0, 0, 5, 2, StatusTone.Low)]
    public void StatusToneFormatterGetStatusToneFindingsDetectedReturnsHighestSeverity(int critical, int high, int medium, int low, int other, StatusTone expectedTone)
    {
        var summary = CreateSummary(critical, high, medium, low, other);

        var exact = StatusToneFormatter.GetStatusTone("Findings detected", summary);
        var mixed = StatusToneFormatter.GetStatusTone("fINDINGS dETECTED", summary);

        Assert.AreEqual(expectedTone, exact, $"Findings detected with {critical}/{high}/{medium}/{low}/{other} must map to {expectedTone}");
        Assert.AreEqual(expectedTone, mixed, $"Mixed-case findings detected with {critical}/{high}/{medium}/{low}/{other} must map to {expectedTone}");
    }

    /// <summary>
    /// Verify detected findings without a counted known severity map to the low tone
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void StatusToneFormatterGetStatusToneFindingsDetectedWithoutKnownSeverityReturnsLow()
    {
        var otherOnly = StatusToneFormatter.GetStatusTone("Findings detected", CreateSummary(0, 0, 0, 0, 4));
        var empty = StatusToneFormatter.GetStatusTone("Findings detected", CreateSummary(0, 0, 0, 0, 0));
        var missing = StatusToneFormatter.GetStatusTone("Findings detected", null);
        var oneArgument = StatusToneFormatter.GetStatusTone("Findings detected");

        Assert.AreEqual(StatusTone.Low, otherOnly, "A summary with only other severities must map to Low");
        Assert.AreEqual(StatusTone.Low, empty, "An empty summary must map to Low");
        Assert.AreEqual(StatusTone.Low, missing, "A missing summary must map to Low");
        Assert.AreEqual(StatusTone.Low, oneArgument, "The one-argument overload must map to Low");
    }

    /// <summary>
    /// Verify any other status ignores the severity summary
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void StatusToneFormatterGetStatusToneOtherStatusIgnoresSummary()
    {
        var summary = CreateSummary(3, 2, 1, 0, 0);

        var failed = StatusToneFormatter.GetStatusTone("Failed", summary);
        var noFindings = StatusToneFormatter.GetStatusTone("No findings", summary);

        Assert.AreEqual(StatusTone.Danger, failed, "Failed must stay Danger whatever the summary holds");
        Assert.AreEqual(StatusTone.Success, noFindings, "No findings must stay Success whatever the summary holds");
    }

    /// <summary>
    /// Verify every tone maps to its lowercase CSS name
    /// </summary>
    /// <param name="tone">Tone</param>
    /// <param name="expectedName">Expected CSS name</param>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow(StatusTone.Neutral, "neutral")]
    [DataRow(StatusTone.Info, "info")]
    [DataRow(StatusTone.Success, "success")]
    [DataRow(StatusTone.Warning, "warning")]
    [DataRow(StatusTone.Danger, "danger")]
    [DataRow(StatusTone.Critical, "critical")]
    [DataRow(StatusTone.High, "high")]
    [DataRow(StatusTone.Medium, "medium")]
    [DataRow(StatusTone.Low, "low")]
    public void StatusToneFormatterGetCssNameKnownToneReturnsLowercaseName(StatusTone tone, string expectedName)
    {
        var name = StatusToneFormatter.GetCssName(tone);

        Assert.AreEqual(expectedName, name, $"Tone {tone} must map to '{expectedName}'");
    }

    /// <summary>
    /// Verify an undefined tone value maps to the neutral CSS name
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void StatusToneFormatterGetCssNameUndefinedToneReturnsNeutral()
    {
        var name = StatusToneFormatter.GetCssName((StatusTone)999);

        Assert.AreEqual("neutral", name, "An undefined tone must map to 'neutral'");
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Create a severity summary
    /// </summary>
    /// <param name="critical">Critical count</param>
    /// <param name="high">High count</param>
    /// <param name="medium">Medium count</param>
    /// <param name="low">Low count</param>
    /// <param name="other">Other count</param>
    /// <returns>Summary</returns>
    private static VulnerabilitySeveritySummaryViewData CreateSummary(int critical, int high, int medium, int low, int other)
    {
        return new VulnerabilitySeveritySummaryViewData
               {
                   CriticalCount = critical,
                   HighCount = high,
                   MediumCount = medium,
                   LowCount = low,
                   OtherCount = other,
               };
    }

    #endregion // Static methods
}