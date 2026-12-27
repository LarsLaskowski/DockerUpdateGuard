using DockerUpdateGuard.SignIn;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="WebInterfaceExtensions"/>: sign-in, session and sign-out through the complete pipeline
/// </summary>
[TestClass]
public class WebInterfaceExtensionsSignInTests
{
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
    /// <param name="userName">User name</param>
    /// <returns>Claims</returns>
    private static Dictionary<string, object> CreateUser(string userName)
    {
        return new Dictionary<string, object>
               {
                   ["sub"] = $"{userName}-id",
                   ["preferred_username"] = userName,
               };
    }

    /// <summary>
    /// Create the settings that turn on tracing and, when asked for, a log level for everything
    /// </summary>
    /// <param name="logLevelName">Log level that replaces the shipped ones, or null</param>
    /// <returns>Settings</returns>
    private static (string Name, string Value)[] CreateTelemetrySettings(string? logLevelName)
    {
        return [
                   ("Telemetry:EnableTracing", "true"),
                   ("Logging:LogLevel:Default", logLevelName ?? nameof(LogLevel.Information)),
                   ("Logging:LogLevel:Microsoft.AspNetCore", logLevelName ?? nameof(LogLevel.Warning))
               ];
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify a second sign-in in the same browser gets a session of its own and ends the former one with its open pages
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task WebInterfaceExtensionsNewSignInEndsFormerSessionAsync()
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();
            var firstTab = await browser.GetAsync("/");
            var secondTab = await browser.GetAsync("/");

            await browser.GetAsync(harness.Provider.Authorize(firstTab.Location));

            var formerSession = Assert.ContainsSingle(await harness.GetStoredSessionsAsync(), "The first sign-in must store its session");
            var endedPages = 0;

            using (harness.Services.GetRequiredService<SignInSessionMonitor>().Watch(formerSession.Key, () => endedPages++))
            {
                harness.Provider.IdTokenClaims = CreateUser("bob");

                await browser.GetAsync(harness.Provider.Authorize(secondTab.Location));
            }

            var session = Assert.ContainsSingle(await harness.GetStoredSessionsAsync(), "Only the new session may be left");
            var user = await browser.GetAsync(SignInHarness.UserPath);

            Assert.AreNotEqual(formerSession.Key, session.Key, "Bob must not continue under the key alice's pages belong to");
            Assert.AreEqual(1, endedPages, "The pages opened as alice must end");
            Assert.AreEqual("bob", user.Body, "The browser must be signed in as bob");
        }
    }

    /// <summary>
    /// Verify a second sign-in shows the error page and stores no session while the database keeps the former one from being ended
    /// </summary>
    /// <param name="faultName">Fault of the database</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow(nameof(SessionDatabaseFault.ReadFails))]
    [DataRow(nameof(SessionDatabaseFault.RemovalFails))]
    public async Task WebInterfaceExtensionsNewSignInWithUnendableFormerSessionShowsErrorAsync(string faultName)
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();
            var firstTab = await browser.GetAsync("/");
            var secondTab = await browser.GetAsync("/");

            await browser.GetAsync(harness.Provider.Authorize(firstTab.Location));

            var formerSession = Assert.ContainsSingle(await harness.GetStoredSessionsAsync(), "The first sign-in must store its session");

            harness.Provider.IdTokenClaims = CreateUser("bob");
            harness.SessionDatabase.Fault = Enum.Parse<SessionDatabaseFault>(faultName);

            var callback = await browser.GetAsync(harness.Provider.Authorize(secondTab.Location));

            harness.SessionDatabase.Fault = SessionDatabaseFault.None;

            var session = Assert.ContainsSingle(await harness.GetStoredSessionsAsync(), "No session may be stored beside the former one");

            Assert.AreEqual("/error", callback.Location, "The user must learn that the sign-in failed");
            Assert.IsEmpty(callback.GetNewCookies("DockerUpdateGuard.Session"), "The browser must not get a session as bob while alice's pages go on");
            Assert.AreEqual(formerSession.Key, session.Key, "The former session must be the one that is left");
            Assert.IsGreaterThan(0, harness.Logs.Count(1015), "The operator must learn that the database failed");
        }
    }

    /// <summary>
    /// Verify a session goes on after the application was replaced by a new instance on the same database
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task WebInterfaceExtensionsSessionSurvivesRestartAsync()
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();
            await harness.StartAsync(TestContext.CancellationToken);

            var response = await browser.GetAsync(SignInHarness.UserPath);

            Assert.AreEqual(StatusCodes.Status200OK, response.StatusCode, "The user must not have to sign in again");
            Assert.AreEqual("alice", response.Body, "The session must belong to the same user");
        }
    }

    /// <summary>
    /// Verify a session keeps the role decided at its sign-in, across a restart too, and a change at the provider counts from the next sign-in
    /// </summary>
    /// <param name="roleAtSignIn">Role of the user at the first sign-in</param>
    /// <param name="laterRole">Role of the user afterwards</param>
    /// <param name="sessionAnswer">Expected answer for the first session</param>
    /// <param name="nextAnswer">Expected answer after the next sign-in</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    [DataRow(SignInHarness.ContainerActionRoleName, "dev", SignInHarness.RoleGranted, SignInHarness.RoleDenied)]
    [DataRow("dev", SignInHarness.ContainerActionRoleName, SignInHarness.RoleDenied, SignInHarness.RoleGranted)]
    public async Task WebInterfaceExtensionsSessionKeepsRoleAcrossRestartAsync(string roleAtSignIn,
                                                                               string laterRole,
                                                                               string sessionAnswer,
                                                                               string nextAnswer)
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);
            harness.Provider.IdTokenClaims["roles"] = roleAtSignIn;

            var browser = harness.CreateBrowser();
            var nextBrowser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();
            harness.Provider.IdTokenClaims["roles"] = laterRole;

            var beforeRestart = await browser.GetAsync(SignInHarness.RolePath);

            await harness.StartAsync(TestContext.CancellationToken);

            var afterRestart = await browser.GetAsync(SignInHarness.RolePath);

            await nextBrowser.SignInSuccessfullyAsync();

            var afterNextSignIn = await nextBrowser.GetAsync(SignInHarness.RolePath);

            Assert.AreEqual(sessionAnswer, beforeRestart.Body, "The role must be the one of the sign-in");
            Assert.AreEqual(sessionAnswer, afterRestart.Body, "A restart must not change the role of a session");
            Assert.AreEqual(nextAnswer, afterNextSignIn.Body, "A change at the provider must count from the next sign-in");
        }
    }

    /// <summary>
    /// Verify a session made under other role settings has no role until the user signs in again, although the user has the new role too
    /// </summary>
    /// <param name="key">Key of the changed setting in the section</param>
    /// <param name="value">New value</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    [DataRow("RoleClaimType", "groups")]
    [DataRow("ContainerActionRole", "admins")]
    [DataRow("ContainerActionRole", "OPS")]
    public async Task WebInterfaceExtensionsChangedRoleSettingsWithdrawRoleUntilNextSignInAsync(string key, string value)
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);
            harness.Provider.IdTokenClaims["roles"] = new[] { SignInHarness.ContainerActionRoleName, "admins", "OPS" };
            harness.Provider.IdTokenClaims["groups"] = SignInHarness.ContainerActionRoleName;

            var browser = harness.CreateBrowser();
            var nextBrowser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();

            var beforeChange = await browser.GetAsync(SignInHarness.RolePath);

            harness.ChangeSetting($"DockerUpdateGuard:Authentication:{key}", value);

            await harness.StartAsync(TestContext.CancellationToken);

            var afterChange = await browser.GetAsync(SignInHarness.RolePath);

            await nextBrowser.SignInSuccessfullyAsync();

            var afterNextSignIn = await nextBrowser.GetAsync(SignInHarness.RolePath);

            Assert.AreEqual(SignInHarness.RoleGranted, beforeChange.Body, "The user must have had the role for the test to mean anything");
            Assert.AreEqual(SignInHarness.RoleDenied, afterChange.Body, "The session proves the role under the former settings only");
            Assert.AreEqual(SignInHarness.RoleGranted, afterNextSignIn.Body, "The next sign-in must prove the role under the new settings");
        }
    }

    /// <summary>
    /// Verify the application keeps its protection keys out of the database while the sign-in is off
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task WebInterfaceExtensionsDisabledStoresNoKeyAsync()
    {
        var harness = new SignInHarness(new OpenIdProviderStub(), SignInHarness.Disabled);

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            await browser.GetAsync("/");

            // Protecting the anti-forgery token creates a key
            var formToken = await browser.GetFormTokenAsync();
            var dbContext = harness.CreateDbContext();

            await using (dbContext)
            {
                Assert.AreNotEqual(string.Empty, formToken, "A key must have been used for the test to mean anything");
                Assert.IsEmpty(await dbContext.DataProtectionKeys.ToListAsync(TestContext.CancellationToken), "No key may be stored without the sign-in");
                Assert.IsEmpty(await harness.GetStoredSessionsAsync(), "No session may be stored without the sign-in");
            }
        }
    }

    /// <summary>
    /// Verify sign-in and sign-out complete when the application is opened over plain HTTP by a name of the local network
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task WebInterfaceExtensionsPlainHttpHostNameSignsInAndOutAsync()
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser("http://dug.example.lan:8080");

            await browser.SignInSuccessfullyAsync();

            var signOut = await browser.SignOutAsync();
            var returned = await browser.GetAsync(harness.Provider.EndSession(signOut.Location));
            var signedOutPage = await browser.GetAsync(returned.Location);
            var nextPage = await browser.GetAsync("/");

            Assert.AreEqual("http://dug.example.lan:8080/signout-callback-oidc",
                            signOut.GetLocationParameter("post_logout_redirect_uri"),
                            "The provider must send the browser back to the address the user opened");
            Assert.AreEqual("/signed-out", returned.Location, "The sign-out must end on its page");
            Assert.Contains("You are signed out of DockerUpdateGuard.", signedOutPage.Body, "The page must confirm the sign-out");
            Assert.AreEqual(harness.Provider.AuthorizationEndpoint, nextPage.LocationWithoutQuery, "The session must have ended");
        }
    }

    /// <summary>
    /// Verify the session, correlation and nonce cookies are hidden from scripts, bound to the site and secure exactly over HTTPS
    /// </summary>
    /// <param name="origin">Address the application is opened with</param>
    /// <param name="isSecure">Must the cookies be marked secure?</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    [DataRow("http://dug.example.lan", false)]
    [DataRow("https://dug.example.lan", true)]
    public async Task WebInterfaceExtensionsCookiesAreLaxHttpOnlyAndSecureOnlyOnHttpsAsync(string origin, bool isSecure)
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser(origin);

            var challenge = await browser.GetAsync("/");
            var callback = await browser.GetAsync(harness.Provider.Authorize(challenge.Location));
            var sessionCookies = callback.GetNewCookies("DockerUpdateGuard.Session");
            var cookies = challenge.GetNewCookies(string.Empty).Concat(sessionCookies).ToList();

            Assert.HasCount(3, cookies, "Correlation, nonce and session need one cookie each");
            Assert.IsTrue(cookies.TrueForAll(cookie => cookie.HttpOnly), "No script may read the cookies");
            Assert.IsTrue(cookies.TrueForAll(cookie => cookie.SameSite == Microsoft.Net.Http.Headers.SameSiteMode.Lax), "Other sites may not send the cookies along with their requests");
            Assert.IsTrue(cookies.TrueForAll(cookie => cookie.Secure == isSecure), "A secure cookie would be dropped over plain HTTP and a plain one would leak over HTTPS");
            Assert.IsNull(sessionCookies[0].Expires, "The session cookie must go with the browser session");
        }
    }

    /// <summary>
    /// Verify the sign-in uses the authorization code flow with PKCE and ends on the page asked for, path and query included
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task WebInterfaceExtensionsSignInUsesCodeFlowWithPkceAndReturnsToPathAndQueryAsync()
    {
        const string page = "/runtime-containers?tag=1.2%2B3&name=a%20b";
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            // The provider redeems a code only with the client secret and the verifier of the challenge
            var challenge = await browser.GetAsync(page);
            var callbackAddress = harness.Provider.Authorize(challenge.Location);
            var callback = await browser.GetAsync(callbackAddress);

            Assert.AreEqual("code", challenge.GetLocationParameter("response_type"), "The authorization code flow must be used");
            Assert.Contains(challenge.GetLocationParameter("response_mode"), [string.Empty, "query"], "The answer must come as a query, the default of the code flow");
            Assert.AreEqual("S256", challenge.GetLocationParameter("code_challenge_method"), "PKCE must be used with a hashed challenge");
            Assert.AreEqual("openid profile", challenge.GetLocationParameter("scope"), "The default scopes must be requested");
            Assert.AreEqual("http://dug.example.lan/signin-oidc", challenge.GetLocationParameter("redirect_uri"), "The documented callback must be used");
            Assert.AreEqual(StatusCodes.Status302Found, callback.StatusCode, "The callback must lead back to the page");
            Assert.AreEqual(page, callback.Location, "The user must reach the page asked for");
        }
    }

    /// <summary>
    /// Verify a request whose path names another site does not send the user there after the sign-in
    /// </summary>
    /// <param name="address">Requested path</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    [DataRow("//other.example")]
    [DataRow("//other.example/images?tag=1")]
    public async Task WebInterfaceExtensionsDoubleSlashRequestReturnsToRootAsync(string address)
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var callback = await harness.CreateBrowser().SignInAsync(address);

            Assert.AreEqual("/", callback.Location, "The browser would take the requested path for another site");
        }
    }

    /// <summary>
    /// Verify a session ends the configured time after the sign-in, whatever the user does
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC15")]
    public async Task WebInterfaceExtensionsSessionEndsAfterLifetimeDespiteActivityAsync()
    {
        var harness = new SignInHarness(new OpenIdProviderStub(), ("DockerUpdateGuard:Authentication:SessionLifetimeMinutes", "60"));

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();
            harness.Clock.Advance(TimeSpan.FromMinutes(40));

            var firstActivity = await browser.GetAsync(SignInHarness.UserPath);

            harness.Clock.Advance(TimeSpan.FromMinutes(19));

            var secondActivity = await browser.GetAsync(SignInHarness.UserPath);

            harness.Clock.Advance(TimeSpan.FromMinutes(2));

            var expired = await browser.GetAsync(SignInHarness.UserPath);

            Assert.AreEqual(StatusCodes.Status200OK, firstActivity.StatusCode, "The session must be valid after 40 of 60 minutes");
            Assert.AreEqual(StatusCodes.Status200OK, secondActivity.StatusCode, "The session must be valid after 59 of 60 minutes");
            Assert.AreEqual(harness.Provider.AuthorizationEndpoint, expired.LocationWithoutQuery, "Activity must not extend the session");
        }
    }

    /// <summary>
    /// Verify a cookie copied before the sign-out is worthless afterwards
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC15")]
    public async Task WebInterfaceExtensionsCopiedCookieIsRefusedAfterSignOutAsync()
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();

            var copy = browser.Copy();
            var before = await copy.GetAsync(SignInHarness.UserPath);

            await browser.SignOutAsync();

            var after = await copy.GetAsync(SignInHarness.UserPath);

            Assert.AreEqual(StatusCodes.Status200OK, before.StatusCode, "The copied cookie must work while the session exists");
            Assert.AreEqual(harness.Provider.AuthorizationEndpoint, after.LocationWithoutQuery, "The copied cookie must not outlive the session");
        }
    }

    /// <summary>
    /// Verify an ID token of many groups changes neither the size of the session cookie nor fills a proxy's header buffer
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC15")]
    public async Task WebInterfaceExtensionsCallbackHeadersStaySmallWithManyGroupsAsync()
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var smallCallback = await harness.CreateBrowser().SignInAsync();

            harness.Provider.AddManyGroups();

            var largeCallback = await harness.CreateBrowser().SignInAsync();
            var smallCookie = Assert.ContainsSingle(smallCallback.GetNewCookies("DockerUpdateGuard.Session"), "The session cookie must not be split");
            var largeCookie = Assert.ContainsSingle(largeCallback.GetNewCookies("DockerUpdateGuard.Session"), "The session cookie must not be split");

            Assert.IsGreaterThan(4096, harness.Provider.LastIdToken.Length, "The ID token must be larger than the buffer for the test to mean anything");
            Assert.AreEqual(smallCookie.Value.Length, largeCookie.Value.Length, "The cookie must hold the session key only");
            Assert.IsLessThan(4096, largeCallback.HeaderLength, "A proxy with a buffer of 4 KB must be able to pass the answer on");
        }
    }

    /// <summary>
    /// Verify no page, span or log entry of a good and a failed sign-in carries a secret at the shipped log levels, and none the client secret at any level
    /// </summary>
    /// <param name="logLevelName">Log level that replaces the shipped ones, or null</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC16")]
    [DataRow(null)]
    [DataRow(nameof(LogLevel.Trace))]
    public async Task WebInterfaceExtensionsSignInLeavesNoSecretInLogsSpansOrPagesAsync(string? logLevelName)
    {
        var harness = new SignInHarness(new OpenIdProviderStub(), CreateTelemetrySettings(logLevelName));

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            using (var spans = new SpanRecorder())
            {
                var browser = harness.CreateBrowser();
                var failingBrowser = harness.CreateBrowser();

                await browser.SignInSuccessfullyAsync();
                await browser.GetAsync("/");
                await browser.SignOutAsync();

                harness.Provider.RejectsClientSecret = true;

                await failingBrowser.FollowAsync(await failingBrowser.SignInAsync());

                var output = string.Join('\n', [harness.Logs.Text, spans.Text, .. browser.Pages, .. failingBrowser.Pages]);
                var platformSecrets = harness.Provider.IssuedSecrets.Concat(browser.CookieValues)
                                                                    .Concat(failingBrowser.CookieValues)
                                                                    .Where(secret => secret.Length > 16 && logLevelName is null);
                var leaks = platformSecrets.Append(OpenIdProviderStub.ClientSecret)
                                           .Where(secret => output.Contains(secret, StringComparison.Ordinal));

                Assert.Contains("url.path=/signin-oidc", spans.Text, "The callback must have been traced for the test to mean anything");
                Assert.AreEqual(1, harness.Logs.Count(1012), "The failed sign-in must be logged once");
                Assert.IsEmpty(leaks, "No code, token, cookie value or client secret may leave the application");
            }
        }
    }

    /// <summary>
    /// Verify a provider over plain HTTP is warned about once per start, with the key and the reason, and one over HTTPS not at all
    /// </summary>
    /// <param name="authority">Address of the provider</param>
    /// <param name="expectedWarnings">Expected number of warnings</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC16")]
    [DataRow("http://provider.example/realm", 1)]
    [DataRow("https://provider.example/realm", 0)]
    public async Task WebInterfaceExtensionsPlainHttpAuthorityWarnsOnceAsync(string authority, int expectedWarnings)
    {
        var harness = new SignInHarness(new OpenIdProviderStub(authority), ("DockerUpdateGuard:Authentication:AllowInsecureHttp", "true"));

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);
            await harness.CreateBrowser().SignInSuccessfullyAsync();
            await harness.CreateBrowser().SignInSuccessfullyAsync();

            var warnings = harness.Logs.Entries.Where(entry => entry.EventId.Id == 1011).ToList();

            Assert.HasCount(expectedWarnings, warnings, "The warning must appear once per start, not per sign-in");
            Assert.IsTrue(warnings.TrueForAll(entry => entry.LogLevel == LogLevel.Warning
                                                       && entry.Message.Contains("DockerUpdateGuard:Authentication:Authority", StringComparison.Ordinal)
                                                       && entry.Message.Contains("client secret and tokens travel unencrypted", StringComparison.Ordinal)),
                          "The warning must name the key and the risk");
        }
    }

    #endregion // Methods
}