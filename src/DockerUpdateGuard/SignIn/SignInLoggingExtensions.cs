namespace DockerUpdateGuard.SignIn;

/// <summary>
/// Source-generated logging contracts of the sign-in
/// </summary>
public static partial class SignInLoggingExtensions
{
    #region Methods

    /// <summary>
    /// Log that the provider is reached over plain HTTP
    /// </summary>
    /// <param name="logger">Logger</param>
    [LoggerMessage(EventId = 1011,
                   Level = LogLevel.Warning,
                   Message = "'DockerUpdateGuard:Authentication:Authority' uses http; the client secret and tokens travel unencrypted")]
    public static partial void SignInProviderUsesPlainHttp(this ILogger logger);

    /// <summary>
    /// Log that a sign-in failed
    /// </summary>
    /// <param name="logger">Logger</param>
    /// <param name="exception">Failure</param>
    [LoggerMessage(EventId = 1012,
                   Level = LogLevel.Warning,
                   Message = "Sign-in failed")]
    public static partial void SignInFailed(this ILogger logger, Exception? exception);

    /// <summary>
    /// Log that the provider cannot be used
    /// </summary>
    /// <param name="logger">Logger</param>
    /// <param name="exception">Failure</param>
    [LoggerMessage(EventId = 1013,
                   Level = LogLevel.Warning,
                   Message = "The sign-in provider is not usable")]
    public static partial void SignInProviderNotUsable(this ILogger logger, Exception? exception);

    /// <summary>
    /// Log that the UserInfo answer cannot be used
    /// </summary>
    /// <param name="logger">Logger</param>
    /// <param name="exception">Failure</param>
    [LoggerMessage(EventId = 1014,
                   Level = LogLevel.Warning,
                   Message = "The UserInfo answer of the sign-in provider is not usable; the name of the ID token is kept")]
    public static partial void SignInUserInfoNotUsable(this ILogger logger, Exception? exception);

    /// <summary>
    /// Log that a stored session cannot be read or removed
    /// </summary>
    /// <param name="logger">Logger</param>
    /// <param name="exception">Failure</param>
    [LoggerMessage(EventId = 1015,
                   Level = LogLevel.Warning,
                   Message = "The stored sign-in session cannot be read or removed")]
    public static partial void SignInSessionNotAccessible(this ILogger logger, Exception? exception);

    #endregion // Methods
}