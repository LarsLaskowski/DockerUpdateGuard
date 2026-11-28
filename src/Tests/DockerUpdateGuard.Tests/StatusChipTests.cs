using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="StatusChip"/>
/// </summary>
[TestClass]
public class StatusChipTests
{
    #region Methods

    /// <summary>
    /// Verify the chip renders its text with exactly the class of its tone
    /// </summary>
    /// <param name="tone">Tone</param>
    /// <param name="expectedClass">Expected class attribute</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow(StatusTone.Neutral, "dug-chip dug-chip--neutral")]
    [DataRow(StatusTone.Info, "dug-chip dug-chip--info")]
    [DataRow(StatusTone.Success, "dug-chip dug-chip--success")]
    [DataRow(StatusTone.Warning, "dug-chip dug-chip--warning")]
    [DataRow(StatusTone.Danger, "dug-chip dug-chip--danger")]
    [DataRow(StatusTone.Critical, "dug-chip dug-chip--critical")]
    [DataRow(StatusTone.High, "dug-chip dug-chip--high")]
    [DataRow(StatusTone.Medium, "dug-chip dug-chip--medium")]
    [DataRow(StatusTone.Low, "dug-chip dug-chip--low")]
    public async Task StatusChipToneRendersToneClassAndText(StatusTone tone, string expectedClass)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<StatusChip>(parameters => parameters.Add(chip => chip.Text, "Some text")
                                                                                   .Add(chip => chip.Tone, tone));
            var chip = component.Find("span");

            Assert.AreEqual(expectedClass, chip.GetAttribute("class"), $"The chip of tone {tone} must carry exactly its tone class");
            Assert.AreEqual("Some text", chip.TextContent, "The chip must show its text");
        }
    }

    /// <summary>
    /// Verify markup characters in the text are shown as text
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task StatusChipMarkupTextIsEncoded()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            const string text = "<b id=\"injected\">bold</b> & more";

            var component = testContext.Render<StatusChip>(parameters => parameters.Add(chip => chip.Text, text)
                                                                                   .Add(chip => chip.Tone, StatusTone.Info));

            Assert.IsEmpty(component.FindAll("b"), "Markup in the text must not become an element");
            Assert.AreEqual(text, component.Find("span").TextContent, "The text must be shown literally");
        }
    }

    #endregion // Methods
}