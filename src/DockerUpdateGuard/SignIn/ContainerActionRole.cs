using System.Security.Claims;

using DockerUpdateGuard.Configuration;

namespace DockerUpdateGuard.SignIn;

/// <summary>
/// Rule for the role that container actions require
/// </summary>
public static class ContainerActionRole
{
    #region Const fields

    /// <summary>
    /// Name of the authentication property that says the ID token granted the role
    /// </summary>
    public const string GrantedProperty = "DockerUpdateGuard.ContainerActionRole.Granted";

    #endregion // Const fields

    #region Methods

    /// <summary>
    /// Check whether the claims of the ID token grant the role
    /// </summary>
    /// <param name="idTokenClaims">Claims of the ID token</param>
    /// <param name="settings">Sign-in settings</param>
    /// <returns>True if the role is granted</returns>
    public static bool IsGranted(IEnumerable<Claim> idTokenClaims, SignInOptions settings)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    /// <summary>
    /// Record in the user of a session that the role was granted under the given settings
    /// </summary>
    /// <param name="user">User of the session</param>
    /// <param name="settings">Sign-in settings</param>
    public static void Attach(ClaimsPrincipal user, SignInOptions settings)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    /// <summary>
    /// Check whether the user of a session proves the role under the given settings
    /// </summary>
    /// <param name="user">User of the session</param>
    /// <param name="settings">Sign-in settings</param>
    /// <returns>True if the role is proven</returns>
    public static bool IsProven(ClaimsPrincipal user, SignInOptions settings)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Methods
}