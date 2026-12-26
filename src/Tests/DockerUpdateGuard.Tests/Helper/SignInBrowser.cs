using System.Net;

using DockerUpdateGuard.SignIn;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Browser that opens the application of a <see cref="SignInHarness"/>, keeps its cookies and visits the provider
/// </summary>
internal sealed class SignInBrowser
{
    #region Fields

    /// <summary>
    /// Application under test
    /// </summary>
    private readonly SignInHarness _harness;

    /// <summary>
    /// Scheme, host and port the application is opened with
    /// </summary>
    private readonly Uri _origin;

    /// <summary>
    /// Kept cookies by name
    /// </summary>
    private readonly Dictionary<string, BrowserCookie> _cookies;

    /// <summary>
    /// Bodies of all answers
    /// </summary>
    private readonly List<string> _pages = [];

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="harness">Application under test</param>
    /// <param name="origin">Scheme, host and port the application is opened with</param>
    public SignInBrowser(SignInHarness harness, Uri origin)
        : this(harness, origin, [])
    {
    }

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="harness">Application under test</param>
    /// <param name="origin">Scheme, host and port the application is opened with</param>
    /// <param name="cookies">Cookies the browser starts with</param>
    private SignInBrowser(SignInHarness harness, Uri origin, Dictionary<string, BrowserCookie> cookies)
    {
        _harness = harness;
        _origin = origin;
        _cookies = cookies;
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Bodies of all answers so far
    /// </summary>
    public IReadOnlyList<string> Pages => _pages;

    /// <summary>
    /// Every cookie value the application has set so far
    /// </summary>
    public HashSet<string> CookieValues { get; } = [];

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Whether a browser keeps a cookie of a response
    /// </summary>
    /// <param name="cookie">Cookie</param>
    /// <param name="isHttps">Did the response arrive over HTTPS?</param>
    /// <returns><see langword="true"/> when the browser keeps it</returns>
    private static bool IsAccepted(SetCookieHeaderValue cookie, bool isHttps)
    {
        return (cookie.Secure == false || isHttps)
               && (cookie.SameSite != Microsoft.Net.Http.Headers.SameSiteMode.None || cookie.Secure);
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Create a second browser that starts with a copy of the cookies
    /// </summary>
    /// <returns>Browser</returns>
    public SignInBrowser Copy()
    {
        return new SignInBrowser(_harness, _origin, _cookies.ToDictionary());
    }

    /// <summary>
    /// Open an address
    /// </summary>
    /// <param name="address">Path and query, or an absolute address of the application</param>
    /// <returns>Answer</returns>
    public Task<BrowserResponse> GetAsync(string address)
    {
        return SendAsync(HttpMethods.Get, address, []);
    }

    /// <summary>
    /// Send a form
    /// </summary>
    /// <param name="path">Path</param>
    /// <param name="fields">Fields of the form</param>
    /// <returns>Answer</returns>
    public Task<BrowserResponse> PostAsync(string path, params (string Name, string Value)[] fields)
    {
        return SendAsync(HttpMethods.Post, path, fields);
    }

    /// <summary>
    /// Follow the redirect of an answer within the application
    /// </summary>
    /// <param name="response">Answer</param>
    /// <returns>Answer the browser ends on</returns>
    public async Task<BrowserResponse> FollowAsync(BrowserResponse response)
    {
        return response.Location.Length == 0 ? response : await GetAsync(response.Location);
    }

    /// <summary>
    /// Open a page without a session, sign in at the provider and come back to the application
    /// </summary>
    /// <param name="pathAndQuery">Page to open</param>
    /// <returns>Answer of the application to the provider's callback</returns>
    public async Task<BrowserResponse> SignInAsync(string pathAndQuery = "/")
    {
        var challenge = await GetAsync(pathAndQuery);

        return await GetAsync(_harness.Provider.Authorize(challenge.Location));
    }

    /// <summary>
    /// Sign in and make sure that the session works, for tests whose subject comes afterwards
    /// </summary>
    /// <returns>Task</returns>
    public async Task SignInSuccessfullyAsync()
    {
        await SignInAsync();

        var page = await GetAsync(SignInHarness.UserPath);

        Assert.AreEqual(StatusCodes.Status200OK, page.StatusCode, "The user must be signed in before the actual test starts");
    }

    /// <summary>
    /// Read the anti-forgery token a page of the present session would carry
    /// </summary>
    /// <returns>Token</returns>
    public async Task<string> GetFormTokenAsync()
    {
        var response = await GetAsync(SignInHarness.FormTokenPath);

        Assert.AreEqual(StatusCodes.Status200OK, response.StatusCode, "A page must be open before its form can be sent");

        return response.Body;
    }

    /// <summary>
    /// Send the sign-out form
    /// </summary>
    /// <param name="formToken">Anti-forgery token of the form</param>
    /// <returns>Answer</returns>
    public Task<BrowserResponse> SignOutAsync(string formToken)
    {
        return PostAsync(SignInDefaults.SignOutPath, (SignInHarness.FormTokenField, formToken));
    }

    /// <summary>
    /// Open the page of the present session and choose "Sign out"
    /// </summary>
    /// <returns>Answer</returns>
    public async Task<BrowserResponse> SignOutAsync()
    {
        return await SignOutAsync(await GetFormTokenAsync());
    }

    /// <summary>
    /// Build the request a browser sends
    /// </summary>
    /// <param name="method">HTTP method</param>
    /// <param name="target">Complete address</param>
    /// <param name="fields">Fields of the form</param>
    /// <returns>Request context</returns>
    private DefaultHttpContext CreateRequest(string method, Uri target, (string Name, string Value)[] fields)
    {
        var context = new DefaultHttpContext();

        context.Features.Set<IHttpResponseFeature>(new RecordingResponseFeature());
        context.Features.Set<IHttpResponseBodyFeature>(new StreamResponseBodyFeature(new MemoryStream()));
        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        context.Request.Method = method;
        context.Request.Protocol = HttpProtocol.Http11;
        context.Request.Scheme = target.Scheme;

        // A browser leaves the default port out
        context.Request.Host = new HostString(target.Authority);
        context.Request.Path = PathString.FromUriComponent(target);
        context.Request.QueryString = QueryString.FromUriComponent(target);
        context.Request.Headers.Cookie = string.Join("; ", GetCookies(target.AbsolutePath));
        context.RequestAborted = _harness.CancellationToken;

        if (method == HttpMethods.Post)
        {
            var body = string.Join('&', fields.Select(field => $"{Uri.EscapeDataString(field.Name)}={Uri.EscapeDataString(field.Value)}"));

            context.Request.ContentType = "application/x-www-form-urlencoded";
            context.Request.ContentLength = body.Length;
            context.Request.Body = new MemoryStream(System.Text.Encoding.ASCII.GetBytes(body));
        }

        return context;
    }

    /// <summary>
    /// Get the cookies a request carries
    /// </summary>
    /// <param name="path">Path of the request</param>
    /// <returns>Names and values</returns>
    private IEnumerable<string> GetCookies(string path)
    {
        var utcNow = _harness.Clock.GetUtcNow();

        return _cookies.Where(cookie => path.StartsWith(cookie.Value.Path, StringComparison.Ordinal)
                                        && (cookie.Value.ExpiresAtUtc is null || cookie.Value.ExpiresAtUtc > utcNow))
                       .Select(cookie => $"{cookie.Key}={cookie.Value.Value}");
    }

    /// <summary>
    /// Send a request and keep the cookies of its answer
    /// </summary>
    /// <param name="method">HTTP method</param>
    /// <param name="address">Path and query, or an absolute address of the application</param>
    /// <param name="fields">Fields of the form</param>
    /// <returns>Answer</returns>
    private async Task<BrowserResponse> SendAsync(string method, string address, (string Name, string Value)[] fields)
    {
        // A path such as //other.example must stay a path of the application
        var target = new Uri(address.StartsWith('/') ? $"{_origin.GetLeftPart(UriPartial.Authority)}{address}" : address);
        var context = CreateRequest(method, target, fields);

        await _harness.Server.ProcessAsync(context.Features);
        await ((RecordingResponseFeature)context.Features.GetRequiredFeature<IHttpResponseFeature>()).RunStartingCallbacksAsync();

        var body = (MemoryStream)context.Features.GetRequiredFeature<IHttpResponseBodyFeature>().Stream;
        var response = new BrowserResponse(context.Response, System.Text.Encoding.UTF8.GetString(body.ToArray()));

        _pages.Add(response.Body);

        foreach (var cookie in response.SetCookies.Where(entry => IsAccepted(entry, target.Scheme == Uri.UriSchemeHttps)))
        {
            Keep(cookie);
        }

        return response;
    }

    /// <summary>
    /// Keep or discard a cookie of an answer
    /// </summary>
    /// <param name="cookie">Cookie</param>
    private void Keep(SetCookieHeaderValue cookie)
    {
        var name = cookie.Name.ToString();
        var value = cookie.Value.ToString();

        if (cookie.Expires <= _harness.Clock.GetUtcNow())
        {
            _cookies.Remove(name);

            return;
        }

        _cookies[name] = new BrowserCookie(value, cookie.Path.HasValue ? cookie.Path.ToString() : "/", cookie.Expires);
        CookieValues.Add(value);
    }

    #endregion // Methods
}