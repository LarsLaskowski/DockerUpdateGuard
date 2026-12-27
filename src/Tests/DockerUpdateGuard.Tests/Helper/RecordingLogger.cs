using DockerUpdateGuard.Tests.Data;

using Microsoft.Extensions.Logging;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Logger that hands its entries to a <see cref="RecordingLoggerProvider"/>
/// </summary>
internal sealed class RecordingLogger : ILogger
{
    #region Fields

    /// <summary>
    /// Provider that keeps the entries
    /// </summary>
    private readonly RecordingLoggerProvider _provider;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="provider">Provider that keeps the entries</param>
    public RecordingLogger(RecordingLoggerProvider provider)
    {
        _provider = provider;
    }

    #endregion // Constructors

    #region ILogger

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return NullScope.Instance;
    }

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    /// <inheritdoc/>
    public void Log<TState>(LogLevel logLevel,
                            EventId eventId,
                            TState state,
                            Exception? exception,
                            Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);

        _provider.Record(new TestLogEntry
                         {
                             EventId = eventId,
                             Exception = exception,
                             LogLevel = logLevel,
                             Message = formatter(state, exception),
                         });
    }

    #endregion // ILogger
}