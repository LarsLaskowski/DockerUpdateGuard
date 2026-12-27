using System.Security.Claims;

namespace DockerUpdateGuard.SignIn;

/// <summary>
/// User of a session
/// </summary>
public static class SignInPrincipal
{
    #region Const fields

    /// <summary>
    /// Claim type of the immutable id of the user
    /// </summary>
    private const string SubjectClaim = "sub";

    /// <summary>
    /// Claim type of the name to show
    /// </summary>
    private const string NameClaim = "name";

    #endregion // Const fields

    #region Methods

    /// <summary>
    /// Reduce the user of the provider to the subject and the name to show
    /// </summary>
    /// <param name="principal">User as delivered by the provider</param>
    /// <returns>Reduced user</returns>
    public static ClaimsPrincipal Create(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        var subject = principal.FindFirst(SubjectClaim)?.Value ?? string.Empty;
        var name = FindValue(principal, "preferred_username") ?? FindValue(principal, NameClaim) ?? subject;
        var identity = new ClaimsIdentity([new Claim(SubjectClaim, subject), new Claim(NameClaim, name)],
                                          principal.Identity?.AuthenticationType,
                                          NameClaim,
                                          ClaimsIdentity.DefaultRoleClaimType);

        return new ClaimsPrincipal(identity);
    }

    /// <summary>
    /// Find the first value of a claim that is not blank
    /// </summary>
    /// <param name="principal">User</param>
    /// <param name="claimType">Claim type</param>
    /// <returns>Value, or null without one</returns>
    private static string? FindValue(ClaimsPrincipal principal, string claimType)
    {
        return principal.FindAll(claimType)
                        .Select(claim => claim.Value)
                        .FirstOrDefault(value => string.IsNullOrWhiteSpace(value) == false);
    }

    #endregion // Methods
}