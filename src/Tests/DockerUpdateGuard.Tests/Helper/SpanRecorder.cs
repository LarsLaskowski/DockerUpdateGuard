using System.Collections.Concurrent;
using System.Diagnostics;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Records the spans of the process with everything an exporter would send
/// </summary>
internal sealed class SpanRecorder : IDisposable
{
    #region Fields

    /// <summary>
    /// Listener of all activity sources
    /// </summary>
    private readonly ActivityListener _listener;

    /// <summary>
    /// Recorded spans as text
    /// </summary>
    private readonly ConcurrentQueue<string> _spans = new();

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    public SpanRecorder()
    {
        _listener = new ActivityListener
                    {
                        ShouldListenTo = _ => true,
                        Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
                        ActivityStopped = activity => _spans.Enqueue(Describe(activity)),
                    };

        ActivitySource.AddActivityListener(_listener);
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Everything recorded so far as one text
    /// </summary>
    public string Text => string.Join('\n', _spans);

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Describe a span with its name, status, tags and events
    /// </summary>
    /// <param name="activity">Span</param>
    /// <returns>Text</returns>
    private static string Describe(Activity activity)
    {
        var tags = activity.TagObjects.Concat(activity.Events.SelectMany(entry => entry.Tags))
                                      .Select(tag => $"{tag.Key}={tag.Value}");

        return $"{activity.DisplayName} {activity.StatusDescription} {string.Join(' ', tags)}";
    }

    #endregion // Static methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _listener.Dispose();
    }

    #endregion // IDisposable
}