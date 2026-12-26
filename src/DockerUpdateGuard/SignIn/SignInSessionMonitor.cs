namespace DockerUpdateGuard.SignIn;

/// <summary>
/// Tells open pages that their session has ended
/// </summary>
public class SignInSessionMonitor
{
    #region Fields

    /// <summary>
    /// Guard of the registrations
    /// </summary>
    private readonly Lock _lock = new();

    /// <summary>
    /// Registrations of the open pages
    /// </summary>
    private readonly List<SignInSessionWatch> _watches = [];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Watch a session for its end
    /// </summary>
    /// <param name="sessionKey">Key of the session</param>
    /// <param name="ended">Called when the session ends</param>
    /// <returns>Registration that stops watching when disposed</returns>
    public IDisposable Watch(string sessionKey, Action ended)
    {
        var watch = new SignInSessionWatch(sessionKey, ended, Remove);

        lock (_lock)
        {
            _watches.Add(watch);
        }

        return watch;
    }

    /// <summary>
    /// Report the end of a session
    /// </summary>
    /// <param name="sessionKey">Key of the session</param>
    public void End(string sessionKey)
    {
        List<SignInSessionWatch> ended;

        lock (_lock)
        {
            ended = [.. _watches.Where(watch => watch.SessionKey == sessionKey)];
        }

        // Outside the lock: a page may stop watching while it is told
        foreach (var watch in ended)
        {
            watch.Ended();
        }
    }

    /// <summary>
    /// Forget a registration
    /// </summary>
    /// <param name="watch">Registration</param>
    private void Remove(SignInSessionWatch watch)
    {
        lock (_lock)
        {
            _watches.Remove(watch);
        }
    }

    #endregion // Methods
}