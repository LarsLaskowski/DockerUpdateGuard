using DockerUpdateGuard.Data.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Save interceptor that, once armed, fails the next save writing a tag pin
/// </summary>
internal sealed class TagSelectionWriteFailingInterceptor : SaveChangesInterceptor
{
    #region Properties

    /// <summary>
    /// Whether the next save that writes a pin throws
    /// </summary>
    public bool IsArmed { get; set; }

    #endregion // Properties

    #region SaveChangesInterceptor

    /// <inheritdoc/>
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
                                                                          InterceptionResult<int> result,
                                                                          CancellationToken cancellationToken = default)
    {
        var writesPin = eventData.Context?.ChangeTracker.Entries<RuntimeContainerTagSelection>()
                                                        .Any(entry => entry.State != EntityState.Unchanged) == true;

        if (IsArmed && writesPin)
        {
            IsArmed = false;

            throw new InvalidOperationException("Simulated pin write failure");
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    #endregion // SaveChangesInterceptor
}