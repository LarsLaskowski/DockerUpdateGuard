namespace DockerUpdateGuard.SignIn;

/// <summary>
/// Ends the session on request of the user
/// </summary>
public static class SignOutEndpoint
{
    #region Methods

    /// <summary>
    /// Handle a sign-out request
    /// </summary>
    /// <param name="context">Request</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public static Task HandleAsync(HttpContext context)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Methods
}