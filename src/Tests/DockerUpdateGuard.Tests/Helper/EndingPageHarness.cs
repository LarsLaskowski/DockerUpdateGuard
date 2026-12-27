using Bunit;

using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.UI;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// A page whose scoped services share one SQLite database context per scope, and a scan that waits until the page has ended, as after the end of its session or a closed browser
/// </summary>
internal sealed class EndingPageHarness : IAsyncDisposable
{
    #region Fields

    /// <summary>
    /// Cancellation token of the test
    /// </summary>
    private readonly CancellationToken _cancellationToken;

    /// <summary>
    /// Exception the scan ends with once its run is stored, null for a scan that succeeds
    /// </summary>
    private readonly Exception? _scanException;

    /// <summary>
    /// Database of all scopes
    /// </summary>
    private readonly SqliteTestDatabase _database = new();

    /// <summary>
    /// Completes when the scan runs
    /// </summary>
    private readonly TaskCompletionSource _scanStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Lets the scan go on
    /// </summary>
    private readonly TaskCompletionSource _scanRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="scanException">Exception the scan ends with, null for a scan that succeeds</param>
    /// <param name="cancellationToken">Cancellation token of the test</param>
    public EndingPageHarness(Exception? scanException, CancellationToken cancellationToken)
    {
        _scanException = scanException;
        _cancellationToken = cancellationToken;

        var refreshState = new DashboardRefreshState();

        refreshState.Changed += () => DashboardNotifications++;

        PageContext.Services.AddSingleton(refreshState);
        PageContext.Services.AddScoped(_ => _database.CreateDbContext());
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Test context of the page, whose service provider is the scope of the page
    /// </summary>
    public BunitContext PageContext { get; } = BlazorTestContextFactory.Create();

    /// <summary>
    /// Number of times the dashboard was told to refresh
    /// </summary>
    public int DashboardNotifications { get; private set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Read a list for the page through the database context of a scope, which fails once that scope has ended
    /// </summary>
    /// <typeparam name="TItem">Type of the list items</typeparam>
    /// <param name="scope">Services of the scope</param>
    /// <returns>Empty list</returns>
    public async Task<IReadOnlyList<TItem>> ReadEmptyListAsync<TItem>(IServiceProvider scope)
    {
        await scope.GetRequiredService<DockerUpdateGuardDbContext>().ScanRuns.CountAsync(_cancellationToken);

        return [];
    }

    /// <summary>
    /// Scan as an orchestrator does: wait for the outside world, store the run through the database context of the orchestrator's scope, then fail when the scan is to fail
    /// </summary>
    /// <param name="scope">Services of the orchestrator's scope</param>
    /// <param name="scanRun">Run to store; its status is set here</param>
    /// <param name="scanToken">Cancellation token the page handed to the scan</param>
    /// <returns>Task</returns>
    public async Task ScanAsync(IServiceProvider scope, ScanRun scanRun, CancellationToken scanToken)
    {
        var dbContext = scope.GetRequiredService<DockerUpdateGuardDbContext>();

        _scanStarted.SetResult();

        await _scanRelease.Task.WaitAsync(scanToken);

        scanRun.Status = _scanException is null ? ScanRunStatus.Succeeded : ScanRunStatus.Failed;

        dbContext.ScanRuns.Add(scanRun);

        await dbContext.SaveChangesAsync(scanToken);

        if (_scanException is not null)
        {
            throw _scanException;
        }
    }

    /// <summary>
    /// End the page while its scan waits, then let the scan go on and wait for the action to end
    /// </summary>
    /// <param name="action">Running action of the page that started the scan</param>
    /// <returns>Task</returns>
    public async Task EndPageDuringScanAsync(Task action)
    {
        await Task.WhenAny(_scanStarted.Task, action).WaitAsync(_cancellationToken);

        Assert.IsTrue(_scanStarted.Task.IsCompleted, "The action must start the scan before the page ends");

        await PageContext.DisposeComponentsAsync();
        await PageContext.Services.GetRequiredService<DockerUpdateGuardDbContext>().DisposeAsync();

        _scanRelease.SetResult();

        await action.WaitAsync(_cancellationToken);
    }

    /// <summary>
    /// Assert the database holds exactly one run, with the given status
    /// </summary>
    /// <param name="status">Expected status</param>
    /// <returns>The run</returns>
    public async Task<ScanRun> AssertSingleRunAsync(ScanRunStatus status)
    {
        await using (var dbContext = _database.CreateDbContext())
        {
            var scanRuns = await dbContext.ScanRuns.Include(scanRun => scanRun.ObservedImage)
                                                   .ToListAsync(_cancellationToken);

            Assert.HasCount(1, scanRuns, "The scan must store its result although its page has ended");
            Assert.AreEqual(status, scanRuns[0].Status, "The stored run must carry the outcome of the scan");

            return scanRuns[0];
        }
    }

    #endregion // Methods

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await PageContext.DisposeAsync();

        _database.Dispose();
    }

    #endregion // IAsyncDisposable
}