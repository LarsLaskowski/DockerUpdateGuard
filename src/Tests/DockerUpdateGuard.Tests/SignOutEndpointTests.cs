using DockerUpdateGuard.SignIn;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="SignOutEndpoint"/>
/// </summary>
[TestClass]
public class SignOutEndpointTests
{
    #region Properties

    /// <summary>
    /// Test context providing information about and functionality for the current test run
    /// </summary>
    public TestContext TestContext { get; set; }

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Assert that no session is stored any more
    /// </summary>
    /// <param name="harness">Application</param>
    /// <returns>Task</returns>
    private static async Task AssertNoStoredSessionAsync(SignInHarness harness)
    {
        Assert.IsEmpty(await harness.GetStoredSessionsAsync(), "The sign-out must delete the stored session");
    }

    /// <summary>
    /// Assert that the session has ended in the database and for the browser
    /// </summary>
    /// <param name="harness">Application</param>
    /// <param name="browser">Browser that signed out</param>
    /// <returns>Task</returns>
    private static async Task AssertSessionEndedAsync(SignInHarness harness, SignInBrowser browser)
    {
        var page = await browser.GetAsync(SignInHarness.UserPath);

        Assert.AreEqual(StatusCodes.Status302Found, page.StatusCode, "The next page must need a sign-in");
        await AssertNoStoredSessionAsync(harness);
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify a sign-out request without a token, or with the token of a page another user opened, is refused and the session stays
    /// </summary>
    /// <param name="usesTokenOfOtherUser">Does the request carry the token of another user?</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow(false)]
    [DataRow(true)]
    public async Task SignOutEndpointWithoutValidTokenAnswers400AndKeepsSessionAsync(bool usesTokenOfOtherUser)
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();

            var formTokenOfAlice = await browser.GetFormTokenAsync();

            await browser.SignOutAsync(formTokenOfAlice);

            harness.Provider.IdTokenClaims = new Dictionary<string, object>
                                             {
                                                 ["sub"] = "bob-id",
                                             };

            await browser.SignInSuccessfullyAsync();

            var response = await (usesTokenOfOtherUser ? browser.SignOutAsync(formTokenOfAlice) : browser.PostAsync(SignInDefaults.SignOutPath));
            var page = await browser.GetAsync(SignInHarness.UserPath);

            Assert.AreEqual(StatusCodes.Status400BadRequest, response.StatusCode, "Another site must not be able to sign a user out");
            Assert.AreEqual("bob-id", page.Body, "The session must stay valid");
        }
    }

    /// <summary>
    /// Verify no GET request ends a session, neither at the sign-out address nor at the platform's remote sign-out address
    /// </summary>
    /// <param name="address">Requested address</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow("/sign-out")]
    [DataRow("/signout-oidc")]
    [DataRow("/signout-oidc?iss=https%3A%2F%2Fprovider.example%2Frealm")]
    public async Task SignOutEndpointGetRequestKeepsSessionAsync(string address)
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();
            await browser.GetAsync(address);

            var page = await browser.GetAsync(SignInHarness.UserPath);

            Assert.AreEqual(StatusCodes.Status200OK, page.StatusCode, "An image on another site must not be able to sign a user out");
        }
    }

    /// <summary>
    /// Verify the browser goes to the provider's end-session page with the ID token and comes back to the callback
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task SignOutEndpointKnownEndpointRedirectsWithIdTokenAsync()
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();

            var response = await browser.SignOutAsync();

            Assert.AreEqual(StatusCodes.Status302Found, response.StatusCode, "The browser must be sent on");
            Assert.AreEqual(harness.Provider.EndSessionEndpoint, response.LocationWithoutQuery, "The provider's session must be ended too");
            Assert.AreEqual(harness.Provider.LastIdToken, response.GetLocationParameter("id_token_hint"), "The ID token spares the user a confirmation");
            Assert.AreEqual("http://dug.example.lan/signout-callback-oidc", response.GetLocationParameter("post_logout_redirect_uri"), "The documented callback must be used");
            await AssertSessionEndedAsync(harness, browser);
        }
    }

    /// <summary>
    /// Verify the session has ended although the known provider is down
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task SignOutEndpointProviderDownWithKnownEndpointEndsSessionAsync()
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();

            harness.Provider.Availability = ProviderAvailability.Down;

            var response = await browser.SignOutAsync();

            Assert.AreEqual(harness.Provider.EndSessionEndpoint, response.LocationWithoutQuery, "The known endpoint must still be used");
            await AssertSessionEndedAsync(harness, browser);
        }
    }

    /// <summary>
    /// Verify the sign-out ends on its own page when the provider has no end-session page
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task SignOutEndpointWithoutEndSessionEndpointShowsSignedOutAsync()
    {
        var provider = new OpenIdProviderStub
                       {
                           EndSessionEndpoint = null,
                       };
        var harness = new SignInHarness(provider);

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();

            var response = await browser.SignOutAsync();

            Assert.AreEqual("/signed-out", response.Location, "The sign-out must end on its own page");
            await AssertSessionEndedAsync(harness, browser);
        }
    }

    /// <summary>
    /// Verify a sign-out after a restart, when the provider's metadata cannot be loaded, ends on its own page within 15 seconds
    /// </summary>
    /// <param name="availabilityName">How the provider treats requests</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    [DataRow(nameof(ProviderAvailability.Down))]
    [DataRow(nameof(ProviderAvailability.Silent))]
    public async Task SignOutEndpointWithoutMetadataShowsSignedOutInTimeAsync(string availabilityName)
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();

            harness.Provider.Availability = Enum.Parse<ProviderAvailability>(availabilityName);

            await harness.StartAsync(TestContext.CancellationToken);

            var formToken = await browser.GetFormTokenAsync();
            var response = await harness.CompleteDespiteSilentProviderAsync(browser.SignOutAsync(formToken));

            Assert.AreEqual("/signed-out", response.Location, "The user must not wait longer for a provider that does not answer");
            await AssertNoStoredSessionAsync(harness);
        }
    }

    /// <summary>
    /// Verify a sign-out from a page whose session has already ended leads to the sign-out page instead of an error
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task SignOutEndpointEndedSessionShowsSignedOutAsync()
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();

            var formTokenOfOtherTab = await browser.GetFormTokenAsync();

            await browser.SignOutAsync();

            var response = await browser.SignOutAsync(formTokenOfOtherTab);

            Assert.AreEqual(StatusCodes.Status302Found, response.StatusCode, "Without a session the token of the page is not checked");
            Assert.AreEqual("/signed-out", response.Location, "The user is signed out already and must see that");
        }
    }

    /// <summary>
    /// Verify an ID token too long for the address is left out and the client id sent instead
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task SignOutEndpointLongIdTokenSendsClientIdAsync()
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);
            harness.Provider.AddManyGroups();

            var browser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();

            var response = await browser.SignOutAsync();

            Assert.AreEqual(harness.Provider.EndSessionEndpoint, response.LocationWithoutQuery, "The provider's session must be ended too");
            Assert.AreEqual(string.Empty, response.GetLocationParameter("id_token_hint"), "The token would not fit a proxy's buffer");
            Assert.AreEqual(OpenIdProviderStub.ClientId, response.GetLocationParameter("client_id"), "The provider must learn which client asks");
            Assert.IsLessThan(4096, response.HeaderLength, "A proxy with a buffer of 4 KB must be able to pass the answer on");
            await AssertSessionEndedAsync(harness, browser);
        }
    }

    /// <summary>
    /// Verify the ID token is sent neither to a plain HTTP nor to a malformed end-session address, and does not reach the log
    /// </summary>
    /// <param name="endpoint">End-session endpoint of the provider with an HTTPS authority</param>
    /// <param name="allowInsecureHttp">Value of the opt-in for plain HTTP</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    [DataRow("http://provider.example/realm/logout", "false")]
    [DataRow("http://provider.example/realm/logout", "true")]
    [DataRow("https://provider.example/realm/log out", "false")]
    [DataRow("https://provider.example/{x}/logout", "false")]
    public async Task SignOutEndpointUnsafeEndpointSendsClientIdAsync(string endpoint, string allowInsecureHttp)
    {
        var provider = new OpenIdProviderStub
                       {
                           EndSessionEndpoint = endpoint,
                       };
        var harness = new SignInHarness(provider, ("DockerUpdateGuard:Authentication:AllowInsecureHttp", allowInsecureHttp));

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();

            var response = await browser.SignOutAsync();

            Assert.AreEqual(OpenIdProviderStub.ClientId, response.GetLocationParameter("client_id"), "The provider must learn which client asks");
            Assert.DoesNotContain(provider.LastIdToken, response.Location, "The token must not travel unencrypted or to an address nobody can read");
            Assert.DoesNotContain(provider.LastIdToken, harness.Logs.Text, "The token must not reach the log");
            await AssertSessionEndedAsync(harness, browser);
        }
    }

    /// <summary>
    /// Verify the ID token goes along to a plain HTTP address when the operator runs the whole provider over plain HTTP
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task SignOutEndpointPlainHttpAuthoritySendsIdTokenAsync()
    {
        var harness = new SignInHarness(new OpenIdProviderStub("http://provider.example/realm"), ("DockerUpdateGuard:Authentication:AllowInsecureHttp", "true"));

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();

            var response = await browser.SignOutAsync();

            Assert.AreEqual(harness.Provider.EndSessionEndpoint, response.LocationWithoutQuery, "The provider's session must be ended too");
            Assert.AreEqual(harness.Provider.LastIdToken, response.GetLocationParameter("id_token_hint"), "The operator accepted plain HTTP for the provider");
        }
    }

    /// <summary>
    /// Verify a sign-out the database prevents shows the error page and keeps the session, while a failed removal still ends the open pages
    /// </summary>
    /// <param name="faultName">Fault of the database</param>
    /// <param name="expectedEndedPages">Expected number of ended pages</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    [DataRow(nameof(SessionDatabaseFault.ReadFails), 0)]
    [DataRow(nameof(SessionDatabaseFault.RemovalFails), 1)]
    public async Task SignOutEndpointFailingDatabaseShowsErrorAndKeepsSessionAsync(string faultName, int expectedEndedPages)
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();

            var formToken = await browser.GetFormTokenAsync();
            var session = Assert.ContainsSingle(await harness.GetStoredSessionsAsync(), "The sign-in must store its session");
            var endedPages = 0;

            using (harness.Services.GetRequiredService<SignInSessionMonitor>().Watch(session.Key, () => endedPages++))
            {
                harness.SessionDatabase.Fault = Enum.Parse<SessionDatabaseFault>(faultName);

                var answer = await browser.FollowAsync(await browser.SignOutAsync(formToken));

                harness.SessionDatabase.Fault = SessionDatabaseFault.None;

                var page = await browser.GetAsync(SignInHarness.UserPath);

                Assert.Contains("Unexpected error", answer.Body, "The page must not claim a sign-out that did not happen");
                Assert.IsGreaterThan(0, harness.Logs.Count(1015), "The operator must learn that the database failed");
                Assert.AreEqual(expectedEndedPages, endedPages, "Open pages must end exactly when a removal was attempted, which may have been committed");
                Assert.AreEqual(StatusCodes.Status200OK, page.StatusCode, "The session is still stored, so it must work with the database again");
            }
        }
    }

    /// <summary>
    /// Verify the provider's callback after a sign-out always leads to the sign-out page, whatever state it carries
    /// </summary>
    /// <param name="stateSuffix">What replaces the state of the callback, or null to keep it</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("?state=forged")]
    public async Task SignOutEndpointCallbackShowsSignedOutAsync(string? stateSuffix)
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();

            var signOut = await browser.SignOutAsync();
            var callbackAddress = stateSuffix is null ? harness.Provider.EndSession(signOut.Location) : $"/signout-callback-oidc{stateSuffix}";

            var callback = await browser.GetAsync(callbackAddress);
            var page = await browser.FollowAsync(callback);

            Assert.AreEqual("/signed-out", callback.Location, "The sign-out must end on its page");
            Assert.Contains("You are signed out of DockerUpdateGuard. You may still be signed in at your identity provider.", page.Body, "The page must confirm the sign-out");
        }
    }

    #endregion // Methods
}