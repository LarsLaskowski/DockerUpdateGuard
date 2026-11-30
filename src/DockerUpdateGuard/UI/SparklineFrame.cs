namespace DockerUpdateGuard.UI;

/// <summary>
/// Drawing frame of a sparkline: the canvas size, its padding and the value range mapped onto it
/// </summary>
internal sealed class SparklineFrame
{
    #region Properties

    /// <summary>
    /// Canvas width
    /// </summary>
    public double Width { get; init; }

    /// <summary>
    /// Canvas height
    /// </summary>
    public double Height { get; init; }

    /// <summary>
    /// Padding between the canvas edge and the drawn line
    /// </summary>
    public double Padding { get; init; }

    /// <summary>
    /// Smallest value of the range
    /// </summary>
    public double Minimum { get; init; }

    /// <summary>
    /// Largest value of the range
    /// </summary>
    public double Maximum { get; init; }

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Create the frame of a canvas whose value range spans the given values
    /// </summary>
    /// <param name="width">Canvas width</param>
    /// <param name="height">Canvas height</param>
    /// <param name="padding">Padding between the canvas edge and the drawn line</param>
    /// <param name="values">Values the range has to span</param>
    /// <returns>Frame</returns>
    internal static SparklineFrame ForValues(double width, double height, double padding, IEnumerable<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        var valueArray = values.ToArray();

        return new SparklineFrame
               {
                   Width = width,
                   Height = height,
                   Padding = padding,
                   Minimum = valueArray.Length > 0 ? valueArray.Min() : 0d,
                   Maximum = valueArray.Length > 0 ? valueArray.Max() : 0d,
               };
    }

    #endregion // Static methods
}