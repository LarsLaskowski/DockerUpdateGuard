namespace DockerUpdateGuard.SignIn;

/// <summary>
/// Registration of one open page at the <see cref="SignInSessionMonitor"/>
/// </summary>
public sealed class SignInSessionWatch : IDisposable
{
    #region Fields

    /// <summary>
    /// Removes the registration
    /// </summary>
    private readonly Action<SignInSessionWatch> _remove;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="sessionKey">Key of the watched session</param>
    /// <param name="ended">Called when the session ends</param>
    /// <param name="remove">Removes the registration</param>
    public SignInSessionWatch(string sessionKey, Action ended, Action<SignInSessionWatch> remove)
    {
        SessionKey = sessionKey;
        Ended = ended;
        _remove = remove;
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Key of the watched session
    /// </summary>
    public string SessionKey { get; }

    /// <summary>
    /// Called when the session ends
    /// </summary>
    public Action Ended { get; }

    #endregion // Properties

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _remove(this);
    }

    #endregion // IDisposable
}