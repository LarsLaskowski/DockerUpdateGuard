namespace DockerUpdateGuard.SignIn;

/// <summary>
/// Service registration of the sign-in
/// </summary>
public static class SignInServiceCollectionExtensions
{
    #region Methods

    /// <summary>
    /// Register the sign-in at an OpenID Connect provider
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <returns>Returns the service collection</returns>
    public static IServiceCollection AddDockerUpdateGuardSignIn(this IServiceCollection services)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Methods
}