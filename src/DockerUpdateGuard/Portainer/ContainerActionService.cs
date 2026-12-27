using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Claims;

using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Portainer.Data;
using DockerUpdateGuard.Portainer.Interfaces;
using DockerUpdateGuard.Telemetry;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.Portainer;

/// <summary>
/// Container action service
/// </summary>
public sealed class ContainerActionService : IContainerActionService
{
    #region Constants

    /// <summary>
    /// Length of the host name Docker gives a container by default
    /// </summary>
    private const int DockerHostNameLength = 12;

    /// <summary>
    /// Message of a container that is not in the latest runtime scan of its instance, as shown on confirmation
    /// </summary>
    private const string NotCurrentRunMessage = "Container is not in the latest runtime scan; run a runtime scan and try again";

    /// <summary>
    /// Message of a container with another action in progress, as shown on confirmation
    /// </summary>
    private const string InProgressRunMessage = "Another action is in progress for this container";

    /// <summary>
    /// Message of a container with an action in progress, as shown on page load
    /// </summary>
    private const string InProgressPageMessage = "An action is in progress for this container.";

    /// <summary>
    /// Message of an action of a user without the role, as shown on confirmation
    /// </summary>
    private const string RoleMissingRunMessage = "Not authorized: the role required for container actions is missing";

    /// <summary>
    /// Message for a user without the role, as shown on page load
    /// </summary>
    private const string RoleMissingPageMessage = "Your account does not have the role required for container actions.";

    /// <summary>
    /// Message of an action cancelled by an application stop before the request was sent
    /// </summary>
    private const string CancelledMessage = "Cancelled: the application stopped before the action was sent";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Service scope factory
    /// </summary>
    private readonly IServiceScopeFactory _serviceScopeFactory;

    /// <summary>
    /// Portainer client
    /// </summary>
    private readonly IPortainerClient _portainerClient;

    /// <summary>
    /// Options monitor
    /// </summary>
    private readonly IOptionsMonitor<DockerUpdateGuardOptions> _optionsMonitor;

    /// <summary>
    /// Access check of container actions
    /// </summary>
    private readonly ContainerActionAccess _access;

    /// <summary>
    /// Application lifetime
    /// </summary>
    private readonly IHostApplicationLifetime _applicationLifetime;

    /// <summary>
    /// Configuration
    /// </summary>
    private readonly IConfiguration _configuration;

    /// <summary>
    /// Time provider
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Logger
    /// </summary>
    private readonly ILogger<ContainerActionService> _logger;

    /// <summary>
    /// Containers an action of this process is executing for, by Docker instance and container identifier
    /// </summary>
    private readonly ConcurrentDictionary<(Guid DockerInstanceId, string ContainerId), byte> _actionsInProgress = new();

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="serviceScopeFactory">Service scope factory</param>
    /// <param name="portainerClient">Portainer client</param>
    /// <param name="optionsMonitor">Options monitor</param>
    /// <param name="access">Access check of container actions</param>
    /// <param name="applicationLifetime">Application lifetime</param>
    /// <param name="configuration">Configuration</param>
    /// <param name="timeProvider">Time provider</param>
    /// <param name="logger">Logger</param>
    public ContainerActionService(IServiceScopeFactory serviceScopeFactory,
                                  IPortainerClient portainerClient,
                                  IOptionsMonitor<DockerUpdateGuardOptions> optionsMonitor,
                                  ContainerActionAccess access,
                                  IHostApplicationLifetime applicationLifetime,
                                  IConfiguration configuration,
                                  TimeProvider timeProvider,
                                  ILogger<ContainerActionService> logger)
    {
        _serviceScopeFactory = serviceScopeFactory;
        _portainerClient = portainerClient;
        _optionsMonitor = optionsMonitor;
        _access = access;
        _applicationLifetime = applicationLifetime;
        _configuration = configuration;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    #endregion // Constructors

    #region Static methods

    /// <summary>
    /// Get the actions offered for a runtime status
    /// </summary>
    /// <param name="status">Runtime status of the snapshot</param>
    /// <returns>Offered actions</returns>
    private static IReadOnlyList<ContainerActionType> GetOfferedActions(ContainerRuntimeStatus status)
    {
        return status switch
               {
                   ContainerRuntimeStatus.Running or ContainerRuntimeStatus.Paused or ContainerRuntimeStatus.Restarting => [ContainerActionType.StopContainer, ContainerActionType.RestartContainer],
                   ContainerRuntimeStatus.Dead => [],
                   _ => [ContainerActionType.StartContainer],
               };
    }

    /// <summary>
    /// Create the availability for a user without the role: the panel with the note and no actions
    /// </summary>
    /// <returns>Availability data</returns>
    private static ContainerActionAvailabilityData CreateRoleMissingAvailability()
    {
        return new ContainerActionAvailabilityData
               {
                   IsShown = true,
                   IsRoleMissing = true,
                   Message = RoleMissingPageMessage,
               };
    }

    /// <summary>
    /// Find the configuration of a Docker instance
    /// </summary>
    /// <param name="options">Application options</param>
    /// <param name="instanceName">Docker instance name</param>
    /// <returns>Instance options; null when the instance is not configured</returns>
    private static DockerInstanceOptions? FindInstanceOptions(DockerUpdateGuardOptions options, string instanceName)
    {
        return options.DockerInstances.FirstOrDefault(entity => string.Equals(entity.Name, instanceName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Load a Docker instance, the latest snapshot of a container and whether that snapshot belongs to the latest runtime scan that recorded snapshots
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="dockerInstanceId">Docker instance identifier</param>
    /// <param name="containerId">Container identifier</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Instance, snapshot and currency; instance or snapshot are null when unknown</returns>
    private static async Task<(DockerInstance? Instance, ContainerSnapshot? Snapshot, bool IsCurrent)> LoadTargetAsync(DockerUpdateGuardDbContext dbContext,
                                                                                                                       Guid dockerInstanceId,
                                                                                                                       string containerId,
                                                                                                                       CancellationToken cancellationToken)
    {
        var instance = await dbContext.DockerInstances.Include(entity => entity.PortainerEndpoint)
                                                      .AsNoTracking()
                                                      .FirstOrDefaultAsync(entity => entity.Id == dockerInstanceId, cancellationToken)
                                                      .ConfigureAwait(false);

        if (instance is null)
        {
            return (null, null, false);
        }

        var snapshot = await dbContext.ContainerSnapshots.AsNoTracking()
                                                         .Where(entity => entity.DockerInstanceId == dockerInstanceId && entity.ContainerId == containerId)
                                                         .OrderByDescending(entity => entity.RecordedAtUtc)
                                                         .FirstOrDefaultAsync(cancellationToken)
                                                         .ConfigureAwait(false);

        if (snapshot is null)
        {
            return (instance, null, false);
        }

        var latestScanRunId = await dbContext.ScanRuns.AsNoTracking()
                                                      .Where(entity => entity.DockerInstanceId == dockerInstanceId
                                                                       && entity.Type == ScanRunType.RuntimeContainer
                                                                       && entity.ContainerSnapshots.Any())
                                                      .OrderByDescending(entity => entity.StartedAtUtc)
                                                      .Select(entity => (Guid?)entity.Id)
                                                      .FirstOrDefaultAsync(cancellationToken)
                                                      .ConfigureAwait(false);

        return (instance, snapshot, latestScanRunId is not null && snapshot.ScanRunId == latestScanRunId);
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Check whether a container is the application's own container
    /// </summary>
    /// <param name="containerId">Container identifier</param>
    /// <returns>True when HOSTNAME is a default Docker host name that starts the container identifier</returns>
    private bool IsOwnContainer(string containerId)
    {
        var hostName = _configuration["HOSTNAME"];

        return hostName is not null
               && hostName.Length == DockerHostNameLength
               && hostName.All(c => (c is >= '0' and <= '9') || (c is >= 'a' and <= 'f'))
               && containerId.StartsWith(hostName, StringComparison.Ordinal);
    }

    /// <summary>
    /// Write a run
    /// </summary>
    /// <param name="run">Run to add</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task AddRunAsync(ContainerActionRun run, CancellationToken cancellationToken)
    {
        var scope = _serviceScopeFactory.CreateAsyncScope();

        await using (scope.ConfigureAwait(false))
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<DockerUpdateGuardDbContext>();

            dbContext.ContainerActionRuns.Add(run);

            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Write the status of an existing run
    /// </summary>
    /// <param name="runId">Run identifier</param>
    /// <param name="status">New status</param>
    /// <param name="message">New message; null keeps the stored one</param>
    /// <param name="completedAtUtc">Completion time; null for a run that is not finished</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task UpdateRunAsync(Guid runId,
                                      ContainerActionStatus status,
                                      string? message,
                                      DateTimeOffset? completedAtUtc,
                                      CancellationToken cancellationToken)
    {
        var scope = _serviceScopeFactory.CreateAsyncScope();

        await using (scope.ConfigureAwait(false))
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<DockerUpdateGuardDbContext>();
            var run = await dbContext.ContainerActionRuns.FirstAsync(entity => entity.Id == runId, cancellationToken).ConfigureAwait(false);

            run.Status = status;
            run.ErrorMessage = message ?? run.ErrorMessage;
            run.CompletedAtUtc = completedAtUtc;

            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Create a run of an action on the container of a snapshot
    /// </summary>
    /// <param name="instance">Docker instance</param>
    /// <param name="snapshot">Snapshot of the container</param>
    /// <param name="actionType">Action type</param>
    /// <param name="status">Initial status</param>
    /// <param name="requestedBy">Requester, or null without a signed-in user</param>
    /// <returns>Run</returns>
    private ContainerActionRun CreateRun(DockerInstance instance,
                                         ContainerSnapshot snapshot,
                                         ContainerActionType actionType,
                                         ContainerActionStatus status,
                                         string? requestedBy)
    {
        return new ContainerActionRun
               {
                   DockerInstanceId = instance.Id,
                   PortainerEndpointId = instance.PortainerEndpoint?.Id,
                   ContainerSnapshotId = snapshot.Id,
                   ActionType = actionType,
                   ResourceType = PortainerResourceType.Container,
                   Status = status,
                   ResourceName = snapshot.Name,
                   RequestedBy = requestedBy,
                   RequestedAtUtc = _timeProvider.GetUtcNow(),
               };
    }

    /// <summary>
    /// Record a confirmation that a check rejected as a failed run
    /// </summary>
    /// <param name="instance">Docker instance</param>
    /// <param name="snapshot">Snapshot of the container</param>
    /// <param name="actionType">Action type</param>
    /// <param name="check">Name of the check that rejected the action</param>
    /// <param name="message">Message of the run</param>
    /// <param name="requestedBy">Requester, or null without a signed-in user</param>
    /// <returns>Failed result</returns>
    private async Task<ContainerActionRunResultData> RecordRejectionAsync(DockerInstance instance,
                                                                          ContainerSnapshot snapshot,
                                                                          ContainerActionType actionType,
                                                                          string check,
                                                                          string message,
                                                                          string? requestedBy)
    {
        _logger.ContainerActionRejected(actionType, snapshot.Name, instance.Name, check);

        var run = CreateRun(instance, snapshot, actionType, ContainerActionStatus.Failed, requestedBy);

        run.ErrorMessage = message;
        run.CompletedAtUtc = run.RequestedAtUtc;

        await AddRunAsync(run, CancellationToken.None).ConfigureAwait(false);

        return new ContainerActionRunResultData
               {
                   Status = ContainerActionStatus.Failed,
                   Message = message,
               };
    }

    /// <summary>
    /// Check the target of an action against the current configuration and snapshots, and record the confirmation as a failed run when a check rejects it
    /// </summary>
    /// <param name="instance">Docker instance</param>
    /// <param name="snapshot">Snapshot of the container</param>
    /// <param name="instanceOptions">Configuration of the instance; null when it is not configured</param>
    /// <param name="isCurrent">Whether the snapshot is in the latest runtime scan</param>
    /// <param name="actionType">Action type</param>
    /// <param name="requestedBy">Requester of the run of a rejection</param>
    /// <returns>Failed result of the rejection; null when every check passed</returns>
    private async Task<ContainerActionRunResultData?> CheckTargetAsync(DockerInstance instance,
                                                                       ContainerSnapshot snapshot,
                                                                       DockerInstanceOptions? instanceOptions,
                                                                       bool isCurrent,
                                                                       ContainerActionType actionType,
                                                                       string? requestedBy)
    {
        if (instanceOptions is null || instanceOptions.Enabled == false)
        {
            return await RecordRejectionAsync(instance, snapshot, actionType, "instance disabled", $"Docker instance '{instance.Name}' is disabled", requestedBy).ConfigureAwait(false);
        }

        if (instanceOptions.Portainer.Enabled == false)
        {
            return await RecordRejectionAsync(instance, snapshot, actionType, "portainer disabled", $"Portainer is not enabled for Docker instance '{instance.Name}'", requestedBy).ConfigureAwait(false);
        }

        if (isCurrent == false)
        {
            return await RecordRejectionAsync(instance, snapshot, actionType, "not current", NotCurrentRunMessage, requestedBy).ConfigureAwait(false);
        }

        return null;
    }

    /// <summary>
    /// Run an action whose container is reserved for it: write the run, call Portainer and record the outcome
    /// </summary>
    /// <param name="instance">Docker instance</param>
    /// <param name="snapshot">Snapshot of the container</param>
    /// <param name="instanceOptions">Configuration of the instance</param>
    /// <param name="actionType">Action type</param>
    /// <param name="requestedBy">Requester of the run</param>
    /// <returns>Run result</returns>
    private async Task<ContainerActionRunResultData> RunActionAsync(DockerInstance instance,
                                                                    ContainerSnapshot snapshot,
                                                                    DockerInstanceOptions instanceOptions,
                                                                    ContainerActionType actionType,
                                                                    string? requestedBy)
    {
        var run = CreateRun(instance, snapshot, actionType, ContainerActionStatus.Requested, requestedBy);

        await AddRunAsync(run, CancellationToken.None).ConfigureAwait(false);
        await UpdateRunAsync(run.Id, ContainerActionStatus.Running, null, null, CancellationToken.None).ConfigureAwait(false);

        _logger.ContainerActionRequested(actionType, snapshot.Name, instance.Name);

        var stoppingToken = _applicationLifetime.ApplicationStopping;
        var request = new PortainerContainerActionRequest
                      {
                          ActionType = actionType,
                          ContainerId = snapshot.ContainerId,
                          ContainerName = snapshot.Name,
                      };
        var outcome = await _portainerClient.ExecuteContainerActionAsync(instanceOptions, request, stoppingToken).ConfigureAwait(false);
        var stopping = stoppingToken.IsCancellationRequested;
        ContainerActionStatus status;
        string message;

        if (outcome.Status == ExternalOperationStatus.Succeeded && outcome.Data is not null)
        {
            status = ContainerActionStatus.Succeeded;
            message = outcome.Data.Message;
        }
        else if (stopping && outcome.Status == ExternalOperationStatus.Unknown)
        {
            // The action may have been applied: the run stays Running and startup reconciles it
            return new ContainerActionRunResultData
                   {
                       Status = ContainerActionStatus.Running,
                       Message = outcome.Message ?? string.Empty,
                   };
        }
        else if (stopping)
        {
            status = ContainerActionStatus.Cancelled;
            message = CancelledMessage;
        }
        else
        {
            status = ContainerActionStatus.Failed;
            message = outcome.Message ?? "Action failed";
        }

        try
        {
            await UpdateRunAsync(run.Id, status, message, _timeProvider.GetUtcNow(), CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.ContainerActionRunNotFinalized(actionType, snapshot.Name, instance.Name, status, ex);
        }

        _logger.ContainerActionFinished(actionType, snapshot.Name, instance.Name, status);

        return new ContainerActionRunResultData
               {
                   Status = status,
                   Message = message,
               };
    }

    /// <summary>
    /// Execute an action: check the role and the target, reserve the container and run the action
    /// </summary>
    /// <param name="dockerInstanceId">Docker instance identifier</param>
    /// <param name="containerId">Container identifier</param>
    /// <param name="actionType">Action type</param>
    /// <param name="user">Signed-in user, or null without one</param>
    /// <param name="activity">Activity of the action</param>
    /// <returns>Run result</returns>
    private async Task<ContainerActionRunResultData> ExecuteCoreAsync(Guid dockerInstanceId,
                                                                      string containerId,
                                                                      ContainerActionType actionType,
                                                                      ClaimsPrincipal? user,
                                                                      Activity? activity)
    {
        var options = _optionsMonitor.CurrentValue;
        (DockerInstance? Instance, ContainerSnapshot? Snapshot, bool IsCurrent) target;
        var scope = _serviceScopeFactory.CreateAsyncScope();

        await using (scope.ConfigureAwait(false))
        {
            target = await LoadTargetAsync(scope.ServiceProvider.GetRequiredService<DockerUpdateGuardDbContext>(), dockerInstanceId, containerId, CancellationToken.None).ConfigureAwait(false);
        }

        if (target.Instance is null || target.Snapshot is null)
        {
            _logger.ContainerActionTargetUnknown(actionType, dockerInstanceId);

            return new ContainerActionRunResultData
                   {
                       Status = ContainerActionStatus.Failed,
                       Message = NotCurrentRunMessage,
                   };
        }

        var instance = target.Instance;
        var snapshot = target.Snapshot;
        var instanceOptions = FindInstanceOptions(options, instance.Name);

        activity?.SetTag(TelemetryTagNames.DockerInstanceName, instance.Name);
        activity?.SetTag(TelemetryTagNames.ActionType, actionType.ToString());
        activity?.SetTag(TelemetryTagNames.ContainerName, snapshot.Name);

        var requestedBy = _access.GetRequester(user);

        if (_access.IsAllowed(user) == false)
        {
            return await RecordRejectionAsync(instance, snapshot, actionType, "role missing", RoleMissingRunMessage, requestedBy).ConfigureAwait(false);
        }

        var rejection = await CheckTargetAsync(instance, snapshot, instanceOptions, target.IsCurrent, actionType, requestedBy).ConfigureAwait(false);

        if (rejection is not null)
        {
            return rejection;
        }

        var key = (dockerInstanceId, snapshot.ContainerId);

        if (_actionsInProgress.TryAdd(key, 0) == false)
        {
            return await RecordRejectionAsync(instance, snapshot, actionType, "in progress", InProgressRunMessage, requestedBy).ConfigureAwait(false);
        }

        try
        {
            return await RunActionAsync(instance, snapshot, instanceOptions!, actionType, requestedBy).ConfigureAwait(false);
        }
        finally
        {
            _actionsInProgress.TryRemove(key, out _);
        }
    }

    #endregion // Methods

    #region IContainerActionService

    /// <inheritdoc/>
    public async Task<ContainerActionAvailabilityData> GetAvailabilityAsync(Guid dockerInstanceId, string containerId, ClaimsPrincipal? user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(containerId);

        (DockerInstance? Instance, ContainerSnapshot? Snapshot, bool IsCurrent) target;
        var scope = _serviceScopeFactory.CreateAsyncScope();

        await using (scope.ConfigureAwait(false))
        {
            target = await LoadTargetAsync(scope.ServiceProvider.GetRequiredService<DockerUpdateGuardDbContext>(), dockerInstanceId, containerId, cancellationToken).ConfigureAwait(false);
        }

        if (target.Instance is null || target.Snapshot is null)
        {
            return new ContainerActionAvailabilityData();
        }

        var instanceOptions = FindInstanceOptions(_optionsMonitor.CurrentValue, target.Instance.Name);

        if (instanceOptions is null || instanceOptions.Enabled == false || instanceOptions.Portainer.Enabled == false)
        {
            return new ContainerActionAvailabilityData();
        }

        // Before the currency check: the note wins over every other message, and Portainer is not contacted
        if (_access.IsAllowed(user) == false)
        {
            return CreateRoleMissingAvailability();
        }

        var availability = new ContainerActionAvailabilityData
                           {
                               IsShown = true,
                               IsCurrent = target.IsCurrent,
                               IsOwnContainer = IsOwnContainer(target.Snapshot.ContainerId),
                           };

        if (target.IsCurrent == false)
        {
            availability.Message = $"This container is not in the latest runtime scan of '{target.Instance.Name}'; no actions are available.";

            return availability;
        }

        var capability = await _portainerClient.CheckCapabilityAsync(instanceOptions, cancellationToken).ConfigureAwait(false);

        if (capability.Status != ExternalOperationStatus.Succeeded || capability.Data is null)
        {
            availability.Message = capability.Message;

            return availability;
        }

        availability.IsSupported = true;
        availability.EndpointId = capability.Data.EndpointId;
        availability.OfferedActions = GetOfferedActions(target.Snapshot.Status);
        availability.IsInProgress = _actionsInProgress.ContainsKey((dockerInstanceId, target.Snapshot.ContainerId));

        if (availability.IsInProgress)
        {
            availability.Message = InProgressPageMessage;
        }

        return availability;
    }

    /// <inheritdoc/>
    public async Task<ContainerActionRunResultData> ExecuteAsync(Guid dockerInstanceId, string containerId, ContainerActionType actionType, ClaimsPrincipal? user)
    {
        ArgumentNullException.ThrowIfNull(containerId);

        using var activity = DockerUpdateGuardTelemetry.ActivitySource.StartActivity(TelemetryActivityNames.PortainerAction, ActivityKind.Internal);
        var result = await ExecuteCoreAsync(dockerInstanceId, containerId, actionType, user, activity).ConfigureAwait(false);

        activity?.SetTag(TelemetryTagNames.ResultStatus, result.Status.ToString());

        return result;
    }

    #endregion // IContainerActionService
}