using Microsoft.AspNetCore.Http.Features;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Response feature that runs the callbacks registered for the start of the response, as a web server does
/// </summary>
internal sealed class RecordingResponseFeature : HttpResponseFeature
{
    #region Fields

    /// <summary>
    /// Registered callbacks; the last one runs first
    /// </summary>
    private readonly Stack<(Func<object, Task> Callback, object State)> _callbacks = new();

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Run the registered callbacks once the application has finished the buffered response
    /// </summary>
    /// <returns>Task</returns>
    public async Task RunStartingCallbacksAsync()
    {
        while (_callbacks.TryPop(out var entry))
        {
            await entry.Callback(entry.State);
        }
    }

    #endregion // Methods

    #region HttpResponseFeature

    /// <inheritdoc/>
    public override void OnStarting(Func<object, Task> callback, object state)
    {
        _callbacks.Push((callback, state));
    }

    #endregion // HttpResponseFeature
}