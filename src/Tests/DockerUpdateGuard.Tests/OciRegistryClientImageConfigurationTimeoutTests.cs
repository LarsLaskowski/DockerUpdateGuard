using System.Net;
using System.Net.Http.Headers;

using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.Extensions.Logging;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the timeout of the image configuration lookup of <see cref="OciRegistryClient"/>
/// </summary>
[TestClass]
public class OciRegistryClientImageConfigurationTimeoutTests
{
    #region Const fields

    /// <summary>
    /// Reference of the looked up image without its digest
    /// </summary>
    private const string ImageName = "ghcr.io/acme/api:1.0";

    #endregion // Const fields

    #region Properties

    /// <summary>
    /// Test context
    /// </summary>
    public TestContext TestContext { get; set; } = null!;

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Create the reference of the looked up image
    /// </summary>
    /// <param name="digest">Digest of the reference or null</param>
    /// <returns>Image reference</returns>
    private static ImageReference CreateReference(string? digest = null)
    {
        return new ImageReference
               {
                   Registry = "ghcr.io",
                   Repository = "acme/api",
                   Tag = "1.0",
                   Digest = digest,
               };
    }

    /// <summary>
    /// Name the kind of a request of the lookup: token, manifest, platform or blob
    /// </summary>
    /// <param name="request">Request</param>
    /// <returns>Kind</returns>
    private static string GetRequestKind(HttpRequestMessage request)
    {
        var path = request.RequestUri!.AbsolutePath;

        if (path == "/token")
        {
            return "token";
        }

        if (path.Contains("/blobs/", StringComparison.Ordinal))
        {
            return "blob";
        }

        return path.Contains("platform", StringComparison.Ordinal) ? "platform" : "manifest";
    }

    /// <summary>
    /// Create an unauthorized response with a bearer challenge
    /// </summary>
    /// <returns>Response</returns>
    private static HttpResponseMessage CreateChallenge()
    {
        var response = new HttpResponseMessage(HttpStatusCode.Unauthorized);

        response.Headers.WwwAuthenticate.Add(new AuthenticationHeaderValue("Bearer",
                                                                           """realm="https://ghcr.io/token",service="ghcr.io",scope="repository:acme/api:pull" """.Trim()));

        return response;
    }

    /// <summary>
    /// Answer a request of the lookup: the challenged one with a bearer challenge, the failing one with the given failure
    /// </summary>
    /// <param name="request">Request</param>
    /// <param name="failingRequest">Kind of the failing request</param>
    /// <param name="challengedRequest">Kind of the request answered with a challenge, or null</param>
    /// <param name="failure">Answer of the failing request</param>
    /// <returns>Response</returns>
    private static HttpResponseMessage Answer(HttpRequestMessage request,
                                              string failingRequest,
                                              string? challengedRequest,
                                              Func<HttpResponseMessage> failure)
    {
        var kind = GetRequestKind(request);

        if (kind == challengedRequest)
        {
            return CreateChallenge();
        }

        if (kind == failingRequest)
        {
            return failure();
        }

        return ImageConfigurationTimeoutHelper.CreateManifestResponse(kind == "manifest" && failingRequest == "platform");
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify a request that times out before its headers names its step and the setting in the OCI client
    /// </summary>
    /// <param name="failingRequest">Kind of the request that times out</param>
    /// <param name="challengedRequest">Kind of the request answered with a challenge, or null</param>
    /// <param name="step">Expected step</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("manifest", null, "fetching the manifest")]
    [DataRow("token", "manifest", "requesting the registry token")]
    [DataRow("platform", null, "fetching the manifest")]
    [DataRow("blob", null, "fetching the configuration blob")]
    [DataRow("token", "blob", "requesting the registry token")]
    public async Task OciRegistryClientImageConfigurationRequestTimeoutNamesStepAsync(string failingRequest, string? challengedRequest, string step)
    {
        var logger = new TestLogger<OciRegistryClient>();

        using var handler = new DelegateHttpMessageHandler(request => Answer(request, failingRequest, challengedRequest, ImageConfigurationTimeoutHelper.TimeOut));
        using var httpClient = ImageConfigurationTimeoutHelper.CreateHttpClient(handler);

        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetImageConfigurationAsync(CreateReference(), TestContext.CancellationToken).ConfigureAwait(false);

        ImageConfigurationTimeoutHelper.AssertSingleFailureWarning(logger, 2100);

        ImageConfigurationTimeoutHelper.AssertTimedOut(result, ImageConfigurationTimeoutHelper.ExpectedMessage(ImageName, step));
    }

    /// <summary>
    /// Verify a body that stops arriving names the step of its request and the setting in the OCI client
    /// </summary>
    /// <param name="stalledRequest">Kind of the request whose body stalls</param>
    /// <param name="challengedRequest">Kind of the request answered with a challenge, or null</param>
    /// <param name="step">Expected step</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("token", "manifest", "requesting the registry token")]
    [DataRow("manifest", null, "fetching the manifest")]
    [DataRow("blob", null, "fetching the configuration blob")]
    public async Task OciRegistryClientImageConfigurationStalledBodyNamesStepAsync(string stalledRequest, string? challengedRequest, string step)
    {
        var logger = new TestLogger<OciRegistryClient>();

        var result = await ImageConfigurationTimeoutHelper.RunStalledAsync((request, failure) => Answer(request, stalledRequest, challengedRequest, failure),
                                                                           httpClient => new OciRegistryClient(httpClient, logger).GetImageConfigurationAsync(CreateReference(), TestContext.CancellationToken))
                                                          .ConfigureAwait(false);

        ImageConfigurationTimeoutHelper.AssertSingleFailureWarning(logger, 2100);
        ImageConfigurationTimeoutHelper.AssertTimedOut(result, ImageConfigurationTimeoutHelper.ExpectedMessage(ImageName, step));
    }

    /// <summary>
    /// Verify the message carries no digest while the warning names the full reference
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task OciRegistryClientImageConfigurationTimeoutLeavesDigestToLogAsync()
    {
        const string digest = "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        var logger = new TestLogger<OciRegistryClient>();
        var reference = CreateReference(digest);

        using var handler = new DelegateHttpMessageHandler(request => Answer(request, "manifest", null, ImageConfigurationTimeoutHelper.TimeOut));
        using var httpClient = ImageConfigurationTimeoutHelper.CreateHttpClient(handler);

        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetImageConfigurationAsync(reference, TestContext.CancellationToken).ConfigureAwait(false);

        var warning = ImageConfigurationTimeoutHelper.AssertSingleFailureWarning(logger, 2100);

        ImageConfigurationTimeoutHelper.AssertDigestLeftToLog(result,
                                                              warning,
                                                              reference,
                                                              ImageConfigurationTimeoutHelper.ExpectedMessage(ImageName, "fetching the manifest"));
    }

    #endregion // Methods
}