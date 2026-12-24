using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Shared view of the my image and observed image detail pages
/// </summary>
public sealed partial class ImageDetailView : IDisposable
{
    #region Fields

    /// <summary>
    /// Indicates whether a state action runs
    /// </summary>
    private bool _isBusy;

    /// <summary>
    /// Indicates whether the view was disposed
    /// </summary>
    private bool _isDisposed;

    /// <summary>
    /// Current error message of a state action
    /// </summary>
    private string? _errorMessage;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Image detail to render
    /// </summary>
    [Parameter]
    public ObservedImageDetailViewData Detail { get; set; } = new();

    /// <summary>
    /// Kind of the page that hosts the view
    /// </summary>
    [Parameter]
    public ImageDetailPageKind PageKind { get; set; }

    /// <summary>
    /// Route key of the displayed image, which resets the rescan control on a route change
    /// </summary>
    [Parameter]
    public string RouteKey { get; set; } = string.Empty;

    /// <summary>
    /// Raised after a manual rescan completed
    /// </summary>
    [Parameter]
    public EventCallback OnRescanned { get; set; }

    /// <summary>
    /// Navigation manager
    /// </summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = null!;

    /// <summary>
    /// Logger
    /// </summary>
    [Inject]
    public ILogger<ImageDetailView> Logger { get; set; } = null!;

    /// <summary>
    /// Callback of the rescan control, which has no receiver so that the control may raise it from any thread
    /// </summary>
    private EventCallback RescannedCallback => new(null, (Func<Task>)ForwardRescannedAsync);

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Forward the completed rescan to the page on the dispatcher of the view
    /// </summary>
    /// <returns>Task</returns>
    private Task ForwardRescannedAsync()
    {
        return InvokeAsync(() => OnRescanned.InvokeAsync());
    }

    /// <summary>
    /// Disable the state buttons while an action runs and drop the message of an earlier one
    /// </summary>
    /// <param name="isBusy">Whether an action runs</param>
    private void HandleBusyChanged(bool isBusy)
    {
        _isBusy = isBusy;

        if (isBusy)
        {
            _errorMessage = null;
        }
    }

    /// <summary>
    /// Leave the page of a deleted image, otherwise reload it and show what failed
    /// </summary>
    /// <param name="routeKey">Route key of the image the action was started for</param>
    /// <param name="result">Outcome of the action</param>
    /// <returns>Task</returns>
    private async Task HandleActionFinishedAsync(string routeKey, ObservedImageActionResult result)
    {
        if (_isDisposed || routeKey != RouteKey)
        {
            return;
        }

        if (result.Action == ObservedImageAction.Delete && result.ErrorMessage is null)
        {
            NavigationManager.NavigateTo(Detail.IsOwnImage ? "my-images" : "observed-images");

            return;
        }

        _errorMessage = result.ErrorMessage;

        var loadErrorMessage = await PageLoader.LoadAsync(() => OnRescanned.InvokeAsync(), Logger, "ReloadImageDetail", "Loading the image failed").ConfigureAwait(false);

        await InvokeAsync(() =>
                          {
                              _errorMessage ??= loadErrorMessage;

                              StateHasChanged();
                          }).ConfigureAwait(false);
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _isDisposed = true;
    }

    #endregion // IDisposable
}