using System.Security.Claims;
using System.Text;

using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.SignIn;

using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="ContainerActionRole"/>
/// </summary>
[TestClass]
public class ContainerActionRoleTests
{
    #region Static methods

    /// <summary>
    /// Read the claims of an ID token with the library the sign-in uses
    /// </summary>
    /// <param name="payloadJson">Payload of the token</param>
    /// <returns>Claims</returns>
    private static IEnumerable<Claim> ReadClaims(string payloadJson)
    {
        var header = WebEncoders.Base64UrlEncode("""{"alg":"none"}"""u8);
        var payload = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(payloadJson));

        return new JsonWebToken($"{header}.{payload}.").Claims;
    }

    /// <summary>
    /// Create sign-in settings
    /// </summary>
    /// <param name="roleClaimType">Name of the claim with the roles</param>
    /// <param name="role">Role required for container actions</param>
    /// <returns>Settings</returns>
    private static SignInOptions CreateSettings(string roleClaimType, string role)
    {
        return new SignInOptions
               {
                   Enabled = true,
                   RoleClaimType = roleClaimType,
                   ContainerActionRole = role,
               };
    }

    /// <summary>
    /// Create the user of a session whose ID token carried the role
    /// </summary>
    /// <param name="settings">Settings the role was granted under, or null for a session without a proof</param>
    /// <returns>User</returns>
    private static ClaimsPrincipal CreateSessionUser(SignInOptions? settings)
    {
        var identity = new ClaimsIdentity([new Claim("sub", "alice-id"), new Claim("roles", "ops")], "provider");
        var user = SignInPrincipal.Create(new ClaimsPrincipal(identity));

        if (settings is not null)
        {
            ContainerActionRole.Attach(user, settings);
        }

        return user;
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify only a string value of the claim with exactly the configured name grants the role, and only when it equals the role
    /// </summary>
    /// <param name="payloadJson">Payload of the ID token</param>
    /// <param name="roleClaimType">Configured name of the claim</param>
    /// <param name="role">Configured role</param>
    /// <param name="isGranted">Expected result</param>
    [TestMethod]
    [TestCategory("AC7")]
    [DataRow("""{"roles":"ops"}""", "roles", "ops", true)]
    [DataRow("""{"roles":["dev","ops"]}""", "roles", "ops", true)]
    [DataRow("""{"roles":[5,true,null,{"a":"b"},["dev"],"ops"]}""", "roles", "ops", true)]
    [DataRow("""{"roles":"ops admins"}""", "roles", "ops admins", true)]
    [DataRow("""{"roles":["5"]}""", "roles", "5", true)]
    [DataRow("""{"roles":"2026-01-01T00:00:00Z"}""", "roles", "2026-01-01T00:00:00Z", true)]
    [DataRow("""{"https://example.org/roles":["ops"]}""", "https://example.org/roles", "ops", true)]
    [DataRow("""{"realm_access.roles":"ops"}""", "realm_access.roles", "ops", true)]
    [DataRow("""{"sub":"alice-id"}""", "roles", "ops", false)]
    [DataRow("""{"roles":[]}""", "roles", "ops", false)]
    [DataRow("""{"groups":"ops"}""", "roles", "ops", false)]
    [DataRow("""{"Roles":"ops","roles":"dev"}""", "roles", "ops", false)]
    [DataRow("""{"realm_access":{"roles":["ops"]}}""", "realm_access.roles", "ops", false)]
    [DataRow("""{"roles":["Ops","OPS"]}""", "roles", "ops", false)]
    [DataRow("""{"roles":["devops","ops-admins"," ops","ops "]}""", "roles", "ops", false)]
    [DataRow("""{"roles":["ops"]}""", "roles", "ops ", false)]
    [DataRow("""{"roles":"dev ops"}""", "roles", "ops", false)]
    [DataRow("""{"roles":"dev,ops"}""", "roles", "ops", false)]
    [DataRow("""{"roles":5}""", "roles", "5", false)]
    [DataRow("""{"roles":["dev",5]}""", "roles", "5", false)]
    [DataRow("""{"roles":true}""", "roles", "true", false)]
    [DataRow("""{"roles":["dev",true]}""", "roles", "true", false)]
    [DataRow("""{"roles":null}""", "roles", "null", false)]
    [DataRow("""{"roles":{"a":"ops"}}""", "roles", """{"a":"ops"}""", false)]
    [DataRow("""{"roles":["dev",{"a":"ops"}]}""", "roles", """{"a":"ops"}""", false)]
    [DataRow("""{"roles":{"ops":"ops"}}""", "roles", "ops", false)]
    [DataRow("""{"roles":["dev",["ops"]]}""", "roles", "ops", false)]
    [DataRow("""{"roles":["dev",["ops"]]}""", "roles", """["ops"]""", false)]
    public void ContainerActionRoleIsGrantedOnlyByExactStringEntry(string payloadJson,
                                                                   string roleClaimType,
                                                                   string role,
                                                                   bool isGranted)
    {
        var result = ContainerActionRole.IsGranted(ReadClaims(payloadJson), CreateSettings(roleClaimType, role));

        Assert.AreEqual(isGranted, result, "Only a string entry of the literal claim that equals the role may grant it");
    }

    /// <summary>
    /// Verify the proof in a session counts only while both settings are the ones the role was granted under
    /// </summary>
    /// <param name="formerRoleClaimType">Name of the claim at the sign-in</param>
    /// <param name="formerRole">Role at the sign-in</param>
    /// <param name="isProven">Expected result under the present settings</param>
    [TestMethod]
    [TestCategory("AC8")]
    [DataRow("roles", "ops", true)]
    [DataRow("groups", "ops", false)]
    [DataRow("Roles", "ops", false)]
    [DataRow("roles", "dev", false)]
    [DataRow("roles", "Ops", false)]
    [DataRow("ops", "roles", false)]
    public void ContainerActionRoleIsProvenOnlyUnderCurrentSettings(string formerRoleClaimType, string formerRole, bool isProven)
    {
        var user = CreateSessionUser(CreateSettings(formerRoleClaimType, formerRole));

        var result = ContainerActionRole.IsProven(user, CreateSettings("roles", "ops"));

        Assert.AreEqual(isProven, result, "A proof made under other settings must not count");
    }

    /// <summary>
    /// Verify a session without a proof, such as one made before the role existed, has no role
    /// </summary>
    [TestMethod]
    [TestCategory("AC8")]
    public void ContainerActionRoleIsProvenWithoutProofReturnsFalse()
    {
        var user = CreateSessionUser(null);

        var result = ContainerActionRole.IsProven(user, CreateSettings("roles", "ops"));

        Assert.IsFalse(result, "A session that proves nothing must have no role");
    }

    #endregion // Methods
}