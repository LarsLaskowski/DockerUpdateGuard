namespace DockerUpdateGuard.SignIn;

/// <summary>
/// Tells open pages that their session has ended
/// </summary>
public class SignInSessionMonitor
{
    #region Methods

#pragma warning disable S2325 // Skeleton: removed with the implementation
    /// <summary>
    /// Watch a session for its end
    /// </summary>
    /// <param name="sessionKey">Key of the session</param>
    /// <param name="ended">Called when the session ends</param>
    /// <returns>Registration that stops watching when disposed</returns>
    public IDisposable Watch(string sessionKey, Action ended)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }
#pragma warning restore S2325 // Skeleton: removed with the implementation

#pragma warning disable S2325 // Skeleton: removed with the implementation
    /// <summary>
    /// Report the end of a session
    /// </summary>
    /// <param name="sessionKey">Key of the session</param>
    public void End(string sessionKey)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }
#pragma warning restore S2325 // Skeleton: removed with the implementation

    #endregion // Methods
}