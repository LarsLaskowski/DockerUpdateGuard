using System.Data.Common;

using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Command interceptor of the pin table: counts its reads and, when armed, deletes the rows just before an update
/// </summary>
internal sealed class TagSelectionCommandInterceptor : DbCommandInterceptor
{
    #region Constants

    /// <summary>
    /// Fragment of a command that reads the pin table
    /// </summary>
    private const string ReadFragment = "FROM \"RuntimeContainerTagSelections\"";

    /// <summary>
    /// Fragment of a command that updates the pin table
    /// </summary>
    private const string UpdateFragment = "UPDATE \"RuntimeContainerTagSelections\"";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Is the next update preceded by a deletion?
    /// </summary>
    private bool _isArmed;

    /// <summary>
    /// Number of reads of the pin table
    /// </summary>
    private int _readCount;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Number of reads of the pin table
    /// </summary>
    public int ReadCount => Volatile.Read(ref _readCount);

    /// <summary>
    /// Were the rows deleted before an update?
    /// </summary>
    public bool DeletedBeforeUpdate { get; private set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Delete the pin rows just before the next command that updates the pin table
    /// </summary>
    public void ArmDeleteBeforeUpdate()
    {
        _isArmed = true;
    }

    /// <summary>
    /// Count a read and delete the rows before an armed update
    /// </summary>
    /// <param name="command">Command that is about to run</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task ObserveAsync(DbCommand command, CancellationToken cancellationToken)
    {
        if (command.CommandText.Contains(ReadFragment, StringComparison.Ordinal)
            && command.CommandText.Contains("SELECT", StringComparison.Ordinal))
        {
            Interlocked.Increment(ref _readCount);
        }

        if (_isArmed && command.CommandText.Contains(UpdateFragment, StringComparison.Ordinal))
        {
            _isArmed = false;

            var delete = command.Connection!.CreateCommand();

            await using (delete.ConfigureAwait(false))
            {
                delete.Transaction = command.Transaction;
                delete.CommandText = "DELETE FROM \"RuntimeContainerTagSelections\"";

                await delete.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }

            DeletedBeforeUpdate = true;
        }
    }

    #endregion // Methods

    #region DbCommandInterceptor

    /// <inheritdoc/>
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
                                                                                           CommandEventData eventData,
                                                                                           InterceptionResult<DbDataReader> result,
                                                                                           CancellationToken cancellationToken = default)
    {
        await ObserveAsync(command, cancellationToken).ConfigureAwait(false);

        return result;
    }

    /// <inheritdoc/>
    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
                                                                                    CommandEventData eventData,
                                                                                    InterceptionResult<int> result,
                                                                                    CancellationToken cancellationToken = default)
    {
        await ObserveAsync(command, cancellationToken).ConfigureAwait(false);

        return result;
    }

    #endregion // DbCommandInterceptor
}