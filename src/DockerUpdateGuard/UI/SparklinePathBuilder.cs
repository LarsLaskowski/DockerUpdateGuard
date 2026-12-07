using System.Globalization;
using System.Text;

namespace DockerUpdateGuard.UI;

/// <summary>
/// Builds the SVG path data of sparklines
/// </summary>
internal static class SparklinePathBuilder
{
    #region Static methods

    /// <summary>
    /// Build the SVG path data of the line through the values
    /// </summary>
    /// <param name="values">Values to draw</param>
    /// <param name="frame">Drawing frame</param>
    /// <returns>Path data</returns>
    internal static string BuildLinePath(IReadOnlyList<double> values, SparklineFrame frame)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(frame);

        if (values.Count == 0)
        {
            return string.Empty;
        }

        if (values.Count == 1)
        {
            var singleY = FormatCoordinate(GetY(values[0], frame));

            return $"M 0,{singleY} L {FormatCoordinate(frame.Width)},{singleY}";
        }

        var usableWidth = frame.Width - (frame.Padding * 2d);
        var points = values.Select((value, index) => (X: frame.Padding + (usableWidth * index / (values.Count - 1d)), Y: GetY(value, frame)))
                           .ToArray();
        var pathBuilder = new StringBuilder();

        pathBuilder.Append("M ");
        pathBuilder.Append(FormatCoordinate(points[0].X));
        pathBuilder.Append(',');
        pathBuilder.Append(FormatCoordinate(points[0].Y));

        for (var index = 0; index < points.Length - 1; index++)
        {
            var previousPoint = index > 0 ? points[index - 1] : points[index];
            var currentPoint = points[index];
            var nextPoint = points[index + 1];
            var followingPoint = index + 2 < points.Length ? points[index + 2] : nextPoint;
            var firstControlPoint = (X: currentPoint.X + ((nextPoint.X - previousPoint.X) / 6d),
                                     Y: currentPoint.Y + ((nextPoint.Y - previousPoint.Y) / 6d));
            var secondControlPoint = (X: nextPoint.X - ((followingPoint.X - currentPoint.X) / 6d),
                                      Y: nextPoint.Y - ((followingPoint.Y - currentPoint.Y) / 6d));

            pathBuilder.Append(" C ");
            pathBuilder.Append(FormatCoordinate(firstControlPoint.X));
            pathBuilder.Append(',');
            pathBuilder.Append(FormatCoordinate(firstControlPoint.Y));
            pathBuilder.Append(' ');
            pathBuilder.Append(FormatCoordinate(secondControlPoint.X));
            pathBuilder.Append(',');
            pathBuilder.Append(FormatCoordinate(secondControlPoint.Y));
            pathBuilder.Append(' ');
            pathBuilder.Append(FormatCoordinate(nextPoint.X));
            pathBuilder.Append(',');
            pathBuilder.Append(FormatCoordinate(nextPoint.Y));
        }

        return pathBuilder.ToString();
    }

    /// <summary>
    /// Build the SVG path data of the filled area under the line through the values
    /// </summary>
    /// <param name="values">Values to draw</param>
    /// <param name="frame">Drawing frame</param>
    /// <returns>Path data</returns>
    internal static string BuildAreaPath(IReadOnlyList<double> values, SparklineFrame frame)
    {
        var linePath = BuildLinePath(values, frame);

        if (linePath.Length == 0)
        {
            return linePath;
        }

        var firstX = values.Count == 1 ? 0d : frame.Padding;
        var lastX = values.Count == 1 ? frame.Width : frame.Width - frame.Padding;
        var bottom = FormatCoordinate(frame.Height);

        return $"{linePath} L {FormatCoordinate(lastX)},{bottom} L {FormatCoordinate(firstX)},{bottom} Z";
    }

    /// <summary>
    /// Get the vertical position of a value; when the frame has no range, on the bottom line if its values are all zero and at mid-height otherwise
    /// </summary>
    /// <param name="value">Value</param>
    /// <param name="frame">Drawing frame</param>
    /// <returns>Vertical position</returns>
    private static double GetY(double value, SparklineFrame frame)
    {
        var range = frame.Maximum - frame.Minimum;

        if (range <= 0d)
        {
            if (frame.Maximum <= 0d)
            {
                return frame.Height - frame.Padding;
            }

            return frame.Height / 2d;
        }

        var usableHeight = frame.Height - (frame.Padding * 2d);

        return frame.Padding + (usableHeight * (1d - ((value - frame.Minimum) / range)));
    }

    /// <summary>
    /// Format an SVG coordinate using invariant culture
    /// </summary>
    /// <param name="value">Coordinate value</param>
    /// <returns>Formatted coordinate</returns>
    private static string FormatCoordinate(double value)
    {
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    #endregion // Static methods
}