using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// JS runtime that forwards every call to another runtime and records the framework's focus requests together with the markup at the moment of the request
/// </summary>
internal sealed class FocusRecordingJSRuntime : IJSRuntime
{
    #region Constants

    /// <summary>
    /// Identifier of the framework's focus call
    /// </summary>
    private const string FocusIdentifier = "Blazor._internal.domWrapper.focus";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Runtime the calls are forwarded to
    /// </summary>
    private readonly IJSRuntime _inner;

    /// <summary>
    /// Focus requests as element reference id and markup at the request
    /// </summary>
    private readonly List<(string? ElementId, string Markup)> _requests = [];

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="inner">Runtime the calls are forwarded to</param>
    public FocusRecordingJSRuntime(IJSRuntime inner)
    {
        _inner = inner;
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Reads the current markup of the rendered layout, set once it is rendered
    /// </summary>
    public Func<string>? MarkupReader { get; set; }

    /// <summary>
    /// Focus requests as element reference id and markup at the request
    /// </summary>
    public IReadOnlyList<(string? ElementId, string Markup)> Requests
    {
        get
        {
            lock (_requests)
            {
                return [.. _requests];
            }
        }
    }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Forget the focus requests recorded so far
    /// </summary>
    public void Clear()
    {
        lock (_requests)
        {
            _requests.Clear();
        }
    }

    /// <summary>
    /// Record a call when it is a focus request
    /// </summary>
    /// <param name="identifier">Identifier of the call</param>
    /// <param name="args">Arguments of the call</param>
    private void Record(string identifier, object?[]? args)
    {
        if (identifier != FocusIdentifier)
        {
            return;
        }

        var element = args?.OfType<ElementReference>().FirstOrDefault();
        var markup = MarkupReader?.Invoke() ?? string.Empty;

        lock (_requests)
        {
            _requests.Add((element?.Id, markup));
        }
    }

    #endregion // Methods

    #region IJSRuntime

    /// <inheritdoc/>
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        Record(identifier, args);

        return _inner.InvokeAsync<TValue>(identifier, args);
    }

    /// <inheritdoc/>
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
    {
        Record(identifier, args);

        return _inner.InvokeAsync<TValue>(identifier, cancellationToken, args);
    }

    #endregion // IJSRuntime
}