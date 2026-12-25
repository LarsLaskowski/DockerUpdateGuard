using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Vulnerabilities.Interfaces;

using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.Vulnerabilities;

/// <summary>
/// Hosted service downloading Trivy's Java DB on request, outside the time limit of a scan
/// </summary>
public sealed class TrivyJavaDbDownloadBackgroundService : BackgroundService, ITrivyJavaDbDownload
{
    #region Fields

    // Skeleton: removed with the implementation
#pragma warning disable S4487
    /// <summary>
    /// Process runner
    /// </summary>
    private readonly IProcessRunner _processRunner;

    /// <summary>
    /// Options monitor
    /// </summary>
    private readonly IOptionsMonitor<DockerUpdateGuardOptions> _optionsMonitor;

    /// <summary>
    /// Logger
    /// </summary>
    private readonly ILogger<TrivyJavaDbDownloadBackgroundService> _logger;
#pragma warning restore S4487

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="processRunner">Process runner</param>
    /// <param name="optionsMonitor">Options monitor</param>
    /// <param name="logger">Logger</param>
    public TrivyJavaDbDownloadBackgroundService(IProcessRunner processRunner,
                                                IOptionsMonitor<DockerUpdateGuardOptions> optionsMonitor,
                                                ILogger<TrivyJavaDbDownloadBackgroundService> logger)
    {
        _processRunner = processRunner;
        _optionsMonitor = optionsMonitor;
        _logger = logger;
    }

    #endregion // Constructors

    #region BackgroundService

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken).ConfigureAwait(false);
    }

    #endregion // BackgroundService

    #region ITrivyJavaDbDownload

    /// <inheritdoc/>
    public bool IsRunning => throw new InvalidOperationException("Skeleton: not implemented");

    /// <inheritdoc/>
    public void Request()
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // ITrivyJavaDbDownload
}