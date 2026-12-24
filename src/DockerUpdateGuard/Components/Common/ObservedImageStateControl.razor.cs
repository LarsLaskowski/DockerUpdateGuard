using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

using MudBlazor;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// State buttons of an observed image with their confirmation and feedback
/// </summary>
public sealed partial class ObservedImageStateControl
{
    #region Properties

    /// <summary>
    /// Observed image identifier
    /// </summary>
    [Parameter]
    public Guid ObservedImageId { get; set; }

    /// <summary>
    /// Observed image name
    /// </summary>
    [Parameter]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Reason why the image is not enabled
    /// </summary>
    [Parameter]
    public ObservedImageStateReason StateReason { get; set; }

    /// <summary>
    /// Whether the image is owned by this environment
    /// </summary>
    [Parameter]
    public bool IsOwnImage { get; set; }

    /// <summary>
    /// Whether the buttons are disabled
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>
    /// Raised with true before and false after an action
    /// </summary>
    [Parameter]
    public EventCallback<bool> BusyChanged { get; set; }

    /// <summary>
    /// Raised with the outcome of an action
    /// </summary>
    [Parameter]
    public EventCallback<ObservedImageActionResult> OnFinished { get; set; }

    /// <summary>
    /// Service-scope factory
    /// </summary>
    [Inject]
    public IServiceScopeFactory ServiceScopeFactory { get; set; } = null!;

    /// <summary>
    /// Dialog service
    /// </summary>
    [Inject]
    public IDialogService DialogService { get; set; } = null!;

    /// <summary>
    /// Snackbar service
    /// </summary>
    [Inject]
    public ISnackbar Snackbar { get; set; } = null!;

    /// <summary>
    /// Logger
    /// </summary>
    [Inject]
    public ILogger<ObservedImageStateControl> Logger { get; set; } = null!;

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Resolve the start of the error message of a failed action
    /// </summary>
    /// <param name="action">Failed action</param>
    /// <returns>Verb naming the action</returns>
    private static string GetFailureVerb(ObservedImageAction action)
    {
        return action switch
               {
                   ObservedImageAction.Disable => "Disabling",
                   ObservedImageAction.Enable => "Enabling",
                   ObservedImageAction.Delete => "Deleting",
                   _ => "Restoring",
               };
    }

    /// <summary>
    /// Run one action of the management service
    /// </summary>
    /// <param name="managementService">Management service</param>
    /// <param name="action">Action</param>
    /// <param name="observedImageId">Observed image identifier</param>
    /// <returns>Task</returns>
    private static Task ExecuteAsync(IObservedImageManagementService managementService, ObservedImageAction action, Guid observedImageId)
    {
        return action switch
               {
                   ObservedImageAction.Disable => managementService.DisableAsync(observedImageId),
                   ObservedImageAction.Enable => managementService.EnableAsync(observedImageId),
                   ObservedImageAction.Delete => managementService.DeleteAsync(observedImageId),
                   _ => managementService.RestoreAsync(observedImageId),
               };
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Start a state action; the click handler returns at once, so the page stays responsive while the dialog waits and the action runs
    /// </summary>
    /// <param name="action">Action</param>
    private void StartAction(ObservedImageAction action)
    {
        _ = RunGuardedAsync(action);
    }

    /// <summary>
    /// Run a state action and log what escapes it, which nothing else observes
    /// </summary>
    /// <param name="action">Action</param>
    /// <returns>Task</returns>
    private async Task RunGuardedAsync(ObservedImageAction action)
    {
        try
        {
            await RunAsync(action).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // The page is gone while the dialog was open
        }
        catch (Exception exception)
        {
            Logger.UserActionFailed($"{action}ObservedImage", exception);
        }
    }

    /// <summary>
    /// Run a state action, asking before a delete, and report its outcome
    /// </summary>
    /// <param name="action">Action</param>
    /// <returns>Task</returns>
    private async Task RunAsync(ObservedImageAction action)
    {
        // A reload of the list may dispose the control while the dialog is open, so the image is taken at the click
        var observedImageId = ObservedImageId;
        var name = Name;
        var isOwnImage = IsOwnImage;

        if (action == ObservedImageAction.Delete
            && await ConfirmDeleteAsync(name, isOwnImage).ConfigureAwait(false) == false)
        {
            return;
        }

        await InvokeAsync(() => BusyChanged.InvokeAsync(true)).ConfigureAwait(false);

        try
        {
            var result = await ApplyAsync(action, observedImageId).ConfigureAwait(false);

            if (action == ObservedImageAction.Disable && result.ErrorMessage is null)
            {
                await InvokeAsync(() => Snackbar.Add($"'{name}' is disabled and will no longer be scanned", Severity.Success)).ConfigureAwait(false);
            }

            await InvokeAsync(() => OnFinished.InvokeAsync(result)).ConfigureAwait(false);
        }
        finally
        {
            await InvokeAsync(() => BusyChanged.InvokeAsync(false)).ConfigureAwait(false);

            // The click handler returned long ago, so nothing else renders the control after the action
            await InvokeAsync(StateHasChanged).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Ask whether an image is to be deleted
    /// </summary>
    /// <param name="name">Image name</param>
    /// <param name="isOwnImage">Whether the image is an own image</param>
    /// <returns>True when the user confirmed</returns>
    private async Task<bool> ConfirmDeleteAsync(string name, bool isOwnImage)
    {
        var message = isOwnImage
                          ? $"Delete '{name}'? It will be ignored by the Docker Hub account discovery until you restore it."
                          : $"Delete '{name}'? Its scan history stays, findings are deactivated. This cannot be undone.";
        bool? confirmed = null;

        await InvokeAsync(async () => confirmed = await DialogService.ShowMessageBoxAsync("Delete image?", message, yesText: "Delete", cancelText: "Cancel").ConfigureAwait(false)).ConfigureAwait(false);

        return confirmed == true;
    }

    /// <summary>
    /// Apply an action through a scope of its own and tell the dashboard about it
    /// </summary>
    /// <param name="action">Action</param>
    /// <param name="observedImageId">Observed image identifier</param>
    /// <returns>Outcome of the action</returns>
    private async Task<ObservedImageActionResult> ApplyAsync(ObservedImageAction action, Guid observedImageId)
    {
        var result = new ObservedImageActionResult
                     {
                         Action = action,
                     };

        try
        {
            var scope = ServiceScopeFactory.CreateAsyncScope();

            await using (scope.ConfigureAwait(false))
            {
                var managementService = scope.ServiceProvider.GetRequiredService<IObservedImageManagementService>();
                var dashboardRefreshState = scope.ServiceProvider.GetRequiredService<DashboardRefreshState>();

                try
                {
                    await ExecuteAsync(managementService, action, observedImageId).ConfigureAwait(false);
                }
                finally
                {
                    // A failed scan after enabling leaves a changed state behind, so the dashboard refreshes either way
                    dashboardRefreshState.NotifyChanged();
                }
            }
        }
        catch (Exception exception)
        {
            Logger.UserActionFailed($"{action}ObservedImage", exception);

            result.ErrorMessage = $"{GetFailureVerb(action)} the image failed: {FailureReason.FromException(exception, null, CancellationToken.None)}";
        }

        return result;
    }

    #endregion // Methods
}