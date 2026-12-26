using System.Collections.Concurrent;

using DockerUpdateGuard.Tests.Data;

using Microsoft.Extensions.Logging;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Logger provider of a complete application, which records what passes the configured log levels
/// </summary>
internal sealed class RecordingLoggerProvider : ILoggerProvider
{
    #region Fields

    /// <summary>
    /// Recorded entries
    /// </summary>
    private readonly ConcurrentQueue<TestLogEntry> _entries = new();

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Entries recorded so far
    /// </summary>
    public IReadOnlyList<TestLogEntry> Entries => [.. _entries];

    /// <summary>
    /// Everything recorded so far, messages and exceptions, as one text
    /// </summary>
    public string Text => string.Join('\n', _entries.Select(entry => $"{entry.Message}\n{entry.Exception}"));

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Count the entries of an event
    /// </summary>
    /// <param name="eventId">Event id</param>
    /// <returns>Number of entries</returns>
    public int Count(int eventId)
    {
        return _entries.Count(entry => entry.EventId.Id == eventId);
    }

    /// <summary>
    /// Record an entry
    /// </summary>
    /// <param name="entry">Entry</param>
    public void Record(TestLogEntry entry)
    {
        _entries.Enqueue(entry);
    }

    #endregion // Methods

    #region ILoggerProvider

    /// <inheritdoc/>
    public ILogger CreateLogger(string categoryName)
    {
        return new RecordingLogger(this);
    }

    #endregion // ILoggerProvider

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        // The entries stay readable after the application has stopped
    }

    #endregion // IDisposable
}