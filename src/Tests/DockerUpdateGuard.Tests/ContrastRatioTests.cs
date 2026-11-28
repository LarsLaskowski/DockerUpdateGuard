using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="ContrastRatio"/>
/// </summary>
[TestClass]
public class ContrastRatioTests
{
    #region Methods

    /// <summary>
    /// Verify black on white is the maximum ratio of 21
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void ContrastRatioCalculateBlackOnWhiteReturnsTwentyOne()
    {
        var ratio = ContrastRatio.Calculate("#000000", "#FFFFFF");

        Assert.AreEqual(21d, ratio, 0.001, "Black on white must be the maximum contrast of 21:1");
    }

    /// <summary>
    /// Verify the same color on itself is the minimum ratio of 1
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void ContrastRatioCalculateSameColorReturnsOne()
    {
        var ratio = ContrastRatio.Calculate("#2563EB", "#2563EB");

        Assert.AreEqual(1d, ratio, 0.001, "A color on itself must have the minimum contrast of 1:1");
    }

    /// <summary>
    /// Verify the order of the colors and the letter case do not change the ratio
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void ContrastRatioCalculateIgnoresColorOrderAndLetterCase()
    {
        var whiteOnBlue = ContrastRatio.Calculate("#FFFFFF", "#2563EB");
        var blueOnWhite = ContrastRatio.Calculate("#2563eb", "#ffffff");

        Assert.AreEqual(whiteOnBlue, blueOnWhite, 0.0001, "The ratio must not depend on the order or the letter case");
    }

    /// <summary>
    /// Verify a known pair: white on the light primary color is 5.17:1 (hand calculation of the plan)
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void ContrastRatioCalculateWhiteOnLightPrimaryReturnsKnownValue()
    {
        var ratio = ContrastRatio.Calculate("#FFFFFF", "#2563EB");

        Assert.AreEqual(5.17d, ratio, 0.01, "White on #2563EB must be 5.17:1");
    }

    /// <summary>
    /// Verify a color that is not written as #RRGGBB is refused
    /// </summary>
    /// <param name="color">Malformed color</param>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow("FFFFFF")]
    [DataRow("#FFF")]
    [DataRow("#GGGGGG")]
    [DataRow("")]
    public void ContrastRatioCalculateMalformedColorThrowsArgumentException(string color)
    {
        Assert.Throws<ArgumentException>(() => ContrastRatio.Calculate(color, "#FFFFFF"),
                                         $"The color '{color}' must be refused");
    }

    #endregion // Methods
}