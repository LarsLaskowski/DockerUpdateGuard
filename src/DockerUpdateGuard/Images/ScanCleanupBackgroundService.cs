using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Data.Queries;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.Images;

/// <summary>
/// Cleans historical scan data on a schedule
/// </summary>
public class ScanCleanupBackgroundService : ScheduledBackgroundService
{
    #region Constants

    /// <summary>
    /// Number of most recently completed scan runs that cleanup always keeps, even past the retention period
    /// </summary>
    private const int MinimumRetainedScanRuns = 20;

    /// <summary>
    /// Shortest age a running scan run must reach before it is treated as abandoned
    /// </summary>
    private const int MinimumStaleRunThresholdHours = 24;

    /// <summary>
    /// Message stored on running scan runs that were repaired by the cleanup
    /// </summary>
    private const string StaleRunErrorMessage = "Marked as failed by cleanup: the run never completed (process restart or crash)";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Logger
    /// </summary>
    private readonly ILogger<ScanCleanupBackgroundService> _logger;

    /// <summary>
    /// Options monitor
    /// </summary>
    private readonly IOptionsMonitor<DockerUpdateGuardOptions> _optionsMonitor;

    /// <summary>
    /// Service-scope factory
    /// </summary>
    private readonly IServiceScopeFactory _serviceScopeFactory;

    /// <summary>
    /// Time provider
    /// </summary>
    private readonly TimeProvider _timeProvider;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="logger">Logger</param>
    /// <param name="optionsMonitor">Application options monitor</param>
    /// <param name="serviceScopeFactory">Service scope factory</param>
    /// <param name="timeProvider">Time provider</param>
    public ScanCleanupBackgroundService(ILogger<ScanCleanupBackgroundService> logger,
                                        IOptionsMonitor<DockerUpdateGuardOptions> optionsMonitor,
                                        IServiceScopeFactory serviceScopeFactory,
                                        TimeProvider timeProvider)
        : base(logger,
               timeProvider,
               GetConfiguredInterval(optionsMonitor.CurrentValue))
    {
        _logger = logger;
        _optionsMonitor = optionsMonitor;
        _serviceScopeFactory = serviceScopeFactory;
        _timeProvider = timeProvider;
    }

    #endregion // Constructors

    #region Static methods

    /// <summary>
    /// Resolve the execution interval of the supplied options
    /// </summary>
    /// <param name="options">Application options</param>
    /// <returns>Execution interval</returns>
    private static TimeSpan GetConfiguredInterval(DockerUpdateGuardOptions options)
    {
        return TimeSpan.FromMinutes(options.Scanning.CleanupIntervalMinutes);
    }

    /// <summary>
    /// Resolve the age a running scan run of the supplied type must reach before it is treated as abandoned
    /// </summary>
    /// <param name="scanRunType">Scan run type</param>
    /// <param name="scanningOptions">Scan scheduling options</param>
    /// <returns>Stale threshold</returns>
    private static TimeSpan GetStaleRunThreshold(ScanRunType scanRunType, ScanningOptions scanningOptions)
    {
        var intervalMinutes = scanRunType switch
                              {
                                  ScanRunType.ObservedImage => scanningOptions.OwnImageBaseScanIntervalMinutes,
                                  ScanRunType.RuntimeContainer => scanningOptions.RuntimeImageUpdateScanIntervalMinutes,
                                  ScanRunType.Vulnerability => scanningOptions.VulnerabilityRefreshIntervalMinutes,
                                  _ => 0,
                              };
        var intervalThreshold = TimeSpan.FromMinutes(2d * intervalMinutes);
        var minimumThreshold = TimeSpan.FromHours(MinimumStaleRunThresholdHours);

        return intervalThreshold < minimumThreshold ? minimumThreshold : intervalThreshold;
    }

    /// <summary>
    /// Load the tag candidates that are removable: those of long resolved findings and those without a digest
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="cutoff">Retention cutoff</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Removable tag candidates</returns>
    private static async Task<List<TagCandidate>> LoadRemovableTagCandidatesAsync(DockerUpdateGuardDbContext dbContext,
                                                                                  DateTimeOffset cutoff,
                                                                                  CancellationToken cancellationToken)
    {
        var oldTagCandidates = await dbContext.TagCandidates
                                              .Where(entity => entity.UpdateFinding.ResolvedAtUtc != null
                                                               && entity.UpdateFinding.ResolvedAtUtc < cutoff)
                                              .ToListAsync(cancellationToken)
                                              .ConfigureAwait(false);

        var invalidTagCandidates = await dbContext.TagCandidates
                                                  .Where(entity => entity.Digest == null || entity.Digest == string.Empty)
                                                  .ToListAsync(cancellationToken)
                                                  .ConfigureAwait(false);

        return [.. oldTagCandidates.Concat(invalidTagCandidates).DistinctBy(entity => entity.Id)];
    }

    /// <summary>
    /// Load the completed scan runs that are removable: completed before the cutoff, not among the most recently completed ones and referred to by no data
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="cutoff">Retention cutoff</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Removable scan runs</returns>
    private static async Task<List<ScanRun>> LoadRemovableScanRunsAsync(DockerUpdateGuardDbContext dbContext,
                                                                        DateTimeOffset cutoff,
                                                                        CancellationToken cancellationToken)
    {
        var retainedScanRunIds = await dbContext.ScanRuns
                                                .Where(entity => entity.CompletedAtUtc != null)
                                                .OrderByDescending(entity => entity.CompletedAtUtc)
                                                .Take(MinimumRetainedScanRuns)
                                                .Select(entity => entity.Id)
                                                .ToListAsync(cancellationToken)
                                                .ConfigureAwait(false);

        return await dbContext.ScanRuns
                              .Where(entity => entity.CompletedAtUtc != null
                                               && entity.CompletedAtUtc < cutoff
                                               && entity.UpdateFindings.Any() == false
                                               && entity.VulnerabilityFindings.Any() == false
                                               && entity.ContainerSnapshots.Any() == false
                                               && entity.ImageRelationships.Any() == false
                                               && retainedScanRunIds.Contains(entity.Id) == false)
                              .ToListAsync(cancellationToken)
                              .ConfigureAwait(false);
    }

    /// <summary>
    /// Load the container snapshots older than the cutoff that no active finding and no container action refers to
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="cutoff">Retention cutoff</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Removable container snapshots</returns>
    private static async Task<List<ContainerSnapshot>> LoadOldSnapshotsAsync(DockerUpdateGuardDbContext dbContext,
                                                                             DateTimeOffset cutoff,
                                                                             CancellationToken cancellationToken)
    {
        return await dbContext.ContainerSnapshots
                              .Where(entity => entity.RecordedAtUtc < cutoff
                                               && entity.UpdateFindings.Any(finding => finding.IsActive) == false
                                               && entity.ContainerActionRuns.Any() == false)
                              .ToListAsync(cancellationToken)
                              .ConfigureAwait(false);
    }

    /// <summary>
    /// Load the resource samples older than the cutoff
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="cutoff">Retention cutoff</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Old container resource samples and old Docker instance resource samples</returns>
    private static async Task<(List<RuntimeContainerResourceSample> ContainerSamples, List<DockerInstanceResourceSample> InstanceSamples)> LoadOldResourceSamplesAsync(DockerUpdateGuardDbContext dbContext,
                                                                                                                                                                       DateTimeOffset cutoff,
                                                                                                                                                                       CancellationToken cancellationToken)
    {
        var oldRuntimeContainerSamples = await dbContext.RuntimeContainerResourceSamples
                                                        .Where(entity => entity.RecordedAtUtc < cutoff)
                                                        .ToListAsync(cancellationToken)
                                                        .ConfigureAwait(false);

        var oldDockerInstanceSamples = await dbContext.DockerInstanceResourceSamples
                                                      .Where(entity => entity.RecordedAtUtc < cutoff)
                                                      .ToListAsync(cancellationToken)
                                                      .ConfigureAwait(false);

        return (oldRuntimeContainerSamples, oldDockerInstanceSamples);
    }

    /// <summary>
    /// Remove the sign-in sessions past their expiry, in a save of its own
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="utcNow">Current point in time</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private static async Task RemoveExpiredSignInSessionsAsync(DockerUpdateGuardDbContext dbContext,
                                                               DateTimeOffset utcNow,
                                                               CancellationToken cancellationToken)
    {
        var expiredSessions = await dbContext.SignInSessions
                                             .Where(entity => entity.ExpiresAtUtc <= utcNow)
                                             .ToListAsync(cancellationToken)
                                             .ConfigureAwait(false);

        dbContext.SignInSessions.RemoveRange(expiredSessions);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken)
                           .ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            // A sign-out removed one of them meanwhile; the next pass removes the rest
        }
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Mark running scan runs that never completed because of a process restart or crash as failed
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="utcNow">Current point in time</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task RepairStaleRunningScanRunsAsync(DockerUpdateGuardDbContext dbContext,
                                                       DateTimeOffset utcNow,
                                                       CancellationToken cancellationToken)
    {
        var runningScanRuns = await dbContext.ScanRuns.Where(entity => entity.Status == ScanRunStatus.Running)
                                                      .ToListAsync(cancellationToken)
                                                      .ConfigureAwait(false);

        var scanningOptions = _optionsMonitor.CurrentValue.Scanning;

        var staleScanRuns = runningScanRuns.Where(entity => entity.StartedAtUtc < utcNow - GetStaleRunThreshold(entity.Type, scanningOptions))
                                           .ToList();

        if (staleScanRuns.Count == 0)
        {
            return;
        }

        foreach (var staleScanRun in staleScanRuns)
        {
            staleScanRun.Status = ScanRunStatus.Failed;
            staleScanRun.CompletedAtUtc = utcNow;
            staleScanRun.ErrorMessage = StaleRunErrorMessage;
        }

        await dbContext.SaveChangesAsync(cancellationToken)
                       .ConfigureAwait(false);

        _logger.StaleScanRunsRepaired(staleScanRuns.Count);
    }

    #endregion // Methods

    #region ScheduledBackgroundService

    /// <inheritdoc/>
    protected override Task<TimeSpan> GetIntervalAsync(CancellationToken stoppingToken)
    {
        return Task.FromResult(GetConfiguredInterval(_optionsMonitor.CurrentValue));
    }

    /// <inheritdoc/>
    protected override bool ShouldExecuteImmediately()
    {
        return false;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteStartupAsync(CancellationToken stoppingToken)
    {
        var scope = _serviceScopeFactory.CreateAsyncScope();

        await using (scope.ConfigureAwait(false))
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<DockerUpdateGuardDbContext>();

            await RepairStaleRunningScanRunsAsync(dbContext,
                                                  _timeProvider.GetUtcNow(),
                                                  stoppingToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    protected override async Task ExecuteCoreAsync(CancellationToken stoppingToken)
    {
        var scope = _serviceScopeFactory.CreateAsyncScope();

        await using (scope.ConfigureAwait(false))
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<DockerUpdateGuardDbContext>();
            var applicationTelemetry = scope.ServiceProvider.GetRequiredService<ApplicationTelemetry>();
            var liveImageInventoryQueryService = scope.ServiceProvider.GetRequiredService<ILiveImageInventoryQueryService>();
            var cleanupStartedAtUtc = _timeProvider.GetUtcNow();

            await RepairStaleRunningScanRunsAsync(dbContext,
                                                  cleanupStartedAtUtc,
                                                  stoppingToken).ConfigureAwait(false);

            var cutoff = cleanupStartedAtUtc.AddDays(-_optionsMonitor.CurrentValue.Scanning.RetainScanRunsDays);
            var liveImageVersionIds = await liveImageInventoryQueryService.GetLiveImageVersionIdsAsync(stoppingToken).ConfigureAwait(false);
            var liveImageVersionIdList = liveImageVersionIds.ToList();

            var removableTagCandidates = await LoadRemovableTagCandidatesAsync(dbContext,
                                                                               cutoff,
                                                                               stoppingToken).ConfigureAwait(false);

            var oldUpdateFindings = await dbContext.UpdateFindings
                                                   .Where(entity => entity.IsActive == false
                                                                    && entity.ResolvedAtUtc != null
                                                                    && entity.ResolvedAtUtc < cutoff)
                                                   .ToListAsync(stoppingToken)
                                                   .ConfigureAwait(false);

            // Findings of image versions no longer part of the live fleet are purged immediately once inactive;
            // findings resolved on still-live image versions (e.g. a patched CVE) keep the age-based retention below
            var oldVulnerabilityFindings = await dbContext.VulnerabilityFindings
                                                          .Where(entity => entity.IsActive == false
                                                                           && (liveImageVersionIdList.Contains(entity.ImageVersionId) == false
                                                                               || (entity.ResolvedAtUtc != null && entity.ResolvedAtUtc < cutoff)))
                                                          .ToListAsync(stoppingToken)
                                                          .ConfigureAwait(false);

            var oldSnapshots = await LoadOldSnapshotsAsync(dbContext,
                                                           cutoff,
                                                           stoppingToken).ConfigureAwait(false);

            var removableScanRuns = await LoadRemovableScanRunsAsync(dbContext,
                                                                     cutoff,
                                                                     stoppingToken).ConfigureAwait(false);

            var (oldRuntimeContainerSamples, oldDockerInstanceSamples) = await LoadOldResourceSamplesAsync(dbContext,
                                                                                                           cutoff,
                                                                                                           stoppingToken).ConfigureAwait(false);

            dbContext.TagCandidates.RemoveRange(removableTagCandidates);
            dbContext.UpdateFindings.RemoveRange(oldUpdateFindings);
            dbContext.VulnerabilityFindings.RemoveRange(oldVulnerabilityFindings);
            dbContext.ContainerSnapshots.RemoveRange(oldSnapshots);
            dbContext.ScanRuns.RemoveRange(removableScanRuns);
            dbContext.RuntimeContainerResourceSamples.RemoveRange(oldRuntimeContainerSamples);
            dbContext.DockerInstanceResourceSamples.RemoveRange(oldDockerInstanceSamples);

            await dbContext.SaveChangesAsync(stoppingToken)
                           .ConfigureAwait(false);

            await applicationTelemetry.RefreshInventoryMetricsAsync(dbContext, stoppingToken)
                                      .ConfigureAwait(false);

            await RemoveExpiredSignInSessionsAsync(dbContext,
                                                   cleanupStartedAtUtc,
                                                   stoppingToken).ConfigureAwait(false);

            _logger.ScanCleanupCompleted(_optionsMonitor.CurrentValue.Scanning.RetainScanRunsDays,
                                         removableTagCandidates.Count,
                                         oldUpdateFindings.Count,
                                         oldVulnerabilityFindings.Count,
                                         oldSnapshots.Count,
                                         removableScanRuns.Count);
        }
    }

    #endregion // ScheduledBackgroundService
}