using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;

using Microsoft.EntityFrameworkCore;

namespace DockerUpdateGuard.Tests.Data;

/// <summary>
/// Database context that holds the first persistence of an added vulnerability finding until the test releases it
/// </summary>
internal sealed class GatedSaveChangesDbContext : DockerUpdateGuardDbContext
{
    #region Fields

    /// <summary>
    /// Completed when the held persistence has been reached
    /// </summary>
    private readonly TaskCompletionSource _saveEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Completed when the test lets the held persistence continue
    /// </summary>
    private readonly TaskCompletionSource _saveReleased = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Completed when the held completion persistence has been reached
    /// </summary>
    private readonly TaskCompletionSource _completionSaveEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Completed when the test lets the held completion persistence continue
    /// </summary>
    private readonly TaskCompletionSource _completionSaveReleased = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// 1 once the gate has held a persistence
    /// </summary>
    private int _gateTaken;

    /// <summary>
    /// 1 while the completion gate is armed and has not held a persistence yet
    /// </summary>
    private int _completionGateArmed;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="options">Context options</param>
    public GatedSaveChangesDbContext(DbContextOptions<DockerUpdateGuardDbContext> options)
        : base(options)
    {
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Task that completes when the held persistence has been reached, before it touches the database
    /// </summary>
    public Task SaveEntered => _saveEntered.Task;

    /// <summary>
    /// Task that completes when the held completion persistence has been reached, before it touches the database
    /// </summary>
    public Task CompletionSaveEntered => _completionSaveEntered.Task;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Arm the completion gate: the next persistence that completes a scan run is held until the test releases it
    /// </summary>
    public void HoldCompletionSave()
    {
        Interlocked.Exchange(ref _completionGateArmed, 1);
    }

    /// <summary>
    /// Let the held completion persistence continue
    /// </summary>
    public void ReleaseCompletionSave()
    {
        _completionSaveReleased.TrySetResult();
    }

    /// <summary>
    /// Let the held persistence continue
    /// </summary>
    public void ReleaseSave()
    {
        _saveReleased.TrySetResult();
    }

    #endregion // Methods

    #region DbContext

    /// <inheritdoc/>
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var addsFinding = ChangeTracker.Entries<VulnerabilityFinding>()
                                       .Any(entry => entry.State == EntityState.Added);

        if (addsFinding && Interlocked.CompareExchange(ref _gateTaken, 1, 0) == 0)
        {
            _saveEntered.TrySetResult();

            await _saveReleased.Task.ConfigureAwait(false);
        }

        var completesScanRun = ChangeTracker.Entries<ScanRun>()
                                            .Any(entry => entry.State == EntityState.Modified && entry.Entity.CompletedAtUtc is not null);

        if (completesScanRun && Interlocked.CompareExchange(ref _completionGateArmed, 0, 1) == 1)
        {
            _completionSaveEntered.TrySetResult();

            await _completionSaveReleased.Task.ConfigureAwait(false);
        }

        return await base.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    #endregion // DbContext
}