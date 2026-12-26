using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;

using DockerUpdateGuard.Tests.Helper;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the first part of the request pipeline, run on the complete application
/// </summary>
[TestClass]
public class ApplicationPipelineExtensionsTests
{
    #region Constants

    /// <summary>
    /// Configuration key prefix of the forwarded headers settings
    /// </summary>
    private const string Section = "DockerUpdateGuard:ForwardedHeaders:";

    /// <summary>
    /// Configuration key of the switch <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c>
    /// </summary>
    private const string PlatformSwitchKey = "FORWARDEDHEADERS_ENABLED";

    /// <summary>
    /// Configuration key of the HTTPS port
    /// </summary>
    private const string HttpsPortKey = "HTTPS_PORT";

    /// <summary>
    /// Address of the configured proxy
    /// </summary>
    private const string ProxyAddress = "10.0.0.1";

    /// <summary>
    /// Address of a sender no setting names
    /// </summary>
    private const string UntrustedAddress = "192.0.2.44";

    /// <summary>
    /// Address of the client the proxy forwards
    /// </summary>
    private const string ClientAddress = "203.0.113.7";

    /// <summary>
    /// Host name the proxy forwards
    /// </summary>
    private const string PublicHost = "updates.example.lan";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Test context
    /// </summary>
    public TestContext TestContext { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Verify disabled forwarded headers stay unread, even from loopback, which the platform trusts by default
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task ApplicationPipelineExtensionsDisabledLoopbackHttpsProtoKeepsSchemeHostAndClient()
    {
        await using var harness = await StartAsync((Section + "Enabled", "false"),
                                                   (Section + "KnownProxies:0", ProxyAddress),
                                                   (Section + "AllowedHosts:0", PublicHost));

        var context = await SendAllHeadersAsync(harness, "127.0.0.1");

        AssertRequestAsSent(context, "127.0.0.1");
    }

    /// <summary>
    /// Verify an application without the section ignores forwarded headers
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task ApplicationPipelineExtensionsWithoutSectionKeepsSchemeHostAndClient()
    {
        await using var harness = await StartAsync();

        var context = await SendAllHeadersAsync(harness, "127.0.0.1");

        AssertRequestAsSent(context, "127.0.0.1");
    }

    /// <summary>
    /// Verify the platform's own switch keeps working while the feature is disabled
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task ApplicationPipelineExtensionsDisabledLeavesPlatformSwitchAlone()
    {
        await using var harness = await StartAsync((Section + "Enabled", "false"),
                                                   (PlatformSwitchKey, "true"));

        var context = await harness.SendAsync(UntrustedAddress, ("X-Forwarded-Proto", "https"));

        Assert.AreEqual("https", context.Request.Scheme, "An installation that uses the platform's switch must behave as before the upgrade");
    }

    /// <summary>
    /// Verify a request the proxy received over HTTPS is served with HSTS and without a redirect
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task ApplicationPipelineExtensionsTrustedProxyHttpsProtoSendsHstsWithoutRedirect()
    {
        await using var harness = await StartWithProxyAsync((HttpsPortKey, "443"));

        var context = await harness.SendAsync(ProxyAddress, ("X-Forwarded-Proto", "https"));

        Assert.AreEqual(StatusCodes.Status200OK, context.Response.StatusCode, "A request that reached the proxy over HTTPS must not be redirected");
        Assert.AreNotEqual(string.Empty,
                           context.Response.Headers.StrictTransportSecurity.ToString(),
                           "A response to an HTTPS request must carry Strict-Transport-Security");
    }

    /// <summary>
    /// Verify the forwarded scheme applies in development, which still sends no HSTS
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task ApplicationPipelineExtensionsDevelopmentTrustedProxyHttpsProtoSendsNoHsts()
    {
        await using var harness = await StartInDevelopmentAsync();

        var context = await harness.SendAsync(ProxyAddress, ("X-Forwarded-Proto", "https"));

        Assert.AreEqual("https", context.Request.Scheme, "Forwarded headers must be processed in development as well");
        Assert.AreEqual(string.Empty,
                        context.Response.Headers.StrictTransportSecurity.ToString(),
                        "Development must not pin the browser to HTTPS");
    }

    /// <summary>
    /// Verify development still redirects no HTTP request
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task ApplicationPipelineExtensionsDevelopmentTrustedProxyHttpProtoIsNotRedirected()
    {
        await using var harness = await StartInDevelopmentAsync();

        var context = await harness.SendAsync(ProxyAddress, ("X-Forwarded-Proto", "http"));

        Assert.AreEqual(StatusCodes.Status200OK, context.Response.StatusCode, "Development must not redirect to HTTPS, even with an HTTPS port set");
    }

    /// <summary>
    /// Verify a request the proxy received over HTTP is redirected to the HTTPS port
    /// </summary>
    /// <param name="httpsPort">Configured HTTPS port</param>
    /// <param name="expectedAuthority">Host and port of the redirect</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("443", RequestPipelineHarness.SentHost)]
    [DataRow("8443", RequestPipelineHarness.SentHost + ":8443")]
    public async Task ApplicationPipelineExtensionsTrustedProxyHttpProtoRedirectsToHttpsPort(string httpsPort, string expectedAuthority)
    {
        await using var harness = await StartWithProxyAsync((HttpsPortKey, httpsPort));

        var context = await harness.SendAsync(ProxyAddress, ("X-Forwarded-Proto", "http"));

        Assert.AreEqual(StatusCodes.Status307TemporaryRedirect, context.Response.StatusCode, "An HTTP request must be redirected with 307");
        Assert.AreEqual($"https://{expectedAuthority}{RequestPipelineHarness.PathAndQuery}",
                        context.Response.Headers.Location.ToString(),
                        "The redirect must keep path and query and name the port only when it is not 443");
    }

    /// <summary>
    /// Verify a request the proxy received over HTTP is served when no HTTPS port is set
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task ApplicationPipelineExtensionsTrustedProxyHttpProtoWithoutHttpsPortIsServed()
    {
        await using var harness = await StartWithProxyAsync();

        var context = await harness.SendAsync(ProxyAddress, ("X-Forwarded-Proto", "http"));

        Assert.AreEqual(StatusCodes.Status200OK, context.Response.StatusCode, "Without an HTTPS port there is no target to redirect to");
    }

    /// <summary>
    /// Verify an allowed forwarded host becomes the request's host and the redirect's target
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task ApplicationPipelineExtensionsAllowedForwardedHostIsUsedInRedirect()
    {
        await using var harness = await StartWithProxyAsync((Section + "AllowedHosts:0", PublicHost),
                                                            (HttpsPortKey, "8443"));

        var context = await harness.SendAsync(ProxyAddress,
                                              ("X-Forwarded-Proto", "http"),
                                              ("X-Forwarded-Host", PublicHost));

        Assert.AreEqual(PublicHost, context.Request.Host.Value, "An allowed forwarded host must become the request's host");
        Assert.AreEqual($"https://{PublicHost}:8443{RequestPipelineHarness.PathAndQuery}",
                        context.Response.Headers.Location.ToString(),
                        "The redirect must lead to the host the browser asked for");
    }

    /// <summary>
    /// Verify a forwarded host that is not allowed is ignored while the other headers apply
    /// </summary>
    /// <param name="allowedHost">Allowed host, or <see langword="null"/> for an empty list</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow(null)]
    [DataRow("other.example.lan")]
    public async Task ApplicationPipelineExtensionsForwardedHostNotListedKeepsHostAndAppliesProtoAndFor(string? allowedHost)
    {
        var allowedHosts = new[] { allowedHost }.OfType<string>()
                                                .Select(host => (Section + "AllowedHosts:0", (string?)host))
                                                .ToArray();

        await using var harness = await StartWithProxyAsync(allowedHosts);

        var context = await SendAllHeadersAsync(harness, ProxyAddress);

        Assert.AreEqual(RequestPipelineHarness.SentHost, context.Request.Host.Value, "A forwarded host the list does not cover must be ignored");
        Assert.AreEqual("https", context.Request.Scheme, "The forwarded scheme must apply although the host is ignored");
        Assert.AreEqual(IPAddress.Parse(ClientAddress), context.Connection.RemoteIpAddress, "The forwarded client address must apply although the host is ignored");
    }

    /// <summary>
    /// Verify the forwarded client address reaches the request and its trace span
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task ApplicationPipelineExtensionsTrustedProxyForwardedForBecomesClientAddressOfRequestAndSpan()
    {
        var clientAddressTags = new ConcurrentQueue<object?>();

        using var listener = new ActivityListener
                             {
                                 ShouldListenTo = source => source.Name == "Microsoft.AspNetCore",
                                 Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
                                 ActivityStopped = activity => clientAddressTags.Enqueue(activity.GetTagItem("client.address")),
                             };

        ActivitySource.AddActivityListener(listener);

        await using var harness = await StartWithProxyAsync();

        var context = await harness.SendAsync(ProxyAddress, ("X-Forwarded-For", ClientAddress));

        Assert.AreEqual(IPAddress.Parse(ClientAddress), context.Connection.RemoteIpAddress, "The application must see the client behind the proxy");
        Assert.AreSequenceEqual([ClientAddress],
                                clientAddressTags,
                                "The request's one span must name the client and not the proxy");
    }

    /// <summary>
    /// Verify a sender no setting names cannot change the request, whatever the platform's switch says
    /// </summary>
    /// <param name="platformSwitch">Value of the platform's switch</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow(null)]
    [DataRow("true")]
    public async Task ApplicationPipelineExtensionsUntrustedSenderIgnoresHeaders(string? platformSwitch)
    {
        await using var harness = await StartWithProxyAsync((Section + "KnownNetworks:0", "172.18.0.0/16"),
                                                            (Section + "AllowedHosts:0", PublicHost),
                                                            (PlatformSwitchKey, platformSwitch));

        var context = await SendAllHeadersAsync(harness, UntrustedAddress);

        AssertRequestAsSent(context, UntrustedAddress);
    }

    /// <summary>
    /// Verify each way to name a trusted sender is recognized
    /// </summary>
    /// <param name="key">Key of the trusted entry in the section</param>
    /// <param name="entry">Trusted entry</param>
    /// <param name="senderAddress">Address of the direct sender</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    [DataRow("KnownProxies:0", "172.18.0.2", "172.18.0.2")]
    [DataRow("KnownProxies:0", "2001:db8::2", "2001:db8::2")]
    [DataRow("KnownNetworks:0", "172.18.0.0/16", "172.18.0.2")]
    [DataRow("KnownNetworks:0", "2001:db8::/32", "2001:db8::2")]
    [DataRow("KnownProxies:0", "172.18.0.2", "::ffff:172.18.0.2")]
    [DataRow("KnownNetworks:0", "172.18.0.0/16", "::ffff:172.18.0.2")]
    [DataRow("KnownProxies:0", "172.18.0.2", "127.0.0.1")]
    [DataRow("KnownProxies:0", "172.18.0.2", "::1")]
    public async Task ApplicationPipelineExtensionsTrustedSenderFormsAreRecognized(string key, string entry, string senderAddress)
    {
        await using var harness = await StartAsync((Section + "Enabled", "true"),
                                                   (Section + key, entry));

        var context = await harness.SendAsync(senderAddress, ("X-Forwarded-Proto", "https"));

        Assert.AreEqual("https", context.Request.Scheme, $"The sender {senderAddress} must be trusted with '{entry}' in {key}");
    }

    /// <summary>
    /// Verify the limit holds although the next address is trusted too, whatever the platform's switch says
    /// </summary>
    /// <param name="platformSwitch">Value of the platform's switch</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    [DataRow(null)]
    [DataRow("true")]
    public async Task ApplicationPipelineExtensionsForwardLimitHoldsWithTrustedNextHop(string? platformSwitch)
    {
        await using var harness = await StartWithProxyAsync((Section + "KnownProxies:1", "10.0.0.5"),
                                                            (Section + "ForwardLimit", "1"),
                                                            (PlatformSwitchKey, platformSwitch));

        var context = await harness.SendAsync(ProxyAddress, ("X-Forwarded-For", "9.9.9.9, 10.0.0.5"));

        Assert.AreEqual(IPAddress.Parse("10.0.0.5"), context.Connection.RemoteIpAddress, "Only the one hop the limit allows may be processed");
    }

    /// <summary>
    /// Verify processing stops at the first untrusted address although the limit allows more hops
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task ApplicationPipelineExtensionsHigherForwardLimitStopsAtUntrustedAddress()
    {
        await using var harness = await StartWithProxyAsync((Section + "KnownProxies:1", "10.0.0.5"),
                                                            (Section + "ForwardLimit", "3"));

        var context = await harness.SendAsync(ProxyAddress, ("X-Forwarded-For", "9.9.9.9, 203.0.113.7, 10.0.0.5"));

        Assert.AreEqual(IPAddress.Parse(ClientAddress),
                        context.Connection.RemoteIpAddress,
                        "The trusted hop must be passed, and what the untrusted client wrote itself must not be believed");
    }

    /// <summary>
    /// Verify a changed section does not change the trust of the running application
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task ApplicationPipelineExtensionsReloadedSectionKeepsStartupTrust()
    {
        await using var harness = await StartWithProxyAsync();

        harness.Reload((Section + "KnownProxies:0", UntrustedAddress));

        var startupProxyContext = await harness.SendAsync(ProxyAddress, ("X-Forwarded-Proto", "https"));
        var reloadedProxyContext = await harness.SendAsync(UntrustedAddress, ("X-Forwarded-Proto", "https"));

        Assert.AreSequenceEqual([UntrustedAddress], harness.CurrentTrust.KnownProxies, "The options must hold the changed section, or the test proves nothing");
        Assert.AreEqual("https", startupProxyContext.Request.Scheme, "The proxy trusted at startup must stay trusted until a restart");
        Assert.AreEqual("http", reloadedProxyContext.Request.Scheme, "A proxy added while running must not be trusted before a restart");
    }

    /// <summary>
    /// Verify the top-level allowed hosts check the host the proxy sent and not the forwarded one
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC11")]
    public async Task ApplicationPipelineExtensionsUnlistedHostIsRejectedDespiteAllowedForwardedHost()
    {
        await using var harness = await StartWithProxyAsync((Section + "AllowedHosts:0", PublicHost),
                                                            ("AllowedHosts", PublicHost));

        var context = await harness.SendAsync(ProxyAddress,
                                              ("Host", "unlisted.example.lan"),
                                              ("X-Forwarded-Host", PublicHost));

        Assert.AreEqual(StatusCodes.Status400BadRequest, context.Response.StatusCode, "A forwarded host must not let an unlisted Host through");
    }

    /// <summary>
    /// Start the application in production
    /// </summary>
    /// <param name="settings">Configuration values</param>
    /// <returns>Harness with the started application</returns>
    private Task<RequestPipelineHarness> StartAsync(params (string Key, string? Value)[] settings)
    {
        return RequestPipelineHarness.StartAsync(settings.ToDictionary(setting => setting.Key, setting => setting.Value),
                                                 Environments.Production,
                                                 TestContext.CancellationToken);
    }

    /// <summary>
    /// Start the application in production with forwarded headers enabled for the proxy
    /// </summary>
    /// <param name="settings">Further configuration values</param>
    /// <returns>Harness with the started application</returns>
    private Task<RequestPipelineHarness> StartWithProxyAsync(params (string Key, string? Value)[] settings)
    {
        return StartAsync([(Section + "Enabled", "true"), (Section + "KnownProxies:0", ProxyAddress), .. settings]);
    }

    /// <summary>
    /// Start the application in development with forwarded headers enabled for the proxy and an HTTPS port
    /// </summary>
    /// <returns>Harness with the started application</returns>
    private Task<RequestPipelineHarness> StartInDevelopmentAsync()
    {
        return RequestPipelineHarness.StartAsync(new Dictionary<string, string?>
                                                 {
                                                     [Section + "Enabled"] = "true",
                                                     [Section + "KnownProxies:0"] = ProxyAddress,
                                                     [HttpsPortKey] = "8443",
                                                 },
                                                 Environments.Development,
                                                 TestContext.CancellationToken);
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Send a request that carries all three forwarded headers
    /// </summary>
    /// <param name="harness">Harness with the started application</param>
    /// <param name="senderAddress">Address of the direct sender</param>
    /// <returns>The request as the pipeline left it, and its response</returns>
    private static Task<HttpContext> SendAllHeadersAsync(RequestPipelineHarness harness, string senderAddress)
    {
        return harness.SendAsync(senderAddress,
                                 ("X-Forwarded-Proto", "https"),
                                 ("X-Forwarded-Host", PublicHost),
                                 ("X-Forwarded-For", ClientAddress));
    }

    /// <summary>
    /// Assert that a request was served with the scheme, host and client address its direct sender gave it
    /// </summary>
    /// <param name="context">The request as the pipeline left it</param>
    /// <param name="senderAddress">Address of the direct sender</param>
    private static void AssertRequestAsSent(HttpContext context, string senderAddress)
    {
        Assert.AreEqual(StatusCodes.Status200OK, context.Response.StatusCode, "The request must be served");
        Assert.AreEqual("http", context.Request.Scheme, "The forwarded scheme must be ignored");
        Assert.AreEqual(RequestPipelineHarness.SentHost, context.Request.Host.Value, "The forwarded host must be ignored");
        Assert.AreEqual(IPAddress.Parse(senderAddress), context.Connection.RemoteIpAddress, "The forwarded client address must be ignored");
    }

    #endregion // Static methods
}