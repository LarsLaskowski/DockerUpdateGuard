using System.Security.Claims;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace DockerUpdateGuard.SignIn;

/// <summary>
/// Binds an open page to the session it was opened under
/// </summary>
public sealed class CircuitSession : CircuitHandler, IDisposable
{
    #region Const fields

    /// <summary>
    /// Message of a refused connection
    /// </summary>
    private const string EndedMessage = "The session of the page has ended";

    #endregion // Const fields

    #region Fields

    /// <summary>
    /// Time between two checks of the session's expiry
    /// </summary>
    private static readonly TimeSpan _expiryCheckInterval = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Authentication state of the page
    /// </summary>
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    /// <summary>
    /// Store of the sessions
    /// </summary>
    private readonly SignInSessionStore _sessionStore;

    /// <summary>
    /// Monitor that reports ended sessions
    /// </summary>
    private readonly SignInSessionMonitor _monitor;

    /// <summary>
    /// Time provider
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Guard of the end of the page, which the timer, the monitor and the page can report at once
    /// </summary>
    private readonly Lock _lock = new();

    /// <summary>
    /// End of the session, unknown until the session is read
    /// </summary>
    private DateTimeOffset? _expiresAt;

    /// <summary>
    /// Registration at the monitor
    /// </summary>
    private IDisposable? _watch;

    /// <summary>
    /// Timer that checks the expiry
    /// </summary>
    private ITimer? _timer;

    /// <summary>
    /// Whether the page is gone
    /// </summary>
    private bool _isDisposed;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="authenticationStateProvider">Authentication state of the page</param>
    /// <param name="sessionStore">Store of the sessions</param>
    /// <param name="monitor">Monitor that reports ended sessions</param>
    /// <param name="timeProvider">Time provider</param>
    public CircuitSession(AuthenticationStateProvider authenticationStateProvider,
                          SignInSessionStore sessionStore,
                          SignInSessionMonitor monitor,
                          TimeProvider timeProvider)
    {
        _authenticationStateProvider = authenticationStateProvider;
        _sessionStore = sessionStore;
        _monitor = monitor;
        _timeProvider = timeProvider;
    }

    #endregion // Constructors

    #region Events

    /// <summary>
    /// Raised once when the page's session has ended
    /// </summary>
    public event EventHandler? Ended;

    #endregion // Events

    #region Properties

    /// <summary>
    /// Key of the session the page was opened under
    /// </summary>
    public string? SessionKey { get; private set; }

    /// <summary>
    /// Indicates whether the page's session has ended
    /// </summary>
    public bool IsEnded { get; private set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// End the page
    /// </summary>
    public void EndPage()
    {
        lock (_lock)
        {
            if (IsEnded)
            {
                return;
            }

            IsEnded = true;

            StopWatching();

            if (_isDisposed)
            {
                return;
            }
        }

        // Outside the lock: a subscriber may dispose the page's parts
        Ended?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// End the page when its session has expired
    /// </summary>
    private void EndWhenExpired()
    {
        if (_timeProvider.GetUtcNow() >= _expiresAt)
        {
            EndPage();
        }
    }

    /// <summary>
    /// Stop the timer and the registration at the monitor
    /// </summary>
    private void StopWatching()
    {
        _timer?.Dispose();
        _timer = null;
        _watch?.Dispose();
        _watch = null;
    }

    /// <summary>
    /// Check the user of a new connection
    /// </summary>
    /// <param name="authenticationState">Authentication state</param>
    private void OnAuthenticationStateChanged(Task<AuthenticationState> authenticationState)
    {
        _ = EndForOtherSessionAsync(authenticationState);
    }

    /// <summary>
    /// End the page when its user belongs to another session, or to none
    /// </summary>
    /// <param name="authenticationState">Authentication state</param>
    /// <returns>Task</returns>
    private async Task EndForOtherSessionAsync(Task<AuthenticationState> authenticationState)
    {
        var state = await authenticationState.ConfigureAwait(false);

        if (state.User.FindFirst(SignInDefaults.SessionKeyClaim)?.Value != SessionKey)
        {
            EndPage();
        }
    }

    #endregion // Methods

    #region CircuitHandler

    /// <inheritdoc/>
    public override async Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        var state = await _authenticationStateProvider.GetAuthenticationStateAsync()
                                                      .ConfigureAwait(false);

        SessionKey = state.User.FindFirst(SignInDefaults.SessionKeyClaim)?.Value;
        _authenticationStateProvider.AuthenticationStateChanged += OnAuthenticationStateChanged;

        if (SessionKey is null)
        {
            EndPage();

            return;
        }

        // Watch first, so no sign-out can fall between the read and the registration
        _watch = _monitor.Watch(SessionKey, EndPage);

        AuthenticationTicket? ticket = null;

        try
        {
            ticket = await _sessionStore.RetrieveAsync(SessionKey, null!, cancellationToken)
                                        .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Without the read the expiry stays unknown, which ends the page
        }

        _expiresAt = ticket?.Properties.ExpiresUtc;

        if (_expiresAt is null)
        {
            EndPage();

            return;
        }

        lock (_lock)
        {
            if (IsEnded == false && _isDisposed == false)
            {
                _timer = _timeProvider.CreateTimer(_ => EndWhenExpired(), null, _expiryCheckInterval, _expiryCheckInterval);
            }
        }
    }

    /// <inheritdoc/>
    public override Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        EndWhenExpired();

        // Only a failure makes the platform terminate the page and refuse the connection
        return IsEnded ? Task.FromException(new InvalidOperationException(EndedMessage)) : Task.CompletedTask;
    }

    /// <inheritdoc/>
    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(Func<CircuitInboundActivityContext, Task> next)
    {
        return context =>
               {
                   EndWhenExpired();

                   return IsEnded ? Task.CompletedTask : next(context);
               };
    }

    #endregion // CircuitHandler

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _authenticationStateProvider.AuthenticationStateChanged -= OnAuthenticationStateChanged;

        lock (_lock)
        {
            _isDisposed = true;

            StopWatching();
        }
    }

    #endregion // IDisposable
}