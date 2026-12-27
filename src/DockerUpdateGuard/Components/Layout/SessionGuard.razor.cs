using DockerUpdateGuard.SignIn;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace DockerUpdateGuard.Components.Layout;

/// <summary>
/// Ends a page that was resumed under another session
/// </summary>
public sealed partial class SessionGuard : IDisposable
{
    #region Constants

    /// <summary>
    /// Persistent-state key of the session the page was rendered under
    /// </summary>
    private const string SessionKeyStateKey = "SessionGuard.SessionKey";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Session key of the user the page is rendered for
    /// </summary>
    private string? _userSessionKey;

    /// <summary>
    /// Subscription that persists the session key
    /// </summary>
    private PersistingComponentStateSubscription _persistingSubscription;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Raised when the page's session has ended
    /// </summary>
    [Parameter]
    public EventCallback OnEnded { get; set; }

    /// <summary>
    /// Authentication state
    /// </summary>
    [CascadingParameter]
    public Task<AuthenticationState> AuthenticationState { get; set; } = null!;

    /// <summary>
    /// Session of the page
    /// </summary>
    [Inject]
    public CircuitSession Session { get; set; } = null!;

    /// <summary>
    /// Persistent component state
    /// </summary>
    [Inject]
    public PersistentComponentState PersistentState { get; set; } = null!;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Persist the key of the session, for the interactive render and for a page that is paused
    /// </summary>
    /// <returns>Task</returns>
    private Task PersistSessionKey()
    {
        PersistentState.PersistAsJson(SessionKeyStateKey, Session.SessionKey ?? _userSessionKey);

        return Task.CompletedTask;
    }

    /// <summary>
    /// Report the end of the session, which can come from another thread
    /// </summary>
    /// <param name="sender">Event sender</param>
    /// <param name="args">Event arguments</param>
    private void OnSessionEnded(object? sender, EventArgs args)
    {
        _ = InvokeAsync(OnEnded.InvokeAsync);
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        Session.Ended += OnSessionEnded;
        _persistingSubscription = PersistentState.RegisterOnPersisting(PersistSessionKey);

        var state = await AuthenticationState.ConfigureAwait(false);

        _userSessionKey = state.User.FindFirst(SignInDefaults.SessionKeyClaim)?.Value;

        if (Session.IsEnded)
        {
            await InvokeAsync(OnEnded.InvokeAsync).ConfigureAwait(false);
        }
        else if (PersistentState.TryTakeFromJson<string>(SessionKeyStateKey, out var formerSessionKey)
                 && formerSessionKey != (Session.SessionKey ?? _userSessionKey))
        {
            Session.EndPage();
        }
    }

    #endregion // ComponentBase

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        Session.Ended -= OnSessionEnded;
        _persistingSubscription.Dispose();
    }

    #endregion // IDisposable
}