using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Data;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Portainer;
using DockerUpdateGuard.Vulnerabilities;

using Microsoft.Extensions.Options;

namespace DockerUpdateGuard;

/// <summary>
/// Application startup helpers
/// </summary>
public static class ApplicationInitializationExtensions
{
    #region Methods

    /// <summary>
    /// Initialize the application database and configuration backed state
    /// </summary>
    /// <param name="application">Web application</param>
    /// <returns>Task</returns>
    public static async Task InitializeDockerUpdateGuardAsync(this WebApplication application)
    {
        ArgumentNullException.ThrowIfNull(application);

        var loggerFactory = application.Services.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger(typeof(ApplicationInitializationExtensions).FullName ?? nameof(ApplicationInitializationExtensions));

        logger.ApplicationInitializationStarted();

        // Before the database steps, so a start that fails there leaves no registry password behind
        TrivyScanDirectoryCleanup.RemoveLeftovers(Path.GetTempPath(), logger);

        var scope = application.Services.CreateAsyncScope();

        await using (scope.ConfigureAwait(false))
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<DockerUpdateGuardDbContext>();
            var instanceDiscoveryService = scope.ServiceProvider.GetRequiredService<IInstanceDiscoveryService>();
            var applicationTelemetry = scope.ServiceProvider.GetRequiredService<ApplicationTelemetry>();
            var applicationOptions = scope.ServiceProvider.GetRequiredService<IOptions<DockerUpdateGuardOptions>>().Value;
            var applicationLifetime = scope.ServiceProvider.GetRequiredService<IHostApplicationLifetime>();

            var timeProvider = scope.ServiceProvider.GetRequiredService<TimeProvider>();

            await DatabaseMigrator.MigrateAsync(dbContext, applicationOptions.Database, logger, timeProvider, applicationLifetime.ApplicationStopping)
                                  .ConfigureAwait(false);
            logger.ApplicationDatabaseMigrated();

            // Only fast, local work runs on the blocking startup path so the web server starts
            // accepting requests immediately. Docker Hub account discovery is intentionally not awaited here:
            // it performs sequential network calls per repository and is already executed right after startup
            // by DockerHubAccountImageDiscoveryBackgroundService, which runs it in the background without
            // blocking the host from serving requests.
            await instanceDiscoveryService.SynchronizeConfiguredInstancesAsync(CancellationToken.None)
                                          .ConfigureAwait(false);

            var reconciledRuns = await ContainerActionRunReconciler.ReconcileInterruptedRunsAsync(dbContext, timeProvider, CancellationToken.None)
                                                                   .ConfigureAwait(false);

            if (reconciledRuns > 0)
            {
                logger.ContainerActionRunsReconciled(reconciledRuns);
            }

            var canonicalizedReferences = await ImageCatalogCanonicalizer.CanonicalizeTrackedStateAsync(dbContext, CancellationToken.None)
                                                                         .ConfigureAwait(false);

            if (canonicalizedReferences > 0)
            {
                logger.TrackedImageReferencesCanonicalized(canonicalizedReferences);
            }

            await applicationTelemetry.RefreshInventoryMetricsAsync(dbContext, CancellationToken.None)
                                      .ConfigureAwait(false);
        }

        logger.ApplicationInitializationCompleted();
    }

    #endregion // Methods
}