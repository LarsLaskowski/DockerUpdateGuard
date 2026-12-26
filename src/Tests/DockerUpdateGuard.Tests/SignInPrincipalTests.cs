using System.Security.Claims;

using DockerUpdateGuard.SignIn;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="SignInPrincipal"/>
/// </summary>
[TestClass]
public class SignInPrincipalTests
{
    #region Static methods

    /// <summary>
    /// Create a user as the provider delivers it
    /// </summary>
    /// <param name="preferredUserName">Claim preferred_username, or null without it</param>
    /// <param name="name">Claim name, or null without it</param>
    /// <returns>User</returns>
    private static ClaimsPrincipal CreateProviderUser(string? preferredUserName, string? name)
    {
        var claims = new (string Type, string? Value)[]
                     {
                         ("groups", "administrators"),
                         ("name", name),
                         ("preferred_username", preferredUserName),
                         ("sub", "alice-id"),
                         ("email", "alice@example.org")
                     };

        return new ClaimsPrincipal(new ClaimsIdentity(claims.Where(claim => claim.Value is not null)
                                                            .Select(claim => new Claim(claim.Type, claim.Value!)),
                                                      "provider"));
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify the name is the first claim present in the order preferred_username, name, sub, and a blank claim counts as absent
    /// </summary>
    /// <param name="preferredUserName">Claim preferred_username, or null without it</param>
    /// <param name="name">Claim name, or null without it</param>
    /// <param name="expected">Name to show</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow("alice", "Alice Example", "alice")]
    [DataRow(null, "Alice Example", "Alice Example")]
    [DataRow("", "Alice Example", "Alice Example")]
    [DataRow("  ", "Alice Example", "Alice Example")]
    [DataRow("alice", null, "alice")]
    [DataRow(null, null, "alice-id")]
    [DataRow(" ", " ", "alice-id")]
    public void SignInPrincipalCreatePicksFirstPresentName(string? preferredUserName, string? name, string expected)
    {
        var principal = SignInPrincipal.Create(CreateProviderUser(preferredUserName, name));

        Assert.AreEqual(expected, principal.Identity?.Name, "The first present claim in the documented order must be the name");
        Assert.IsTrue(principal.Identity?.IsAuthenticated, "The reduced user must stay signed in");
        Assert.AreEqual("alice-id", principal.FindFirst("sub")?.Value, "The subject identifies the user and must be kept");
        Assert.IsEmpty(principal.Claims.Where(claim => claim.Value != "alice-id" && claim.Value != expected),
                       "No claim beside subject and name may be stored");
    }

    #endregion // Methods
}