namespace DockerUpdateGuard.SignIn;

/// <summary>
/// Names and paths of the sign-in
/// </summary>
public static class SignInDefaults
{
    #region Const fields

    /// <summary>
    /// Authentication scheme of the session cookie
    /// </summary>
    public const string SessionScheme = "DockerUpdateGuard.Session";

    /// <summary>
    /// Authentication scheme of the OpenID Connect provider
    /// </summary>
    public const string ProviderScheme = "DockerUpdateGuard.Provider";

    /// <summary>
    /// Claim type that carries the session key of a signed-in user
    /// </summary>
    public const string SessionKeyClaim = "DockerUpdateGuard.SessionKey";

    /// <summary>
    /// Path of the sign-out request
    /// </summary>
    public const string SignOutPath = "/sign-out";

    /// <summary>
    /// Path of the page shown after the sign-out
    /// </summary>
    public const string SignedOutPath = "/signed-out";

    #endregion // Const fields
}