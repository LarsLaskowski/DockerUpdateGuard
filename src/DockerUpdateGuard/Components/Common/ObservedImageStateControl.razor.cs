using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;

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
}