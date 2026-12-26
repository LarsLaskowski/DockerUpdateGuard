using System.Security.Claims;

namespace DockerUpdateGuard.SignIn;

/// <summary>
/// User of a session
/// </summary>
public static class SignInPrincipal
{
    #region Methods

    /// <summary>
    /// Reduce the user of the provider to the subject and the name to show
    /// </summary>
    /// <param name="principal">User as delivered by the provider</param>
    /// <returns>Reduced user</returns>
    public static ClaimsPrincipal Create(ClaimsPrincipal principal)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Methods
}