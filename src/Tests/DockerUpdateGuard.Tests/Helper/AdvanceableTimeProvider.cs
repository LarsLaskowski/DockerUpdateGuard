namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Clock that stands still until a test advances it, and then fires the timers that fall due
/// </summary>
internal sealed class AdvanceableTimeProvider : TimeProvider
{
    #region Constants

    /// <summary>
    /// Real time in milliseconds an operation gets to finish or to arm its next timer before the clock moves on
    /// </summary>
    private const int GraceMilliseconds = 250;

    /// <summary>
    /// Number of grace periods without an armed timer after which an operation counts as hanging
    /// </summary>
    private const int MaximumIdleGracePeriods = 20;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Guard of the clock and its timers
    /// </summary>
    private readonly Lock _lock = new();

    /// <summary>
    /// Timers that are not disposed
    /// </summary>
    private readonly List<AdvanceableTimer> _timers = [];

    /// <summary>
    /// Present time
    /// </summary>
    private DateTimeOffset _utcNow = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Advance the clock and fire every timer that falls due, in the order of the due times
    /// </summary>
    /// <param name="duration">Duration to advance by</param>
    public void Advance(TimeSpan duration)
    {
        var target = GetUtcNow() + duration;

        while (TakeDueTimer(target) is { } timer)
        {
            timer.Fire();
        }

        lock (_lock)
        {
            _utcNow = target;
        }
    }

    /// <summary>
    /// Move the clock from timer to timer until an operation completes, by no more than the given duration
    /// </summary>
    /// <typeparam name="TResult">Result type of the operation</typeparam>
    /// <param name="operation">Operation that waits for a deadline of this clock</param>
    /// <param name="limit">Longest duration the operation may take on this clock</param>
    /// <returns>Result of the operation</returns>
    public async Task<TResult> CompleteWithinAsync<TResult>(Task<TResult> operation, TimeSpan limit)
    {
        var end = GetUtcNow() + limit;
        var idleGracePeriods = 0;

        while (await CompletesInGraceAsync(operation) == false)
        {
            idleGracePeriods = AdvanceToNextTimer(end) ? 0 : idleGracePeriods + 1;

            if (idleGracePeriods == MaximumIdleGracePeriods)
            {
                throw new TimeoutException($"The operation did not complete within {limit} on the clock of the test");
            }
        }

        return await operation;
    }

    /// <summary>
    /// Wait until a timer with exactly the given due time is armed
    /// </summary>
    /// <param name="dueTime">Due time counted from the present time</param>
    /// <returns>Is such a timer armed?</returns>
    public async Task<bool> WaitForTimerAsync(TimeSpan dueTime)
    {
        for (var attempt = 0; attempt < MaximumIdleGracePeriods && HasTimer(dueTime) == false; attempt++)
        {
            await Task.Delay(GraceMilliseconds);
        }

        return HasTimer(dueTime);
    }

    /// <summary>
    /// Change the schedule of a timer
    /// </summary>
    /// <param name="timer">Timer</param>
    /// <param name="dueTime">Time until the next call</param>
    /// <param name="period">Interval between two calls</param>
    /// <returns><see langword="true"/> unless the timer was disposed</returns>
    public bool Reschedule(AdvanceableTimer timer, TimeSpan dueTime, TimeSpan period)
    {
        lock (_lock)
        {
            timer.Schedule(_utcNow, dueTime, period);

            return _timers.Contains(timer);
        }
    }

    /// <summary>
    /// Forget a disposed timer
    /// </summary>
    /// <param name="timer">Timer</param>
    public void Remove(AdvanceableTimer timer)
    {
        lock (_lock)
        {
            _timers.Remove(timer);
        }
    }

    /// <summary>
    /// Whether an operation completes within one grace period
    /// </summary>
    /// <param name="operation">Operation</param>
    /// <returns><see langword="true"/> when it completed</returns>
    private static async Task<bool> CompletesInGraceAsync(Task operation)
    {
        try
        {
            await operation.WaitAsync(TimeSpan.FromMilliseconds(GraceMilliseconds));
        }
        catch (TimeoutException) when (operation.IsCompleted == false)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Whether a timer with exactly the given due time is armed
    /// </summary>
    /// <param name="dueTime">Due time counted from the present time</param>
    /// <returns><see langword="true"/> when there is one</returns>
    private bool HasTimer(TimeSpan dueTime)
    {
        lock (_lock)
        {
            return _timers.Exists(timer => timer.DueAtUtc == _utcNow + dueTime);
        }
    }

    /// <summary>
    /// Advance the clock to the timer that falls due next
    /// </summary>
    /// <param name="end">Time the clock may not pass</param>
    /// <returns><see langword="true"/> when a timer fell due by then</returns>
    private bool AdvanceToNextTimer(DateTimeOffset end)
    {
        var timer = TakeDueTimer(end);

        timer?.Fire();

        return timer is not null;
    }

    /// <summary>
    /// Take the timer that falls due first and move the clock to its due time
    /// </summary>
    /// <param name="end">Time up to which timers count</param>
    /// <returns>Timer, already scheduled for its next call, or null when none falls due by then</returns>
    private AdvanceableTimer? TakeDueTimer(DateTimeOffset end)
    {
        lock (_lock)
        {
            var timer = _timers.Where(entry => entry.DueAtUtc <= end).MinBy(entry => entry.DueAtUtc);

            if (timer?.DueAtUtc is { } dueAtUtc)
            {
                _utcNow = dueAtUtc > _utcNow ? dueAtUtc : _utcNow;
                timer.ScheduleNext();
            }

            return timer;
        }
    }

    #endregion // Methods

    #region TimeProvider

    /// <inheritdoc/>
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow()
    {
        lock (_lock)
        {
            return _utcNow;
        }
    }

    /// <inheritdoc/>
    public override long GetTimestamp()
    {
        return GetUtcNow().Ticks;
    }

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new AdvanceableTimer(this, callback, state);

        lock (_lock)
        {
            timer.Schedule(_utcNow, dueTime, period);
            _timers.Add(timer);
        }

        return timer;
    }

    #endregion // TimeProvider
}