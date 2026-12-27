using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Pages;

/// <summary>
/// Observed images page
/// </summary>
public sealed partial class ObservedImages : IDisposable
{
    #region Constants

    /// <summary>
    /// Persistent-state key for the prerendered manual observed-image list
    /// </summary>
    private const string ObservedImagesStateKey = "ObservedImages.List";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Observed-image registration request
    /// </summary>
    private readonly ObservedImageRegistrationRequest _request = new();

    /// <summary>
    /// Persisting-state subscription used to hand the prerendered data to the interactive render
    /// </summary>
    private PersistingComponentStateSubscription _persistingSubscription;

    /// <summary>
    /// Current error message
    /// </summary>
    private string? _errorMessage;

    /// <summary>
    /// Identifier of the own image the rejected registration is already tracked as
    /// </summary>
    private Guid? _ownImageId;

    /// <summary>
    /// Busy-state flag
    /// </summary>
    private bool _isBusy;

    /// <summary>
    /// Set once the page has ended, so a scan that outlives it neither reloads nor navigates
    /// </summary>
    private bool _isDisposed;

    /// <summary>
    /// Observed-image list
    /// </summary>
    private IReadOnlyList<ObservedImageListItemData>? _images;

    /// <summary>
    /// Message of the last failed load, null when the last load completed
    /// </summary>
    private string? _loadErrorMessage;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Factory of the scope a registration and its scan run in, so they can outlive the page
    /// </summary>
    [Inject]
    public IServiceScopeFactory ServiceScopeFactory { get; set; } = null!;

    /// <summary>
    /// Navigation manager
    /// </summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = null!;

    /// <summary>
    /// Application view service
    /// </summary>
    [Inject]
    public IApplicationViewService ViewService { get; set; } = null!;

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
    public ILogger<ObservedImages> Logger { get; set; } = null!;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Load the manual image list
    /// </summary>
    /// <returns>Task</returns>
    private async Task LoadAsync()
    {
        var images = await ViewService.GetManualObservedImagesAsync()
                                      .ConfigureAwait(false);

        await InvokeAsync(() => _images = images).ConfigureAwait(false);
    }

    /// <summary>
    /// Persist the current image list so the interactive render can reuse the prerendered data
    /// </summary>
    /// <returns>Task</returns>
    private Task PersistImages()
    {
        if (_images is not null)
        {
            PersistentState.PersistAsJson(ObservedImagesStateKey, _images);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Register a new observed image and start a scan
    /// </summary>
    /// <returns>Task</returns>
    private async Task RegisterAsync()
    {
        _isBusy = true;
        _errorMessage = null;
        _ownImageId = null;

        try
        {
            Guid observedImageId;

            var scope = ServiceScopeFactory.CreateAsyncScope();

            await using (scope.ConfigureAwait(false))
            {
                var registrationService = scope.ServiceProvider.GetRequiredService<IImageRegistrationService>();
                var orchestrator = scope.ServiceProvider.GetRequiredService<IImageScanOrchestrator>();

                var observedImage = await registrationService.RegisterAsync(_request)
                                                             .ConfigureAwait(false);

                observedImageId = observedImage.Id;

                await orchestrator.ScanAsync(observedImageId, ScanTriggerSource.Manual)
                                  .ConfigureAwait(false);
            }

            DashboardRefreshState.NotifyChanged();

            await InvokeAsync(() =>
                              {
                                  if (_isDisposed == false)
                                  {
                                      NavigationManager.NavigateTo($"observed-images/{observedImageId}");
                                  }
                              }).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Logger.UserActionFailed("RegisterObservedImage", exception);

            await InvokeAsync(() =>
                              {
                                  _errorMessage = $"Registration failed: {FailureReason.FromException(exception, null, CancellationToken.None)}";
                                  _ownImageId = (exception as OwnImageAlreadyTrackedException)?.ObservedImageId;
                              }).ConfigureAwait(false);

            if (_isDisposed == false)
            {
                await ReloadAfterFailedRegistrationAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            await InvokeAsync(() => _isBusy = false).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Reload the image list after a failed registration; a failed reload is only logged, so the registration's message stays and the list keeps its last rows
    /// </summary>
    /// <returns>Task</returns>
    private async Task ReloadAfterFailedRegistrationAsync()
    {
        try
        {
            await LoadAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Logger.UserActionFailed("RegisterObservedImage", exception);
        }
    }

    /// <summary>
    /// Refresh the image list and dashboard-derived widgets after a manual vulnerability rescan
    /// </summary>
    /// <returns>Task</returns>
    private async Task HandleRescannedAsync()
    {
        DashboardRefreshState.NotifyChanged();

        await LoadAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Disable the buttons while a state action runs and drop the message of an earlier attempt
    /// </summary>
    /// <param name="isBusy">Whether an action runs</param>
    private void HandleStateBusyChanged(bool isBusy)
    {
        _isBusy = isBusy;

        if (isBusy)
        {
            _errorMessage = null;
            _ownImageId = null;
        }
    }

    /// <summary>
    /// Show what a state action failed with and reload the list
    /// </summary>
    /// <param name="result">Outcome of the action</param>
    /// <returns>Task</returns>
    private async Task HandleStateActionFinishedAsync(ObservedImageActionResult result)
    {
        _errorMessage = result.ErrorMessage;

        var loadErrorMessage = await PageLoader.LoadAsync(LoadAsync, Logger, "LoadObservedImages", "Loading the observed images failed").ConfigureAwait(false);

        await InvokeAsync(() =>
                          {
                              _errorMessage ??= loadErrorMessage;

                              StateHasChanged();
                          }).ConfigureAwait(false);
    }

    /// <summary>
    /// Load the page data and keep the message of a failed load
    /// </summary>
    /// <returns>Task</returns>
    private async Task LoadOrReportAsync()
    {
        var loadErrorMessage = await PageLoader.LoadAsync(LoadAsync, Logger, "LoadObservedImages", "Loading the observed images failed").ConfigureAwait(false);

        await InvokeAsync(() => _loadErrorMessage = loadErrorMessage).ConfigureAwait(false);
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        _persistingSubscription = PersistentState.RegisterOnPersisting(PersistImages);

        if (PersistentState.TryTakeFromJson<IReadOnlyList<ObservedImageListItemData>>(ObservedImagesStateKey, out var restoredImages)
            && restoredImages is not null)
        {
            _images = restoredImages;

            return;
        }

        await LoadOrReportAsync().ConfigureAwait(false);
    }

    #endregion // ComponentBase

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _isDisposed = true;

        _persistingSubscription.Dispose();
    }

    #endregion // IDisposable
}