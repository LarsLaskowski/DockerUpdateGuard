using System.Globalization;
using System.Text.RegularExpressions;

using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="SparklinePathBuilder"/> and <see cref="SparklineFrame"/>
/// </summary>
[TestClass]
public partial class SparklinePathBuilderTests
{
    #region Constants

    /// <summary>
    /// Time limit of the coordinate pattern in milliseconds
    /// </summary>
    private const int RegexTimeoutMilliseconds = 5000;

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify the frame of a canvas spans the range of the given values
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void SparklinePathBuilderForValuesSpansRangeOfValues()
    {
        var frame = SparklineFrame.ForValues(100, 26, 2, [20d, 5d, 42d, 11d]);

        Assert.AreEqual(100d, frame.Width, "The frame must keep the canvas width");
        Assert.AreEqual(26d, frame.Height, "The frame must keep the canvas height");
        Assert.AreEqual(2d, frame.Padding, "The frame must keep the padding");
        Assert.AreEqual(5d, frame.Minimum, "The frame must start at the smallest value");
        Assert.AreEqual(42d, frame.Maximum, "The frame must end at the largest value");
    }

    /// <summary>
    /// Verify a single sparkline sample renders as a centered horizontal path over the full width
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void SparklinePathBuilderSingleValueDrawsMidHeightLine()
    {
        var path = SparklinePathBuilder.BuildLinePath([42d], SparklineFrame.ForValues(100, 26, 2, [42d]));

        Assert.AreEqual("M 0,13 L 100,13",
                        path,
                        "A single sparkline sample must render as a centered horizontal line");
    }

    /// <summary>
    /// Verify equal values render at mid-height instead of the bottom edge
    /// </summary>
    /// <param name="value">Repeated value</param>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow(7d)]
    public void SparklinePathBuilderEqualValuesDrawMidHeightLine(double value)
    {
        double[] values = [value, value, value];
        var path = SparklinePathBuilder.BuildLinePath(values, SparklineFrame.ForValues(100, 26, 2, values));
        var coordinates = ReadCoordinates(path);

        Assert.StartsWith("M 2,13", path, "An equal-values path must start at the left padding at mid-height");
        Assert.IsNotEmpty(coordinates, "The path must hold coordinates");
        Assert.IsTrue(coordinates.All(coordinate => Math.Abs(coordinate.Y - 13d) < 0.001d), $"Every point of the equal-values path must be at mid-height: {path}");
    }

    /// <summary>
    /// Verify a series of zeros draws its line on the bottom line (Height 26 minus Padding 2 is 24) and its area from that line along the bottom edge
    /// </summary>
    /// <param name="count">Number of zero samples</param>
    /// <param name="expectedAreaEnd">Expected end of the area path</param>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow(1, " L 100,26 L 0,26 Z")]
    [DataRow(3, " L 98,26 L 2,26 Z")]
    public void SparklinePathBuilderZeroValuesDrawBottomLine(int count, string expectedAreaEnd)
    {
        var values = Enumerable.Repeat(0d, count).ToArray();
        var frame = SparklineFrame.ForValues(100, 26, 2, values);

        var line = SparklinePathBuilder.BuildLinePath(values, frame);
        var area = SparklinePathBuilder.BuildAreaPath(values, frame);
        var coordinates = ReadCoordinates(line);

        Assert.IsNotEmpty(coordinates, "The path must hold coordinates");
        Assert.IsTrue(coordinates.All(coordinate => Math.Abs(coordinate.Y - 24d) < 0.001d), $"Every point of the zero path must be on the bottom line: {line}");
        Assert.StartsWith(line, area, "The area path must start with the line path");
        Assert.EndsWith(expectedAreaEnd, area, "The area path must close along the bottom edge");
    }

    /// <summary>
    /// Verify a single value on a frame with a non-zero range is drawn at its scaled height over the full width
    /// </summary>
    /// <param name="value">Single value</param>
    /// <param name="expectedY">Expected height of the line</param>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow(100d, 2d)]
    [DataRow(0d, 24d)]
    public void SparklinePathBuilderSingleValueOnFrameWithRangeDrawsAtScaledHeight(double value, double expectedY)
    {
        var frame = new SparklineFrame
                    {
                        Width = 100,
                        Height = 26,
                        Padding = 2,
                        Minimum = 0,
                        Maximum = 100,
                    };

        var path = SparklinePathBuilder.BuildLinePath([value], frame);

        Assert.AreEqual($"M 0,{expectedY} L 100,{expectedY}",
                        path,
                        "A single value on a frame with a range must be drawn at its scaled height over the full width");
    }

    /// <summary>
    /// Verify two series on one frame share its scale
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void SparklinePathBuilderUsesFrameScale()
    {
        var frame = new SparklineFrame
                    {
                        Width = 100,
                        Height = 26,
                        Padding = 2,
                        Minimum = 0,
                        Maximum = 100,
                    };

        // Points: x = 2 and 98, y = 2 + 22 * (1 - value / 100); control points move a sixth of the way: x 2 + 96 / 6 = 18 and 98 - 96 / 6 = 82
        var fullScale = SparklinePathBuilder.BuildLinePath([0d, 100d], frame);
        var halfScale = SparklinePathBuilder.BuildLinePath([0d, 50d], frame);
        var ownScale = SparklinePathBuilder.BuildLinePath([0d, 50d], SparklineFrame.ForValues(100, 26, 2, [0d, 50d]));

        Assert.AreEqual("M 2,24 C 18,20.33 82,5.67 98,2", fullScale, "The series that fills the frame must span the full height");
        Assert.AreEqual("M 2,24 C 18,22.17 82,14.83 98,13", halfScale, "A series of half the frame's maximum must end at mid-height");
        Assert.AreEqual("M 2,24 C 18,20.33 82,5.67 98,2", ownScale, "A frame of the series' own values must span the full height");
    }

    /// <summary>
    /// Verify the area path repeats the line and closes along the bottom edge
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void SparklinePathBuilderAreaPathClosesToBottom()
    {
        double[] values = [10d, 20d, 15d, 30d];
        var frame = SparklineFrame.ForValues(100, 26, 2, values);

        var line = SparklinePathBuilder.BuildLinePath(values, frame);
        var area = SparklinePathBuilder.BuildAreaPath(values, frame);

        Assert.StartsWith(line, area, "The area path must start with the line path");
        Assert.Contains("98,26", area, "The area path must drop from the last point to the bottom edge");
        Assert.EndsWith("Z", area, "The area path must be closed");
    }

    /// <summary>
    /// Verify empty value lists render no path
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void SparklinePathBuilderEmptyValuesReturnEmptyPath()
    {
        double[] values = [];
        var frame = SparklineFrame.ForValues(100, 26, 2, values);

        Assert.AreEqual(string.Empty, SparklinePathBuilder.BuildLinePath(values, frame), "An empty series must not render any line path data");
        Assert.AreEqual(string.Empty, SparklinePathBuilder.BuildAreaPath(values, frame), "An empty series must not render any area path data");
    }

    /// <summary>
    /// Verify multiple sparkline samples render as a smoothed cubic path
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void SparklinePathBuilderMultipleValuesUseCubicSegments()
    {
        double[] values = [10d, 20d, 15d, 30d];

        var path = SparklinePathBuilder.BuildLinePath(values, SparklineFrame.ForValues(100, 26, 2, values));

        Assert.IsFalse(string.IsNullOrWhiteSpace(path), "A sparkline with multiple samples must produce SVG path data");
        Assert.StartsWith("M 2,24 ", path, "A sparkline path must start with a move to the oldest sample at the left padding");
        Assert.Contains(" C ", path, "A sparkline with multiple samples must use cubic Bezier segments for smoothing");
        Assert.EndsWith(" 98,2", path, "The sparkline must end at the newest sample at the top right");
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Match a coordinate pair of path data
    /// </summary>
    /// <returns>Regular expression</returns>
    [GeneratedRegex(@"(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?)", RegexOptions.None, RegexTimeoutMilliseconds)]
    private static partial Regex CreateCoordinatePattern();

    /// <summary>
    /// Read every coordinate pair of path data
    /// </summary>
    /// <param name="path">Path data</param>
    /// <returns>Coordinates</returns>
    private static List<(double X, double Y)> ReadCoordinates(string path)
    {
        return [
                   .. CreateCoordinatePattern().Matches(path)
                                               .Select(match => (X: double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
                                                                 Y: double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture)))
               ];
    }

    #endregion // Static methods
}