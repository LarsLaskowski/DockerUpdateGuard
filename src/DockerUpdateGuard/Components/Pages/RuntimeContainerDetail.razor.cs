using System.Runtime.CompilerServices;
using System.Security.Claims;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Enums;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Portainer.Data;
using DockerUpdateGuard.Portainer.Interfaces;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

using MudBlazor;

namespace DockerUpdateGuard.Components.Pages;

/// <summary>
/// Runtime container detail page
/// </summary>
public sealed partial class RuntimeContainerDetail : IDisposable
{
    #region Constants

    /// <summary>
    /// Persistent-state key for the prerendered runtime-container detail
    /// </summary>
    private const string RuntimeContainerDetailStateKey = "RuntimeContainerDetail.State";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Outcome of the last load of the detail
    /// </summary>
    private readonly DetailLoadState _loadState = new();

    /// <summary>
    /// Persisting-state subscription used to hand the prerendered data to the interactive render
    /// </summary>
    private PersistingComponentStateSubscription _persistingSubscription;

    /// <summary>
    /// Runtime-container detail view data
    /// </summary>
    private RuntimeContainerDetailViewData? _detail;

    /// <summary>
    /// Availability of container actions; null until the interactive render loaded it
    /// </summary>
    private ContainerActionAvailabilityData? _availability;

    /// <summary>
    /// Instance and container whose availability was requested last
    /// </summary>
    private string? _availabilityKey;

    /// <summary>
    /// Route key of the container the running action was started for
    /// </summary>
    private string? _runningActionRouteKey;

    /// <summary>
    /// Action that is executing for the container
    /// </summary>
    private ContainerActionType? _runningAction;

    /// <summary>
    /// Outcome of the last action
    /// </summary>
    private ContainerActionRunResultData? _actionOutcome;

    /// <summary>
    /// Current error message
    /// </summary>
    private string? _errorMessage;

    /// <summary>
    /// Busy-state flag
    /// </summary>
    private bool _isBusy;

    /// <summary>
    /// Indicates whether the current detail was restored from persistent state
    /// </summary>
    private bool _restoredFromState;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Docker instance identifier from the route
    /// </summary>
    [Parameter]
    public Guid DockerInstanceId { get; set; }

    /// <summary>
    /// Container identifier from the route
    /// </summary>
    [Parameter]
    public string ContainerId { get; set; } = string.Empty;

    /// <summary>
    /// Authentication state, present only when the sign-in is enabled
    /// </summary>
    [CascadingParameter]
    public Task<AuthenticationState>? AuthenticationState { get; set; }

    /// <summary>
    /// Application view service
    /// </summary>
    [Inject]
    public IApplicationViewService ViewService { get; set; } = null!;

    /// <summary>
    /// Manual tag selection service
    /// </summary>
    [Inject]
    public IRuntimeContainerTagSelectionService TagSelectionService { get; set; } = null!;

    /// <summary>
    /// Persistent component state used to reuse the prerendered data on the interactive render
    /// </summary>
    [Inject]
    public PersistentComponentState PersistentState { get; set; } = null!;

    /// <summary>
    /// Container action service
    /// </summary>
    [Inject]
    public IContainerActionService ContainerActionService { get; set; } = null!;

    /// <summary>
    /// Dialog service
    /// </summary>
    [Inject]
    public IDialogService DialogService { get; set; } = null!;

    /// <summary>
    /// Logger
    /// </summary>
    [Inject]
    public ILogger<RuntimeContainerDetail> Logger { get; set; } = null!;

    /// <summary>
    /// Key of the route the page currently shows: Docker instance and container
    /// </summary>
    private string RouteKey => $"{DockerInstanceId}/{ContainerId}";

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Format the update state with the available version when one is known
    /// </summary>
    /// <param name="status">Update state</param>
    /// <param name="availableVersionTag">Available version, if known</param>
    /// <returns>Display text</returns>
    private static string FormatUpdateState(string status, string? availableVersionTag)
    {
        return string.IsNullOrWhiteSpace(availableVersionTag) ? status : $"{status} · {availableVersionTag}";
    }

    /// <summary>
    /// Format the short form of a digest with its algorithm
    /// </summary>
    /// <param name="digest">Full digest such as <c>sha256:…</c></param>
    /// <returns>Short digest text starting with the at sign</returns>
    private static string FormatShortDigest(string digest)
    {
        var colonIndex = digest.IndexOf(':', StringComparison.Ordinal);
        var algorithm = colonIndex >= 0 ? digest[..(colonIndex + 1)] : string.Empty;

        return $"@{algorithm}{ImageReferenceFormatter.GetShortDigest($"image@{digest}")}";
    }

    /// <summary>
    /// Format the line that names the pinned target
    /// </summary>
    /// <param name="detail">Runtime container detail</param>
    /// <returns>Pin sentence</returns>
    private static string FormatPinLine(RuntimeContainerDetailViewData detail)
    {
        if (string.IsNullOrWhiteSpace(detail.ManualSelectionImage))
        {
            return "Pinned target: none.";
        }

        return detail.ManualSelectionAtUtc is DateTimeOffset selectedAtUtc
                   ? $"Pinned target: {detail.ManualSelectionImage}, pinned {TimestampFormatter.Format(selectedAtUtc)}."
                   : $"Pinned target: {detail.ManualSelectionImage}.";
    }

    /// <summary>
    /// Format the chip text of the state of a pin
    /// </summary>
    /// <param name="state">State of the pin, other than none</param>
    /// <returns>Chip text</returns>
    private static string FormatPinState(ContainerPinState state)
    {
        return state switch
               {
                   ContainerPinState.Applies => "Pin applies",
                   ContainerPinState.TagMoved => "Pinned tag moved",
                   ContainerPinState.TagMissing => "Pinned tag missing",
                   ContainerPinState.OtherRepository => "Pin does not apply",
                   _ => "Pin not checked yet",
               };
    }

    /// <summary>
    /// Get the chip tone of the state of a pin
    /// </summary>
    /// <param name="state">State of the pin</param>
    /// <returns>Chip tone</returns>
    private static StatusTone GetPinStateTone(ContainerPinState state)
    {
        return state switch
               {
                   ContainerPinState.Applies => StatusTone.Info,
                   ContainerPinState.TagMoved or ContainerPinState.TagMissing => StatusTone.Warning,
                   _ => StatusTone.Neutral,
               };
    }

    /// <summary>
    /// Format the text of an empty candidate list
    /// </summary>
    /// <param name="state">State of the pin</param>
    /// <returns>Text</returns>
    private static string FormatEmptyCandidates(ContainerPinState state)
    {
        const string text = "No tag candidates are currently stored for this container.";

        return ContainerPinAssessment.IsForCurrentImage(state)
                   ? $"{text} Clear the pin to see newer tags after the next runtime scan."
                   : text;
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Check whether the identifiers are those of the route the page currently shows
    /// </summary>
    /// <param name="dockerInstanceId">Docker instance identifier</param>
    /// <param name="containerId">Container identifier</param>
    /// <returns>True when the identifiers are the current route's</returns>
    private bool IsCurrentRoute(Guid dockerInstanceId, string containerId)
    {
        return string.Equals($"{dockerInstanceId}/{containerId}", RouteKey, StringComparison.Ordinal);
    }

    /// <summary>
    /// Reload the container after a manual vulnerability rescan
    /// </summary>
    /// <returns>Task</returns>
    private async Task HandleRescannedAsync()
    {
        await LoadAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Load the detail view model
    /// </summary>
    /// <returns>Task</returns>
    private async Task LoadAsync()
    {
        var dockerInstanceId = DockerInstanceId;
        var containerId = ContainerId;
        var routeKey = RouteKey;
        var detail = await ViewService.GetRuntimeContainerDetailAsync(dockerInstanceId, containerId)
                                      .ConfigureAwait(false);

        await InvokeAsync(() => _detail = _loadState.Found(routeKey, detail, _detail)).ConfigureAwait(false);
    }

    /// <summary>
    /// Persist the current detail so the interactive render can reuse the prerendered data
    /// </summary>
    /// <returns>Task</returns>
    private Task PersistDetail()
    {
        if (_detail is not null)
        {
            PersistentState.PersistAsJson(RuntimeContainerDetailStateKey, _detail);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Save a manual tag selection
    /// </summary>
    /// <param name="tag">Selected tag</param>
    /// <param name="digest">Selected digest</param>
    /// <returns>Task</returns>
    private async Task SaveSelectionAsync(string tag, string? digest)
    {
        var dockerInstanceId = DockerInstanceId;
        var containerId = ContainerId;

        await InvokeAsync(() =>
                          {
                              _isBusy = true;
                              _errorMessage = null;
                          }).ConfigureAwait(false);

        try
        {
            await TagSelectionService.SaveSelectionAsync(dockerInstanceId, containerId, tag, digest)
                                     .ConfigureAwait(false);
            await LoadAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Logger.UserActionFailed("SaveTagSelection", exception);

            await InvokeAsync(() =>
                              {
                                  if (IsCurrentRoute(dockerInstanceId, containerId))
                                  {
                                      _errorMessage = $"Saving the pin failed: {FailureReason.FromException(exception, null, CancellationToken.None)}";
                                  }
                              }).ConfigureAwait(false);
        }
        finally
        {
            await InvokeAsync(() => _isBusy = false).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Clear the manual tag selection
    /// </summary>
    /// <returns>Task</returns>
    private async Task ClearSelectionAsync()
    {
        var dockerInstanceId = DockerInstanceId;
        var containerId = ContainerId;

        await InvokeAsync(() =>
                          {
                              _isBusy = true;
                              _errorMessage = null;
                          }).ConfigureAwait(false);

        try
        {
            await TagSelectionService.ClearSelectionAsync(dockerInstanceId, containerId)
                                     .ConfigureAwait(false);
            await LoadAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Logger.UserActionFailed("ClearTagSelection", exception);

            await InvokeAsync(() =>
                              {
                                  if (IsCurrentRoute(dockerInstanceId, containerId))
                                  {
                                      _errorMessage = $"Clearing the pin failed: {FailureReason.FromException(exception, null, CancellationToken.None)}";
                                  }
                              }).ConfigureAwait(false);
        }
        finally
        {
            await InvokeAsync(() => _isBusy = false).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Get the signed-in user
    /// </summary>
    /// <returns>User, or null while the sign-in is off</returns>
    private async Task<ClaimsPrincipal?> GetUserAsync()
    {
        if (AuthenticationState is null)
        {
            return null;
        }

        var state = await AuthenticationState.ConfigureAwait(false);

        return state.User;
    }

    /// <summary>
    /// Load the availability of container actions
    /// </summary>
    /// <returns>Task</returns>
    private async Task LoadAvailabilityAsync()
    {
        var dockerInstanceId = DockerInstanceId;
        var containerId = ContainerId;

        try
        {
            var user = await GetUserAsync().ConfigureAwait(false);
            var availability = await ContainerActionService.GetAvailabilityAsync(dockerInstanceId, containerId, user)
                                                           .ConfigureAwait(false);

            await InvokeAsync(() =>
                              {
                                  if (IsCurrentRoute(dockerInstanceId, containerId))
                                  {
                                      _availability = availability;
                                  }

                                  StateHasChanged();
                              }).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // The page is gone, nothing to show
        }
        catch (Exception exception)
        {
            Logger.UserActionFailed("LoadContainerActions", exception);

            await InvokeAsync(() =>
                              {
                                  if (IsCurrentRoute(dockerInstanceId, containerId))
                                  {
                                      _availability = null;
                                  }

                                  StateHasChanged();
                              }).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Start the confirmation of a container action; the click handler returns once the dialog is open, so the page stays responsive while the dialog waits for the user
    /// </summary>
    /// <param name="actionType">Action type</param>
    private void StartAction(ContainerActionType actionType)
    {
        _ = ConfirmAndExecuteAsync(actionType);
    }

    /// <summary>
    /// Ask for confirmation of a container action and execute it when confirmed
    /// </summary>
    /// <param name="actionType">Action type</param>
    /// <returns>Task</returns>
    private async Task ConfirmAndExecuteAsync(ContainerActionType actionType)
    {
        var detail = _detail;
        var availability = _availability;

        if (detail is null
            || availability is null
            || _runningAction is not null
            || IsCurrentRoute(detail.DockerInstanceId, detail.ContainerId) == false)
        {
            return;
        }

        try
        {
            await ShowConfirmationAndExecuteAsync(actionType, detail, availability).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // The page is gone while the dialog was open
        }
        catch (Exception exception)
        {
            Logger.UserActionFailed("ContainerAction", exception);

            await InvokeAsync(() =>
                              {
                                  if (IsCurrentRoute(detail.DockerInstanceId, detail.ContainerId))
                                  {
                                      _errorMessage = $"Container action failed: {FailureReason.FromException(exception, null, CancellationToken.None)}";
                                  }

                                  StateHasChanged();
                              }).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Show the confirmation dialog and execute the action when it is confirmed
    /// </summary>
    /// <param name="actionType">Action type</param>
    /// <param name="detail">Detail the dialog names</param>
    /// <param name="availability">Availability the dialog names</param>
    /// <returns>Task</returns>
    private async Task ShowConfirmationAndExecuteAsync(ContainerActionType actionType, RuntimeContainerDetailViewData detail, ContainerActionAvailabilityData availability)
    {
        var parameters = new DialogParameters<ContainerActionConfirmation>
                         {
                             { dialog => dialog.ActionType, actionType },
                             { dialog => dialog.ContainerName, detail.ContainerName },
                             { dialog => dialog.DockerInstanceName, detail.DockerInstanceName },
                             { dialog => dialog.EndpointId, availability.EndpointId ?? string.Empty },
                             { dialog => dialog.IsOwnContainer, availability.IsOwnContainer }
                         };
        var dialogReference = await DialogService.ShowAsync<ContainerActionConfirmation>(null, parameters)
                                                 .ConfigureAwait(false);
        var result = await dialogReference.Result.ConfigureAwait(false);

        if (result is null || result.Canceled)
        {
            return;
        }

        await ExecuteActionAsync(actionType, detail.DockerInstanceId, detail.ContainerId).ConfigureAwait(false);
    }

    /// <summary>
    /// Execute a confirmed container action and show its outcome
    /// </summary>
    /// <param name="actionType">Action type</param>
    /// <param name="dockerInstanceId">Docker instance identifier the action is for</param>
    /// <param name="containerId">Container identifier the action is for</param>
    /// <returns>Task</returns>
    private async Task ExecuteActionAsync(ContainerActionType actionType,
                                          Guid dockerInstanceId,
                                          string containerId)
    {
        var isCurrent = new StrongBox<bool>(false);

        await InvokeAsync(() =>
                          {
                              if (IsCurrentRoute(dockerInstanceId, containerId) == false)
                              {
                                  return;
                              }

                              isCurrent.Value = true;
                              _runningAction = actionType;
                              _runningActionRouteKey = RouteKey;
                              _actionOutcome = null;
                              _errorMessage = null;
                              StateHasChanged();
                          }).ConfigureAwait(false);

        if (isCurrent.Value == false)
        {
            return;
        }

        try
        {
            var user = await GetUserAsync().ConfigureAwait(false);
            var outcome = await ContainerActionService.ExecuteAsync(dockerInstanceId, containerId, actionType, user)
                                                      .ConfigureAwait(false);

            await InvokeAsync(() =>
                              {
                                  if (IsCurrentRoute(dockerInstanceId, containerId))
                                  {
                                      _actionOutcome = outcome;
                                  }
                              }).ConfigureAwait(false);
            await LoadAsync().ConfigureAwait(false);
            await LoadAvailabilityAsync().ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // The page is gone, the action's run is recorded by the service
        }
        catch (Exception exception)
        {
            Logger.UserActionFailed("ContainerAction", exception);

            await InvokeAsync(() =>
                              {
                                  if (IsCurrentRoute(dockerInstanceId, containerId))
                                  {
                                      _errorMessage = $"Container action failed: {FailureReason.FromException(exception, null, CancellationToken.None)}";
                                  }
                              }).ConfigureAwait(false);
        }
        finally
        {
            await InvokeAsync(() =>
                              {
                                  _runningAction = null;
                                  _runningActionRouteKey = null;
                                  StateHasChanged();
                              }).ConfigureAwait(false);
        }
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        _persistingSubscription = PersistentState.RegisterOnPersisting(PersistDetail);

        if (PersistentState.TryTakeFromJson<RuntimeContainerDetailViewData>(RuntimeContainerDetailStateKey, out var restoredDetail)
            && restoredDetail is not null)
        {
            _detail = restoredDetail;
            _restoredFromState = true;
        }
    }

    /// <inheritdoc/>
    protected override async Task OnParametersSetAsync()
    {
        var routeKey = RouteKey;

        if (_loadState.SetRoute(routeKey))
        {
            _detail = null;
            _availability = null;
            _availabilityKey = null;
            _actionOutcome = null;
            _errorMessage = null;
        }

        if (_restoredFromState)
        {
            _restoredFromState = false;

            return;
        }

        await _loadState.RunAsync(InvokeAsync, LoadAsync, Logger, "LoadRuntimeContainerDetail", "Loading the container failed", () => _detail = null).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // The capability check contacts Portainer, so it runs on the interactive render only, never during prerender
        var key = RouteKey;

        if (RendererInfo.IsInteractive && _availabilityKey != key)
        {
            _availabilityKey = key;
            _availability = null;

            await LoadAvailabilityAsync().ConfigureAwait(false);
        }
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