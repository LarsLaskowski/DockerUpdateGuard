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

    /// <summary>
    /// Claim type under which a session records the name of the role claim at its sign-in
    /// </summary>
    private const string RoleClaimTypeProof = "DockerUpdateGuard.ContainerActionRole.ClaimType";

    /// <summary>
    /// Claim type under which a session records the role granted at its sign-in
    /// </summary>
    private const string RoleProof = "DockerUpdateGuard.ContainerActionRole.Role";

    #endregion // Const fields

    #region Static methods

    /// <summary>
    /// Check for a string claim, comparing type and value ordinally; the lookups of the platform by type name ignore case
    /// </summary>
    /// <param name="claims">Claims to search</param>
    /// <param name="type">Claim type</param>
    /// <param name="value">Claim value</param>
    /// <returns>True if there is such a claim</returns>
    private static bool HasStringClaim(IEnumerable<Claim> claims, string type, string value)
    {
        return claims.Any(claim => string.Equals(claim.Type, type, StringComparison.Ordinal)
                                   && string.Equals(claim.ValueType, ClaimValueTypes.String, StringComparison.Ordinal)
                                   && string.Equals(claim.Value, value, StringComparison.Ordinal));
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Check whether the claims of the ID token grant the role
    /// </summary>
    /// <param name="idTokenClaims">Claims of the ID token</param>
    /// <param name="settings">Sign-in settings</param>
    /// <returns>True if the role is granted</returns>
    public static bool IsGranted(IEnumerable<Claim> idTokenClaims, SignInOptions settings)
    {
        return HasStringClaim(idTokenClaims, settings.RoleClaimType, settings.ContainerActionRole);
    }

    /// <summary>
    /// Record in the user of a session that the role was granted under the given settings
    /// </summary>
    /// <param name="user">User of the session</param>
    /// <param name="settings">Sign-in settings</param>
    public static void Attach(ClaimsPrincipal user, SignInOptions settings)
    {
        var identity = (ClaimsIdentity)user.Identity!;

        identity.AddClaim(new Claim(RoleClaimTypeProof, settings.RoleClaimType));
        identity.AddClaim(new Claim(RoleProof, settings.ContainerActionRole));
    }

    /// <summary>
    /// Check whether the user of a session proves the role under the given settings
    /// </summary>
    /// <param name="user">User of the session</param>
    /// <param name="settings">Sign-in settings</param>
    /// <returns>True if the role is proven</returns>
    public static bool IsProven(ClaimsPrincipal user, SignInOptions settings)
    {
        return HasStringClaim(user.Claims, RoleClaimTypeProof, settings.RoleClaimType)
               && HasStringClaim(user.Claims, RoleProof, settings.ContainerActionRole);
    }

    #endregion // Methods
}