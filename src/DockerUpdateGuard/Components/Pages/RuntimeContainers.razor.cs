using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Pages;

/// <summary>
/// Runtime containers page
/// </summary>
public sealed partial class RuntimeContainers : IDisposable
{
    #region Const fields

    /// <summary>
    /// Persistent-state key for the prerendered runtime-container list
    /// </summary>
    private const string RuntimeContainersStateKey = "RuntimeContainers.List";

    /// <summary>
    /// Sparkline width
    /// </summary>
    private const double SparklineWidth = 100d;

    /// <summary>
    /// Sparkline height
    /// </summary>
    private const double SparklineHeight = 26d;

    /// <summary>
    /// Sparkline padding
    /// </summary>
    private const double SparklinePadding = 2d;

    #endregion // Const fields

    #region Fields

    /// <summary>
    /// Persisting-state subscription used to hand the prerendered data to the interactive render
    /// </summary>
    private PersistingComponentStateSubscription _persistingSubscription;

    /// <summary>
    /// Runtime-container list
    /// </summary>
    private IReadOnlyList<RuntimeContainerListItemData>? _containers;

    /// <summary>
    /// Current error message
    /// </summary>
    private string? _errorMessage;

    /// <summary>
    /// Busy-state flag
    /// </summary>
    private bool _isBusy;

    /// <summary>
    /// Message of the last failed load, null when the last load completed
    /// </summary>
    private string? _loadErrorMessage;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Application view service
    /// </summary>
    [Inject]
    public IApplicationViewService ViewService { get; set; } = null!;

    /// <summary>
    /// Runtime-container scan orchestrator
    /// </summary>
    [Inject]
    public IRuntimeContainerScanOrchestrator RuntimeContainerScanOrchestrator { get; set; } = null!;

    /// <summary>
    /// Dashboard refresh state
    /// </summary>
    [Inject]
    public DashboardRefreshState DashboardRefreshState { get; set; } = null!;

    /// <summary>
    /// Persistent component state used to reuse the prerendered data on the interactive render
    /// </summary>
    [Inject]
    public PersistentComponentState PersistentState { get; set; } = null!;

    /// <summary>
    /// Logger
    /// </summary>
    [Inject]
    public ILogger<RuntimeContainers> Logger { get; set; } = null!;

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Format CPU usage
    /// </summary>
    /// <param name="usage">Resource usage</param>
    /// <returns>Formatted value</returns>
    private static string FormatCpu(ResourceUsagePointViewData? usage)
    {
        return usage is null ? "n/a" : ResourceUsageFormatter.FormatCpuPercent(usage.CpuPercent);
    }

    /// <summary>
    /// Format memory usage
    /// </summary>
    /// <param name="usage">Resource usage</param>
    /// <returns>Formatted value</returns>
    private static string FormatMemory(ResourceUsagePointViewData? usage)
    {
        return usage is null ? "n/a" : ResourceUsageFormatter.FormatMemory(usage.MemoryUsageBytes, usage.MemoryLimitBytes);
    }

    /// <summary>
    /// Format network usage
    /// </summary>
    /// <param name="usage">Resource usage</param>
    /// <returns>Formatted value</returns>
    private static string FormatNetwork(ResourceUsagePointViewData? usage)
    {
        return usage is null
                   ? "n/a"
                   : $"{ResourceUsageFormatter.FormatBytesPerSecond(usage.NetworkRxBytesPerSecond)} ↓ / {ResourceUsageFormatter.FormatBytesPerSecond(usage.NetworkTxBytesPerSecond)} ↑";
    }

    /// <summary>
    /// Determine whether the runtime container has enough resource history for a sparkline
    /// </summary>
    /// <param name="container">Runtime container list item</param>
    /// <returns>True when a sparkline can be shown</returns>
    private static bool HasResourceHistory(RuntimeContainerListItemData container)
    {
        ArgumentNullException.ThrowIfNull(container);

        return container.ResourceUsageHistory.Count > 1;
    }

    /// <summary>
    /// Build CPU sparkline path
    /// </summary>
    /// <param name="container">Runtime container list item</param>
    /// <returns>SVG path data</returns>
    private static string GetCpuSparklinePath(RuntimeContainerListItemData container)
    {
        ArgumentNullException.ThrowIfNull(container);

        return BuildSeriesPath(GetChronologicalHistory(container.ResourceUsageHistory).Select(point => (double)point.CpuPercent));
    }

    /// <summary>
    /// Build memory sparkline path
    /// </summary>
    /// <param name="container">Runtime container list item</param>
    /// <returns>SVG path data</returns>
    private static string GetMemorySparklinePath(RuntimeContainerListItemData container)
    {
        ArgumentNullException.ThrowIfNull(container);

        return BuildSeriesPath(GetChronologicalHistory(container.ResourceUsageHistory).Select(point => (double)point.MemoryUsageBytes));
    }

    /// <summary>
    /// Build network receive sparkline path
    /// </summary>
    /// <param name="container">Runtime container list item</param>
    /// <returns>SVG path data</returns>
    private static string GetNetworkReceiveSparklinePath(RuntimeContainerListItemData container)
    {
        ArgumentNullException.ThrowIfNull(container);

        return BuildSeriesPath(GetChronologicalHistory(container.ResourceUsageHistory).Select(point => (double)point.NetworkRxBytesPerSecond));
    }

    /// <summary>
    /// Build network transmit sparkline path
    /// </summary>
    /// <param name="container">Runtime container list item</param>
    /// <returns>SVG path data</returns>
    private static string GetNetworkTransmitSparklinePath(RuntimeContainerListItemData container)
    {
        ArgumentNullException.ThrowIfNull(container);

        return BuildSeriesPath(GetChronologicalHistory(container.ResourceUsageHistory).Select(point => (double)point.NetworkTxBytesPerSecond));
    }

    /// <summary>
    /// Build the sparkline path of a series scaled to its own values
    /// </summary>
    /// <param name="series">Series values</param>
    /// <returns>SVG path data</returns>
    private static string BuildSeriesPath(IEnumerable<double> series)
    {
        var values = series.ToArray();

        return SparklinePathBuilder.BuildLinePath(values, SparklineFrame.ForValues(SparklineWidth, SparklineHeight, SparklinePadding, values));
    }

    /// <summary>
    /// Order resource history from oldest to newest
    /// </summary>
    /// <param name="history">Resource history</param>
    /// <returns>Chronological history</returns>
    private static List<ResourceUsagePointViewData> GetChronologicalHistory(IReadOnlyList<ResourceUsagePointViewData> history)
    {
        ArgumentNullException.ThrowIfNull(history);

        return [.. history.OrderBy(point => point.RecordedAtUtc)];
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Load the current runtime-container list
    /// </summary>
    /// <returns>Task</returns>
    private async Task LoadAsync()
    {
        var containers = await ViewService.GetRuntimeContainersAsync()
                                          .ConfigureAwait(false);

        await InvokeAsync(() =>
                          {
                              _containers = containers;

                              StateHasChanged();
                          }).ConfigureAwait(false);
    }

    /// <summary>
    /// Persist the current runtime-container list so the interactive render can reuse the prerendered data
    /// </summary>
    /// <returns>Task</returns>
    private Task PersistContainers()
    {
        if (_containers is not null)
        {
            PersistentState.PersistAsJson(RuntimeContainersStateKey, _containers);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Trigger a manual update check for the currently used runtime images
    /// </summary>
    /// <returns>Task</returns>
    private async Task TriggerScanAsync()
    {
        await InvokeAsync(() =>
                          {
                              _isBusy = true;
                              _errorMessage = null;
                          }).ConfigureAwait(false);

        try
        {
            await RuntimeContainerScanOrchestrator.ScanAllAsync(ScanTriggerSource.Manual)
                                                  .ConfigureAwait(false);

            DashboardRefreshState.NotifyChanged();

            await LoadAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Logger.UserActionFailed("UpdateCheck", exception);

            await InvokeAsync(() => _errorMessage = $"Update check failed: {FailureReason.FromException(exception, null, CancellationToken.None)}").ConfigureAwait(false);
        }
        finally
        {
            await InvokeAsync(() => _isBusy = false).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Refresh the container list and dashboard-derived widgets after a manual vulnerability rescan
    /// </summary>
    /// <returns>Task</returns>
    private async Task HandleRescannedAsync()
    {
        DashboardRefreshState.NotifyChanged();

        await LoadAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Load the page data and keep the message of a failed load
    /// </summary>
    /// <returns>Task</returns>
    private async Task LoadOrReportAsync()
    {
        var loadErrorMessage = await PageLoader.LoadAsync(LoadAsync, Logger, "LoadRuntimeContainers", "Loading the containers failed").ConfigureAwait(false);

        await InvokeAsync(() => _loadErrorMessage = loadErrorMessage).ConfigureAwait(false);
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        _persistingSubscription = PersistentState.RegisterOnPersisting(PersistContainers);

        if (PersistentState.TryTakeFromJson<IReadOnlyList<RuntimeContainerListItemData>>(RuntimeContainersStateKey, out var restoredContainers)
            && restoredContainers is not null)
        {
            _containers = restoredContainers;

            return;
        }

        await LoadOrReportAsync().ConfigureAwait(false);
    }

    #endregion // ComponentBase

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _persistingSubscription.Dispose();
    }

    #endregion // IDisposable
}