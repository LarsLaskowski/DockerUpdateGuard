namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Timer of an <see cref="AdvanceableTimeProvider"/>, which fires when the test moves the clock past its due time
/// </summary>
internal sealed class AdvanceableTimer : ITimer
{
    #region Fields

    /// <summary>
    /// Clock the timer belongs to
    /// </summary>
    private readonly AdvanceableTimeProvider _clock;

    /// <summary>
    /// Callback of the timer
    /// </summary>
    private readonly TimerCallback _callback;

    /// <summary>
    /// State handed to the callback
    /// </summary>
    private readonly object? _state;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="clock">Clock the timer belongs to</param>
    /// <param name="callback">Callback of the timer</param>
    /// <param name="state">State handed to the callback</param>
    public AdvanceableTimer(AdvanceableTimeProvider clock, TimerCallback callback, object? state)
    {
        _clock = clock;
        _callback = callback;
        _state = state;
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Time the timer fires next, or null while it is stopped
    /// </summary>
    public DateTimeOffset? DueAtUtc { get; private set; }

    /// <summary>
    /// Interval between two calls, or the infinite time span for a single call
    /// </summary>
    public TimeSpan Period { get; private set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Set the schedule relative to the present time of the clock
    /// </summary>
    /// <param name="utcNow">Present time of the clock</param>
    /// <param name="dueTime">Time until the first call</param>
    /// <param name="period">Interval between two calls</param>
    public void Schedule(DateTimeOffset utcNow, TimeSpan dueTime, TimeSpan period)
    {
        DueAtUtc = dueTime == Timeout.InfiniteTimeSpan ? null : utcNow + dueTime;
        Period = period;
    }

    /// <summary>
    /// Move the schedule to the call after the present one
    /// </summary>
    public void ScheduleNext()
    {
        DueAtUtc = Period == Timeout.InfiniteTimeSpan || Period == TimeSpan.Zero ? null : DueAtUtc + Period;
    }

    /// <summary>
    /// Call the callback
    /// </summary>
    public void Fire()
    {
        _callback(_state);
    }

    #endregion // Methods

    #region ITimer

    /// <inheritdoc/>
    public bool Change(TimeSpan dueTime, TimeSpan period)
    {
        return _clock.Reschedule(this, dueTime, period);
    }

    #endregion // ITimer

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _clock.Remove(this);
    }

    #endregion // IDisposable

    #region IAsyncDisposable

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        Dispose();

        return ValueTask.CompletedTask;
    }

    #endregion // IAsyncDisposable
}