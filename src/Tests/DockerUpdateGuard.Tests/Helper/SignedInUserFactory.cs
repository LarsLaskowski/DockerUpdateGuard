using System.Security.Claims;

using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.SignIn;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Creates the user of a session as the sign-in stores it
/// </summary>
internal static class SignedInUserFactory
{
    #region Methods

    /// <summary>
    /// Create the user of a session
    /// </summary>
    /// <param name="name">Name to show</param>
    /// <param name="provenUnder">Settings under which the ID token granted the role for container actions, or null for a user without the role</param>
    /// <returns>User</returns>
    public static ClaimsPrincipal Create(string name, SignInOptions? provenUnder = null)
    {
        var identity = new ClaimsIdentity([new Claim("sub", "subject-id"), new Claim("preferred_username", name)], "provider");
        var user = SignInPrincipal.Create(new ClaimsPrincipal(identity));

        if (provenUnder is not null)
        {
            ContainerActionRole.Attach(user, provenUnder);
        }

        return user;
    }

    #endregion // Methods
}