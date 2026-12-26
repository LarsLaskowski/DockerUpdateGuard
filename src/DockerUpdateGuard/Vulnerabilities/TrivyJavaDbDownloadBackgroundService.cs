using System.Threading.Channels;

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
    #region Constants

    /// <summary>
    /// Name of the environment variable through which Trivy reads its cache directory
    /// </summary>
    private const string CacheDirectoryVariable = "TRIVY_CACHE_DIR";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Time limit of one download
    /// </summary>
    private static readonly TimeSpan _downloadTimeout = TimeSpan.FromHours(2);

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

    /// <summary>
    /// Requested download, given by its cache directory
    /// </summary>
    private readonly Channel<string> _requests = Channel.CreateBounded<string>(1);

    /// <summary>
    /// 1 while a download is requested or running, otherwise 0
    /// </summary>
    private int _isRunning;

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

    #region Methods

    /// <summary>
    /// Download the Java DB into a staging directory and install it, logging every outcome
    /// </summary>
    /// <param name="cacheDirectory">Trivy cache directory</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task DownloadAsync(string cacheDirectory, CancellationToken cancellationToken)
    {
        try
        {
            using (var staging = TrivyJavaDbStaging.Create(cacheDirectory, _logger))
            {
                await RunDownloadAsync(staging, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.JavaDbDownloadError(ex);
        }
    }

    /// <summary>
    /// Run Trivy to download the Java DB into the staging directory and install the result
    /// </summary>
    /// <param name="staging">Staging directory</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task RunDownloadAsync(TrivyJavaDbStaging staging, CancellationToken cancellationToken)
    {
        var options = _optionsMonitor.CurrentValue.Vulnerabilities;
        var executable = string.IsNullOrWhiteSpace(options.TrivyExecutablePath) ? TrivyVulnerabilityProvider.DefaultTrivyExecutable : options.TrivyExecutablePath;
        var environmentVariables = new Dictionary<string, string>
                                   {
                                       [CacheDirectoryVariable] = staging.FullPath,
                                       [TrivyVulnerabilityProvider.TemporaryDirectoryVariable] = staging.TemporaryDirectory,
                                   };

        _logger.JavaDbDownloadStarted();

        var executionResult = await _processRunner.RunAsync(executable,
                                                            ["image", "--download-java-db-only", "--quiet"],
                                                            environmentVariables,
                                                            _downloadTimeout,
                                                            cancellationToken)
                                                  .ConfigureAwait(false);

        if (executionResult.TimedOut)
        {
            _logger.JavaDbDownloadTimedOut(_downloadTimeout);
        }
        else if (executionResult.ExitCode != 0)
        {
            var error = TrivyErrorOutput.GetExcerpt(executionResult.StandardError, options.TrivyBaseUrl ?? string.Empty, false);

            _logger.JavaDbDownloadFailed(executionResult.ExitCode, error);
        }
        else if (staging.TryInstall())
        {
            _logger.JavaDbDownloadCompleted();
        }
        else
        {
            _logger.JavaDbUpToDate();
        }
    }

    #endregion // Methods

    #region BackgroundService

    /// <inheritdoc/>
    public override Task StartAsync(CancellationToken cancellationToken)
    {
        var cacheDirectory = Environment.GetEnvironmentVariable(CacheDirectoryVariable);

        // Removed here and not in ExecuteAsync, which runs detached, so the leftover is gone when the start returns
        if (string.IsNullOrWhiteSpace(cacheDirectory) == false)
        {
            TrivyJavaDbStaging.RemoveLeftover(cacheDirectory, _logger);
        }

        return base.StartAsync(cancellationToken);
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var cacheDirectory in _requests.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await DownloadAsync(cacheDirectory, stoppingToken).ConfigureAwait(false);
            }
            finally
            {
                Volatile.Write(ref _isRunning, 0);
            }
        }
    }

    #endregion // BackgroundService

    #region ITrivyJavaDbDownload

    /// <inheritdoc/>
    public bool IsRunning => Volatile.Read(ref _isRunning) == 1;

    /// <inheritdoc/>
    public void Request()
    {
        var cacheDirectory = Environment.GetEnvironmentVariable(CacheDirectoryVariable);

        if (string.IsNullOrWhiteSpace(cacheDirectory))
        {
            _logger.JavaDbCacheDirectoryNotSet(CacheDirectoryVariable);

            return;
        }

        if (Interlocked.CompareExchange(ref _isRunning, 1, 0) == 0)
        {
            _requests.Writer.TryWrite(cacheDirectory);
        }
    }

    #endregion // ITrivyJavaDbDownload
}