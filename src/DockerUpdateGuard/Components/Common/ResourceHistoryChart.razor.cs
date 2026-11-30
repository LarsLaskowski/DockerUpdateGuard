using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Chart of the resource usage history of a container
/// </summary>
public partial class ResourceHistoryChart
{
    #region Constants

    /// <summary>
    /// Width of the chart canvas
    /// </summary>
    private const double ChartWidth = 100d;

    /// <summary>
    /// Height of the chart canvas
    /// </summary>
    private const double ChartHeight = 72d;

    /// <summary>
    /// Padding between the canvas edge and the lines
    /// </summary>
    private const double ChartPadding = 2d;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Whether the chart has anything to draw
    /// </summary>
    private bool _hasChart;

    /// <summary>
    /// Accessible name of the chart
    /// </summary>
    private string _label = string.Empty;

    /// <summary>
    /// Path data of the filled area, empty for a chart without area
    /// </summary>
    private string _areaPath = string.Empty;

    /// <summary>
    /// Path data of the main line
    /// </summary>
    private string _linePath = string.Empty;

    /// <summary>
    /// Path data of the second line, empty for a chart with one line
    /// </summary>
    private string _secondLinePath = string.Empty;

    /// <summary>
    /// CSS class of the area
    /// </summary>
    private string _areaCssClass = string.Empty;

    /// <summary>
    /// CSS class of the main line
    /// </summary>
    private string _lineCssClass = string.Empty;

    /// <summary>
    /// Text of the range line
    /// </summary>
    private string _rangeText = string.Empty;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Resource usage history to chart
    /// </summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<ResourceUsagePointViewData> History { get; set; } = [];

    /// <summary>
    /// Kind of resource history to chart
    /// </summary>
    [Parameter]
    public ResourceHistoryChartKind Kind { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Build the chart of a CPU or memory history: an area and a line
    /// </summary>
    /// <param name="samples">Samples, oldest first</param>
    private void BuildAreaChart(List<ResourceUsagePointViewData> samples)
    {
        var isCpu = Kind == ResourceHistoryChartKind.Cpu;
        var values = samples.Select(point => isCpu ? (double)point.CpuPercent : point.MemoryUsageBytes)
                            .ToArray();
        var frame = SparklineFrame.ForValues(ChartWidth, ChartHeight, ChartPadding, values);
        var cssSuffix = isCpu ? "cpu" : "memory";

        _label = isCpu ? "CPU history, last 24 hours" : "Memory history, last 24 hours";
        _areaPath = SparklinePathBuilder.BuildAreaPath(values, frame);
        _linePath = SparklinePathBuilder.BuildLinePath(values, frame);
        _areaCssClass = $"dug-history-chart__area dug-history-chart__area--{cssSuffix}";
        _lineCssClass = $"dug-history-chart__line dug-history-chart__line--{cssSuffix}";
        _rangeText = isCpu
                         ? $"Min {ResourceUsageFormatter.FormatCpuPercent(samples.Min(point => point.CpuPercent))} · max {ResourceUsageFormatter.FormatCpuPercent(samples.Max(point => point.CpuPercent))}"
                         : $"Min {ResourceUsageFormatter.FormatBytes(samples.Min(point => point.MemoryUsageBytes))} · max {ResourceUsageFormatter.FormatBytes(samples.Max(point => point.MemoryUsageBytes))}";
    }

    /// <summary>
    /// Build the chart of a network history: received and sent traffic as two lines on one scale
    /// </summary>
    /// <param name="samples">Samples, oldest first</param>
    private void BuildNetworkChart(List<ResourceUsagePointViewData> samples)
    {
        var received = samples.Select(point => (double)point.NetworkRxBytesPerSecond)
                              .ToArray();
        var sent = samples.Select(point => (double)point.NetworkTxBytesPerSecond)
                          .ToArray();
        var frame = SparklineFrame.ForValues(ChartWidth, ChartHeight, ChartPadding, received.Concat(sent));

        _label = "Network history, last 24 hours";
        _linePath = SparklinePathBuilder.BuildLinePath(received, frame);
        _secondLinePath = SparklinePathBuilder.BuildLinePath(sent, frame);
        _lineCssClass = "dug-history-chart__line dug-history-chart__line--network-rx";
        _rangeText = $"Max {ResourceUsageFormatter.FormatBytesPerSecond(samples.Max(point => point.NetworkRxBytesPerSecond))} ↓ / {ResourceUsageFormatter.FormatBytesPerSecond(samples.Max(point => point.NetworkTxBytesPerSecond))} ↑";
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        var samples = (History ?? []).OrderBy(point => point.RecordedAtUtc)
                                     .ToList();

        _hasChart = samples.Count > 0 && Kind != ResourceHistoryChartKind.NotSet;
        _areaPath = string.Empty;
        _secondLinePath = string.Empty;

        if (_hasChart == false)
        {
            return;
        }

        if (Kind == ResourceHistoryChartKind.Network)
        {
            BuildNetworkChart(samples);
        }
        else
        {
            BuildAreaChart(samples);
        }
    }

    #endregion // ComponentBase
}