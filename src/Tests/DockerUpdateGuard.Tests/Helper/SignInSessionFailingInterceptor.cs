using System.Data.Common;

using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Command interceptor of the stored sessions: lets their reads or removals fail or hang while a fault is set
/// </summary>
internal sealed class SignInSessionFailingInterceptor : DbCommandInterceptor
{
    #region Constants

    /// <summary>
    /// Fragment every command on the stored sessions contains
    /// </summary>
    private const string TableFragment = "\"SignInSessions\"";

    /// <summary>
    /// Text of the failure
    /// </summary>
    private const string FailureMessage = "The session database is out of order";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Signal that a read hangs
    /// </summary>
    private TaskCompletionSource _stalled = new(TaskCreationOptions.RunContinuationsAsynchronously);

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Completes when the first read since the fault was set hangs
    /// </summary>
    public Task Stalled => _stalled.Task;

    /// <summary>
    /// Present fault
    /// </summary>
    public SessionDatabaseFault Fault
    {
        get;
        set
        {
            _stalled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            field = value;
        }
    }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Apply the fault to a command it concerns
    /// </summary>
    /// <param name="command">Command that is about to run</param>
    /// <param name="cancellationToken">Cancellation token of the command</param>
    /// <returns>Task</returns>
    private async Task ApplyFaultAsync(DbCommand command, CancellationToken cancellationToken)
    {
        if (command.CommandText.Contains(TableFragment, StringComparison.Ordinal) == false)
        {
            return;
        }

        var isRemoval = command.CommandText.Contains("DELETE", StringComparison.Ordinal);
        var isRead = command.CommandText.StartsWith("SELECT", StringComparison.Ordinal);

        if ((isRemoval && Fault == SessionDatabaseFault.RemovalFails) || (isRead && Fault == SessionDatabaseFault.ReadFails))
        {
            throw new InvalidOperationException(FailureMessage);
        }

        if (isRead && Fault == SessionDatabaseFault.ReadHangs)
        {
            _stalled.TrySetResult();

            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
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
        await ApplyFaultAsync(command, cancellationToken);

        return result;
    }

    /// <inheritdoc/>
    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
                                                                                    CommandEventData eventData,
                                                                                    InterceptionResult<int> result,
                                                                                    CancellationToken cancellationToken = default)
    {
        await ApplyFaultAsync(command, cancellationToken);

        return result;
    }

    #endregion // DbCommandInterceptor
}