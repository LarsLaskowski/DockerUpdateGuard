using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace DockerUpdateGuard.SignIn;

/// <summary>
/// Binds an open page to the session it was opened under
/// </summary>
public sealed class CircuitSession : CircuitHandler, IDisposable
{
    #region Const fields

    // Skeleton: removed with the implementation

    /// <summary>
    /// Message of the members that are not implemented yet
    /// </summary>
    private const string NotImplementedMessage = "Skeleton: not implemented";

    #endregion // Const fields

    #region Fields

#pragma warning disable S4487 // Skeleton: removed with the implementation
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
#pragma warning restore S4487 // Skeleton: removed with the implementation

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

#pragma warning disable CS0067, S3264 // Skeleton: removed with the implementation
    /// <summary>
    /// Raised once when the page's session has ended
    /// </summary>
    public event EventHandler? Ended;
#pragma warning restore CS0067, S3264 // Skeleton: removed with the implementation

    #endregion // Events

    #region Properties

#pragma warning disable S2325 // Skeleton: removed with the implementation
    /// <summary>
    /// Key of the session the page was opened under
    /// </summary>
    public string? SessionKey => throw new InvalidOperationException(NotImplementedMessage);

    /// <summary>
    /// Indicates whether the page's session has ended
    /// </summary>
    public bool IsEnded => throw new InvalidOperationException(NotImplementedMessage);
#pragma warning restore S2325 // Skeleton: removed with the implementation

    #endregion // Properties

    #region Methods

#pragma warning disable S2325 // Skeleton: removed with the implementation
    /// <summary>
    /// End the page
    /// </summary>
    public void EndPage()
    {
        throw new InvalidOperationException(NotImplementedMessage);
    }
#pragma warning restore S2325 // Skeleton: removed with the implementation

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
    }

    #endregion // IDisposable
}