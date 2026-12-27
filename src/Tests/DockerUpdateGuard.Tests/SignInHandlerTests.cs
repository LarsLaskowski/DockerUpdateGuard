using System.Text.Json;

using DockerUpdateGuard.SignIn;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.AspNetCore.Http;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="SignInHandler"/>
/// </summary>
[TestClass]
public class SignInHandlerTests
{
    #region Constants

    /// <summary>
    /// Key of the setting that names the claim with the roles
    /// </summary>
    private const string RoleClaimTypeKey = "DockerUpdateGuard:Authentication:RoleClaimType";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Test context providing information about and functionality for the current test run
    /// </summary>
    public TestContext TestContext { get; set; }

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Create the ID token claims of a user
    /// </summary>
    /// <param name="nameClaim">Name claim beside the subject, or null without one</param>
    /// <param name="name">Value of the name claim</param>
    /// <returns>Claims</returns>
    private static Dictionary<string, object> CreateClaims(string? nameClaim, string name)
    {
        var claims = new Dictionary<string, object>
                     {
                         ["sub"] = "alice-id",
                     };

        if (nameClaim is not null)
        {
            claims[nameClaim] = name;
        }

        return claims;
    }

    /// <summary>
    /// Start a sign-in and prepare a callback that must fail
    /// </summary>
    /// <param name="harness">Application</param>
    /// <param name="browser">Browser</param>
    /// <param name="failure">Reason of the failure</param>
    /// <returns>Address of the callback</returns>
    private static async Task<string> CreateFailingCallbackAsync(SignInHarness harness, SignInBrowser browser, CallbackFailure failure)
    {
        var challenge = await browser.GetAsync("/");

        if (failure == CallbackFailure.Denied)
        {
            return harness.Provider.Deny(challenge.Location);
        }

        var callbackAddress = harness.Provider.Authorize(challenge.Location);

        switch (failure)
        {
            case CallbackFailure.ForgedState:
                {
                    callbackAddress = callbackAddress.Replace(challenge.GetLocationParameter("state"), "forged", StringComparison.Ordinal);
                }
                break;

            case CallbackFailure.Replayed:
                {
                    await browser.GetAsync(callbackAddress);
                }
                break;

            case CallbackFailure.RejectedSecret:
                {
                    harness.Provider.RejectsClientSecret = true;
                }
                break;

            case CallbackFailure.Expired:
                {
                    harness.Clock.Advance(TimeSpan.FromHours(1));
                }
                break;

            case CallbackFailure.MetadataUnloadable:
                {
                    await harness.StartAsync(harness.CancellationToken);
                    harness.Provider.Availability = ProviderAvailability.Down;
                }
                break;
        }

        return callbackAddress;
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify the user name comes from the UserInfo endpoint when the ID token lacks the preferred claim
    /// </summary>
    /// <param name="idTokenClaim">Name claim of the ID token beside the subject, or null without one</param>
    /// <param name="userInfoClaim">Name claim UserInfo adds</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow(null, "preferred_username")]
    [DataRow(null, "name")]
    [DataRow("name", "preferred_username")]
    public async Task SignInHandlerUserInfoSuppliesMissingNameAsync(string? idTokenClaim, string userInfoClaim)
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);
            harness.Provider.IdTokenClaims = CreateClaims(idTokenClaim, "Name of the ID token");
            harness.Provider.UserInfoClaims[userInfoClaim] = "Name of UserInfo";

            var browser = harness.CreateBrowser();

            await browser.SignInAsync();

            var user = await browser.GetAsync(SignInHarness.UserPath);

            Assert.AreEqual("Name of UserInfo", user.Body, "A provider may offer the name at UserInfo only");
        }
    }

    /// <summary>
    /// Verify a UserInfo endpoint that is missing, fails, answers nonsense or never answers costs the user nothing but its name
    /// </summary>
    /// <param name="answerName">Answer of the UserInfo endpoint</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow(nameof(UserInfoAnswer.NoEndpoint))]
    [DataRow(nameof(UserInfoAnswer.ServerError))]
    [DataRow(nameof(UserInfoAnswer.OtherSubject))]
    [DataRow(nameof(UserInfoAnswer.WebPage))]
    [DataRow(nameof(UserInfoAnswer.JsonArray))]
    [DataRow(nameof(UserInfoAnswer.Silent))]
    public async Task SignInHandlerUnusableUserInfoKeepsIdTokenNameAsync(string answerName)
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);
            harness.Provider.UserInfoAnswer = Enum.Parse<UserInfoAnswer>(answerName);
            harness.Provider.IdTokenClaims = CreateClaims("name", "Name of the ID token");
            harness.Provider.UserInfoClaims["preferred_username"] = "Name of UserInfo";

            var browser = harness.CreateBrowser();

            var callback = await harness.CompleteDespiteSilentProviderAsync(browser.SignInAsync());
            var user = await browser.GetAsync(SignInHarness.UserPath);

            Assert.AreEqual("/", callback.Location, "The sign-in must succeed");
            Assert.AreEqual("Name of the ID token", user.Body, "The name of the ID token must be kept");
            Assert.HasCount(1, await harness.GetStoredSessionsAsync(), "The session must be stored although UserInfo used up its time");
        }
    }

    /// <summary>
    /// Verify the ID token's claim of the configured name grants the role, as a single string and as an entry of a list
    /// </summary>
    /// <param name="roleClaimType">Configured name of the claim</param>
    /// <param name="claimValueJson">Value of the claim in the ID token</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    [DataRow("roles", """ "ops" """)]
    [DataRow("roles", """ ["dev", "ops"] """)]
    [DataRow("roles", """ [5, null, { "name": "dev" }, ["dev"], "ops", true] """)]
    [DataRow("https://example.org/roles", """ ["ops"] """)]
    [DataRow("email", """ "ops" """)]
    public async Task SignInHandlerRoleComesFromIdTokenAsync(string roleClaimType, string claimValueJson)
    {
        var harness = new SignInHarness(new OpenIdProviderStub(), (RoleClaimTypeKey, roleClaimType));

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);
            harness.Provider.IdTokenClaims[roleClaimType] = JsonSerializer.Deserialize<JsonElement>(claimValueJson);

            var browser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();

            var role = await browser.GetAsync(SignInHarness.RolePath);

            Assert.AreEqual(SignInHarness.RoleGranted, role.Body, "A user whose ID token carries the role must have it");
        }
    }

    /// <summary>
    /// Verify a role that only the UserInfo endpoint reports does not count, although the rest of its answer is used
    /// </summary>
    /// <param name="roleClaimType">Configured name of the claim</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    [DataRow("roles")]
    [DataRow("email")]
    public async Task SignInHandlerRoleOfUserInfoDoesNotCountAsync(string roleClaimType)
    {
        var harness = new SignInHarness(new OpenIdProviderStub(), (RoleClaimTypeKey, roleClaimType));

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);
            harness.Provider.IdTokenClaims = CreateClaims(null, string.Empty);
            harness.Provider.UserInfoClaims["preferred_username"] = "Name of UserInfo";
            harness.Provider.UserInfoClaims[roleClaimType] = SignInHarness.ContainerActionRoleName;

            var browser = harness.CreateBrowser();

            await browser.SignInAsync();

            var user = await browser.GetAsync(SignInHarness.UserPath);
            var role = await browser.GetAsync(SignInHarness.RolePath);

            Assert.AreEqual("Name of UserInfo", user.Body, "The answer of UserInfo must have been used for the test to mean anything");
            Assert.AreEqual(SignInHarness.RoleDenied, role.Body, "Only the ID token may grant the role");
        }
    }

    /// <summary>
    /// Verify the application starts and runs its jobs while the provider is unreachable, shows the error page, and signs in after the provider's return
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC11")]
    public async Task SignInHandlerUnreachableProviderShowsErrorThenRecoversAsync()
    {
        var provider = new OpenIdProviderStub
                       {
                           Availability = ProviderAvailability.Down,
                       };
        var harness = new SignInHarness(provider)
                      {
                          RunsCleanupJob = true,
                      };

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var isJobRunning = await harness.Clock.WaitForTimerAsync(TimeSpan.FromMinutes(720));
            var browser = harness.CreateBrowser();
            var attempt = await browser.GetAsync("/");
            var errorPage = await browser.GetAsync("/error");

            provider.Availability = ProviderAvailability.Up;

            var nextAttempt = await browser.SignInAsync();
            var user = await browser.GetAsync(SignInHarness.UserPath);

            Assert.IsTrue(isJobRunning, "The background jobs must not depend on the provider");
            Assert.AreEqual("/error", attempt.Location, "The user must see the error page");
            Assert.Contains("Unexpected error", errorPage.Body, "The error page must show its message");
            Assert.IsGreaterThan(0, harness.Logs.Count(1013), "The operator must learn that the provider is not usable");
            Assert.AreEqual("/", nextAttempt.Location, "The next attempt must work without a restart");
            Assert.AreEqual("alice", user.Body, "The user must be signed in");
        }
    }

    /// <summary>
    /// Verify a provider that never answers leads to the error page within 15 seconds
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC11")]
    public async Task SignInHandlerSilentProviderShowsErrorInTimeAsync()
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);
            harness.Provider.Availability = ProviderAvailability.Silent;

            var response = await harness.CompleteDespiteSilentProviderAsync(harness.CreateBrowser().GetAsync("/"));

            Assert.AreEqual("/error", response.Location, "The user must not wait longer for a provider that drops all packets");
            Assert.IsGreaterThan(0, harness.Logs.Count(1013), "The operator must learn that the provider is not usable");
        }
    }

    /// <summary>
    /// Verify the signing keys are not fetched over plain HTTP under an HTTPS authority, even with the opt-in for plain HTTP
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC11")]
    public async Task SignInHandlerPlainHttpKeyAddressUnderHttpsIsRejectedAsync()
    {
        var harness = new SignInHarness(new OpenIdProviderStub(), ("DockerUpdateGuard:Authentication:AllowInsecureHttp", "true"));

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);
            harness.Provider.JwksUri = "http://provider.example/realm/keys";

            var response = await harness.CreateBrowser().GetAsync("/");

            Assert.AreEqual("/error", response.Location, "Keys from an unencrypted connection could be anyone's");
            Assert.IsEmpty(harness.Provider.RequestedAddresses.Where(address => address.Scheme == Uri.UriSchemeHttp), "The keys must not even be requested");
        }
    }

    /// <summary>
    /// Verify a sign-in that fails after the provider was reached shows the error page without detail, creates no session and is logged
    /// </summary>
    /// <param name="failureName">Reason of the failure</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC12")]
    [DataRow(nameof(CallbackFailure.Denied))]
    [DataRow(nameof(CallbackFailure.ForgedState))]
    [DataRow(nameof(CallbackFailure.Replayed))]
    [DataRow(nameof(CallbackFailure.RejectedSecret))]
    [DataRow(nameof(CallbackFailure.Expired))]
    [DataRow(nameof(CallbackFailure.MetadataUnloadable))]
    public async Task SignInHandlerFailedCallbackShowsErrorWithoutSessionAsync(string failureName)
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();
            var callbackAddress = await CreateFailingCallbackAsync(harness, browser, Enum.Parse<CallbackFailure>(failureName));
            var sessionsBefore = await harness.GetStoredSessionsAsync();

            var callback = await browser.GetAsync(callbackAddress);
            var errorPage = await browser.FollowAsync(callback);
            var sessionsAfter = await harness.GetStoredSessionsAsync();

            Assert.AreEqual("/error", callback.Location, "The user must see the error page");
            Assert.AreEqual(StatusCodes.Status200OK, errorPage.StatusCode, "The error page must be open");
            Assert.Contains("Unexpected error", errorPage.Body, "The error page must show its message");
            Assert.DoesNotContain("access_denied", errorPage.Body, "The page must not show the provider's error");
            Assert.DoesNotContain("invalid_client", errorPage.Body, "The page must not show the provider's error");
            Assert.IsEmpty(callback.GetNewCookies("DockerUpdateGuard.Session"), "A failed sign-in must not set a session cookie");
            Assert.AreSequenceEqual(sessionsBefore.Select(session => session.Key), sessionsAfter.Select(session => session.Key), "A failed sign-in must not store a session");
            Assert.AreEqual(1, harness.Logs.Count(1012), "The operator must learn why the sign-in failed");
        }
    }

    #endregion // Methods
}