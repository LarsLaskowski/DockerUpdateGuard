using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.Components.Pages;

/// <summary>
/// My images page — discovery-owned images from the configured Docker Hub account
/// </summary>
public sealed partial class MyImages : IDisposable
{
    #region Constants

    /// <summary>
    /// Persistent-state key for the prerendered discovery-owned image list
    /// </summary>
    private const string MyImagesStateKey = "MyImages.List";

    /// <summary>
    /// Persistent-state key for the prerendered ignored image list
    /// </summary>
    private const string IgnoredImagesStateKey = "MyImages.Ignored";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Persisting-state subscription used to hand the prerendered data to the interactive render
    /// </summary>
    private PersistingComponentStateSubscription _persistingSubscription;

    /// <summary>
    /// Discovery-owned observed-image list
    /// </summary>
    private IReadOnlyList<ObservedImageListItemData>? _images;

    /// <summary>
    /// Ignored image list
    /// </summary>
    private IReadOnlyList<IgnoredObservedImageData> _ignoredImages = [];

    /// <summary>
    /// Indicates whether a state action runs
    /// </summary>
    private bool _isBusy;

    /// <summary>
    /// Current error message of a state action
    /// </summary>
    private string? _errorMessage;

    /// <summary>
    /// Configured Docker Hub user name, or null when not set
    /// </summary>
    private string? _dockerHubUserName;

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
    /// Application options
    /// </summary>
    [Inject]
    public IOptions<DockerUpdateGuardOptions> AppOptions { get; set; } = null!;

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
    public ILogger<MyImages> Logger { get; set; } = null!;

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Build the section heading for the images table, incorporating the Docker Hub user name when available
    /// </summary>
    /// <param name="userName">Configured Docker Hub user name, or null when not set</param>
    /// <returns>Section heading text</returns>
    internal static string GetSectionTitle(string? userName)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            return "Images from Docker account";
        }

        return userName.Trim();
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Persist the current image list so the interactive render can reuse the prerendered data
    /// </summary>
    /// <returns>Task</returns>
    private Task PersistImages()
    {
        if (_images is not null)
        {
            PersistentState.PersistAsJson(MyImagesStateKey, _images);
            PersistentState.PersistAsJson(IgnoredImagesStateKey, _ignoredImages);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Load the discovery-owned and the ignored image lists
    /// </summary>
    /// <returns>Task</returns>
    private async Task LoadAsync()
    {
        var images = await ViewService.GetDiscoveryObservedImagesAsync()
                                      .ConfigureAwait(false);

        var ignoredImages = await ViewService.GetIgnoredObservedImagesAsync()
                                             .ConfigureAwait(false);

        await InvokeAsync(() =>
                          {
                              _images = images;
                              _ignoredImages = ignoredImages;
                          }).ConfigureAwait(false);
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
    /// Disable the buttons while a state action runs and drop the message of an earlier one
    /// </summary>
    /// <param name="isBusy">Whether an action runs</param>
    private void HandleStateBusyChanged(bool isBusy)
    {
        _isBusy = isBusy;

        if (isBusy)
        {
            _errorMessage = null;
        }
    }

    /// <summary>
    /// Show what a state action failed with and reload the lists
    /// </summary>
    /// <param name="result">Outcome of the action</param>
    /// <returns>Task</returns>
    private async Task HandleStateActionFinishedAsync(ObservedImageActionResult result)
    {
        _errorMessage = result.ErrorMessage;

        var loadErrorMessage = await PageLoader.LoadAsync(LoadAsync, Logger, "LoadMyImages", "Loading the images failed").ConfigureAwait(false);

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
        var loadErrorMessage = await PageLoader.LoadAsync(LoadAsync, Logger, "LoadMyImages", "Loading the images failed").ConfigureAwait(false);

        await InvokeAsync(() => _loadErrorMessage = loadErrorMessage).ConfigureAwait(false);
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        _dockerHubUserName = AppOptions.Value.DockerHub.UserName;
        _persistingSubscription = PersistentState.RegisterOnPersisting(PersistImages);

        if (PersistentState.TryTakeFromJson<IReadOnlyList<ObservedImageListItemData>>(MyImagesStateKey, out var restoredImages)
            && restoredImages is not null)
        {
            _images = restoredImages;

            if (PersistentState.TryTakeFromJson<IReadOnlyList<IgnoredObservedImageData>>(IgnoredImagesStateKey, out var restoredIgnoredImages)
                && restoredIgnoredImages is not null)
            {
                _ignoredImages = restoredIgnoredImages;
            }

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