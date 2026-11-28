using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="ScanStatusIndicator"/>
/// </summary>
[TestClass]
public class ScanStatusIndicatorTests
{
    #region Methods

    /// <summary>
    /// Verify the indicator renders a hidden dot, the status text and the class of the status tone
    /// </summary>
    /// <param name="status">Scan status text</param>
    /// <param name="expectedClass">Expected class attribute of the indicator</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("Succeeded", "dug-status dug-status--success")]
    [DataRow("Partial", "dug-status dug-status--warning")]
    [DataRow("Failed", "dug-status dug-status--danger")]
    [DataRow("Running", "dug-status dug-status--info")]
    [DataRow("Pending", "dug-status dug-status--neutral")]
    [DataRow("NotScanned", "dug-status dug-status--neutral")]
    [DataRow("Something else", "dug-status dug-status--neutral")]
    public async Task ScanStatusIndicatorStatusRendersDotAndText(string status, string expectedClass)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<ScanStatusIndicator>(parameters => parameters.Add(indicator => indicator.Status, status));
            var root = component.Find(".dug-status");
            var dot = component.Find(".dug-status__dot");
            var text = component.Find(".dug-status__text");

            Assert.AreEqual(expectedClass, root.GetAttribute("class"), $"Status '{status}' must carry its tone class");
            Assert.AreEqual("true", dot.GetAttribute("aria-hidden"), "The dot must be hidden from assistive technology");
            Assert.AreEqual(status, text.TextContent, "The indicator must show the status text");
        }
    }

    #endregion // Methods
}