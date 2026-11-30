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
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    /// <summary>
    /// Build the SVG path data of the filled area under the line through the values
    /// </summary>
    /// <param name="values">Values to draw</param>
    /// <param name="frame">Drawing frame</param>
    /// <returns>Path data</returns>
    internal static string BuildAreaPath(IReadOnlyList<double> values, SparklineFrame frame)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Static methods
}