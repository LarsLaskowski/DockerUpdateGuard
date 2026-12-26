using AngleSharp.Dom;
using AngleSharp.Html.Parser;

using DockerUpdateGuard.Tests.Helper;

using Microsoft.AspNetCore.Http;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="WebInterfaceExtensions"/>: what answers without a session
/// </summary>
[TestClass]
public class WebInterfaceExtensionsTests
{
    #region Constants

    /// <summary>
    /// Marks a component that waits for the interactive connection
    /// </summary>
    private const string InteractiveMarker = "\"type\":\"server\"";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Elements that need a session or the interactive connection: the navigation, its button and drawer, the user, the dark-mode toggle, the version and the connection notice
    /// </summary>
    private static readonly string[] _sessionElements = [
                                                            ".app-nav",
                                                            ".app-header__menu-button",
                                                            ".app-drawer",
                                                            ".app-user__name",
                                                            "form[action$=\"sign-out\"]",
                                                            ".app-topbar__theme-toggle",
                                                            ".app-version",
                                                            ".connection-notice",
                                                        ];

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Test context providing information about and functionality for the current test run
    /// </summary>
    public TestContext TestContext { get; set; }

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Find the elements of a page that need a session
    /// </summary>
    /// <param name="document">Page</param>
    /// <returns>Selectors that match, separated by commas</returns>
    private static string FindSessionElements(IParentNode document)
    {
        return string.Join(", ", _sessionElements.Where(selector => document.QuerySelector(selector) is not null));
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify the pages are served to everyone without a user while the sign-in is off, and its addresses do not exist
    /// </summary>
    /// <param name="method">HTTP method</param>
    /// <param name="path">Requested path</param>
    /// <param name="expectedStatusCode">Expected status code</param>
    /// <param name="expectedText">Text of the answer</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("GET", "/", StatusCodes.Status200OK, "Dashboard")]
    [DataRow("GET", "/signed-out", StatusCodes.Status404NotFound, "Page not found")]
    [DataRow("GET", "/signin-oidc", StatusCodes.Status404NotFound, "Page not found")]
    [DataRow("POST", "/sign-out", StatusCodes.Status405MethodNotAllowed, "Page not found")]
    public async Task WebInterfaceExtensionsDisabledServesPagesWithoutUserAndHidesSignInPathsAsync(string method, string path, int expectedStatusCode, string expectedText)
    {
        var harness = new SignInHarness(new OpenIdProviderStub(), SignInHarness.Disabled);

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            // A form for any unknown address is answered 405, and shows the page only with the anti-forgery token
            var formToken = await browser.GetFormTokenAsync();
            var response = await (method == HttpMethods.Post ? browser.PostAsync(path, (SignInHarness.FormTokenField, formToken)) : browser.GetAsync(path));

            Assert.AreEqual(expectedStatusCode, response.StatusCode, "An address of the sign-in must answer like any unknown address");
            Assert.Contains(expectedText, response.Body, "The address must show its content");
            Assert.DoesNotContain("Sign out", response.Body, "Nobody is signed in, so nobody can sign out");
            Assert.DoesNotContain("You are signed out", response.Body, "The page of the sign-out must not show");
            Assert.IsEmpty(response.GetNewCookies("DockerUpdateGuard"), "No session may start");
            Assert.IsEmpty(harness.Provider.RequestedAddresses, "The configured provider must not be contacted");
        }
    }

    /// <summary>
    /// Verify a page request without a session goes to the provider, also for an address that does not exist
    /// </summary>
    /// <param name="path">Requested path</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("/")]
    [DataRow("/runtime-containers")]
    [DataRow("/no-such-page")]
    public async Task WebInterfaceExtensionsAnonymousPageIsRedirectedToProviderAsync(string path)
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var response = await harness.CreateBrowser().GetAsync(path);

            Assert.AreEqual(StatusCodes.Status302Found, response.StatusCode, "A page needs a session");
            Assert.AreEqual(harness.Provider.AuthorizationEndpoint, response.LocationWithoutQuery, "The browser must go to the provider's sign-in page");
        }
    }

    /// <summary>
    /// Verify the requests of the framework's script are refused without a session instead of redirected, and leave no cookies behind
    /// </summary>
    /// <param name="method">HTTP method</param>
    /// <param name="address">Requested address</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("POST", "/_blazor/negotiate?negotiateVersion=1")]
    [DataRow("GET", "/_blazor?id=1")]
    [DataRow("POST", "/_blazor/disconnect")]
    public async Task WebInterfaceExtensionsAnonymousBlazorRequestIsAnswered401WithoutCookieAsync(string method, string address)
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            var response = await (method == HttpMethods.Post ? browser.PostAsync(address) : browser.GetAsync(address));

            Assert.AreEqual(StatusCodes.Status401Unauthorized, response.StatusCode, "A script must learn that a session is needed");
            Assert.AreEqual(string.Empty, response.Location, "A script cannot follow a redirect to another site");
            Assert.IsEmpty(response.SetCookies, "A browser that retries must not collect cookies");
            Assert.AreEqual(string.Empty, response.Body, "No status page may replace the plain answer");
        }
    }

    /// <summary>
    /// Verify static assets and the three open pages are served without a session
    /// </summary>
    /// <param name="path">Requested path</param>
    /// <param name="expectedText">Text of the answer</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("/app.css", ".app-header")]
    [DataRow("/_content/MudBlazor/MudBlazor.min.css", "MudBlazor")]
    [DataRow("/_framework/blazor.web.js", "Blazor")]
    [DataRow("/error", "Unexpected error")]
    [DataRow("/not-found", "Page not found")]
    [DataRow("/signed-out", "You are signed out of DockerUpdateGuard. You may still be signed in at your identity provider.")]
    public async Task WebInterfaceExtensionsAnonymousOpenAddressIsServedAsync(string path, string expectedText)
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var response = await harness.CreateBrowser().GetAsync(path);

            Assert.AreEqual(StatusCodes.Status200OK, response.StatusCode, "The address must answer without a session");
            Assert.Contains(expectedText, response.Body, "The address must show its content");
        }
    }

    /// <summary>
    /// Verify a session the database cannot read leads to the error page instead of the provider, and works again with the database
    /// </summary>
    /// <param name="faultName">Fault of the database</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow(nameof(SessionDatabaseFault.ReadFails))]
    [DataRow(nameof(SessionDatabaseFault.ReadHangs))]
    public async Task WebInterfaceExtensionsUnreadableSessionServesErrorAndAssetsThenRecoversAsync(string faultName)
    {
        var fault = Enum.Parse<SessionDatabaseFault>(faultName);
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();

            await browser.SignInSuccessfullyAsync();

            harness.SessionDatabase.Fault = fault;

            var page = await harness.CompleteDespiteSessionFaultAsync(browser.GetAsync("/"));

            harness.SessionDatabase.Fault = fault;

            var errorPage = await harness.CompleteDespiteSessionFaultAsync(browser.GetAsync("/error"));

            harness.SessionDatabase.Fault = fault;

            var asset = await harness.CompleteDespiteSessionFaultAsync(browser.GetAsync("/app.css"));

            harness.SessionDatabase.Fault = SessionDatabaseFault.None;

            var recoveredPage = await browser.GetAsync("/");

            Assert.AreEqual("/error", page.Location, "A sign-in could not be stored either, so the provider is no way out");
            Assert.AreEqual(StatusCodes.Status200OK, errorPage.StatusCode, "The error page must be shown while the database fails");
            Assert.Contains("Unexpected error", errorPage.Body, "The error page must show its message");
            Assert.AreEqual(StatusCodes.Status200OK, asset.StatusCode, "The error page needs its assets");
            Assert.IsGreaterThan(0, harness.Logs.Count(1015), "The operator must learn that the sessions are not readable");
            Assert.AreEqual(StatusCodes.Status200OK, recoveredPage.StatusCode, "The session must work again with the database");
        }
    }

    /// <summary>
    /// Verify the open pages show only their message and the brand link without a session, and everything with one
    /// </summary>
    /// <param name="path">Requested path</param>
    /// <param name="expectedText">Message of the page</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC14")]
    [DataRow("/error", "Unexpected error")]
    [DataRow("/not-found", "Page not found")]
    [DataRow("/signed-out", "Signed out")]
    public async Task WebInterfaceExtensionsAnonymousOpenPagesShowReducedLayoutAsync(string path, string expectedText)
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);

            var browser = harness.CreateBrowser();
            var parser = new HtmlParser();
            var anonymousPage = await browser.GetAsync(path);
            var anonymousDocument = await parser.ParseDocumentAsync(anonymousPage.Body, TestContext.CancellationToken);
            var brand = anonymousDocument.QuerySelector("header.app-header a.app-brand");
            var scriptedLinks = anonymousDocument.QuerySelectorAll("a[href]")
                                                 .Where(link => link.Closest("[data-enhance-nav=\"false\"]") is null)
                                                 .Select(link => link.OuterHtml);

            Assert.Contains(expectedText, anonymousDocument.QuerySelector("main")?.TextContent ?? string.Empty, "The page must show its message");
            Assert.IsNotNull(brand, "The brand link must stay as the way out");
            Assert.AreEqual(string.Empty, FindSessionElements(anonymousDocument), "Without a session the page must show nothing that needs one");
            Assert.DoesNotContain(InteractiveMarker, anonymousPage.Body, "The page must not start a connection that is refused without a session");
            Assert.IsEmpty(scriptedLinks, "A scripted navigation cannot follow the redirect to the provider, so the browser must follow the links");

            await browser.SignInSuccessfullyAsync();

            var signedInPage = await browser.GetAsync(path);
            var signedInDocument = await parser.ParseDocumentAsync(signedInPage.Body, TestContext.CancellationToken);

            Assert.AreEqual(string.Join(", ", _sessionElements), FindSessionElements(signedInDocument), "With a session the page must show everything");
            Assert.Contains(InteractiveMarker, signedInPage.Body, "With a session the page must be interactive");
        }
    }

    #endregion // Methods
}