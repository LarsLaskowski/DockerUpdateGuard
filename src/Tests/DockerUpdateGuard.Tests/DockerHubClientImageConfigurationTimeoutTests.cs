using System.Net;

using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.DockerHub;
using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.Extensions.Logging;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the timeout of the image configuration lookup of <see cref="DockerHubClient"/>
/// </summary>
[TestClass]
public class DockerHubClientImageConfigurationTimeoutTests
{
    #region Const fields

    /// <summary>
    /// Reference of the looked up image without its digest
    /// </summary>
    private const string ImageName = "docker.io/library/app:latest";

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
                   Registry = "docker.io",
                   Repository = "library/app",
                   Tag = "latest",
                   Digest = digest,
               };
    }

    /// <summary>
    /// Create a Docker Hub client for tests
    /// </summary>
    /// <param name="httpClient">Configured HTTP client</param>
    /// <param name="logger">Logger that captures the client's entries</param>
    /// <returns>Docker Hub client</returns>
    private static DockerHubClient CreateClient(HttpClient httpClient, TestLogger<DockerHubClient> logger)
    {
        var optionsMonitor = new TestOptionsMonitor<DockerUpdateGuardOptions>(new DockerUpdateGuardOptions
                                                                              {
                                                                                  DockerHub = new DockerHubOptions
                                                                                              {
                                                                                                  RequestTimeoutSeconds = 30,
                                                                                              },
                                                                              });

        return new DockerHubClient(httpClient,
                                   logger,
                                   optionsMonitor,
                                   new LoginRetryAfterRegistry(TimeProvider.System),
                                   new DockerHubAccessTokenCache(TimeProvider.System),
                                   new DockerHubRequestLimiter(optionsMonitor));
    }

    /// <summary>
    /// Name the kind of a request of the lookup: token, manifest, platform or blob
    /// </summary>
    /// <param name="request">Request</param>
    /// <returns>Kind</returns>
    private static string GetRequestKind(HttpRequestMessage request)
    {
        var uri = request.RequestUri!;

        if (string.Equals(uri.Host, "auth.docker.io", StringComparison.Ordinal))
        {
            return "token";
        }

        if (uri.AbsolutePath.Contains("/blobs/", StringComparison.Ordinal))
        {
            return "blob";
        }

        return uri.AbsolutePath.Contains("platform", StringComparison.Ordinal) ? "platform" : "manifest";
    }

    /// <summary>
    /// Answer a request of the lookup, the failing one with the given failure
    /// </summary>
    /// <param name="request">Request</param>
    /// <param name="failingRequest">Kind of the failing request</param>
    /// <param name="failure">Answer of the failing request</param>
    /// <returns>Response</returns>
    private static HttpResponseMessage Answer(HttpRequestMessage request, string failingRequest, Func<HttpResponseMessage> failure)
    {
        var kind = GetRequestKind(request);

        if (kind == failingRequest)
        {
            return failure();
        }

        if (kind == "token")
        {
            return ImageConfigurationTimeoutHelper.CreateJsonResponse("""{ "token": "registry-token" }""");
        }

        return ImageConfigurationTimeoutHelper.CreateManifestResponse(kind == "manifest" && failingRequest == "platform");
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify a request that times out before its headers names its step and the setting in the Docker Hub client
    /// </summary>
    /// <param name="failingRequest">Kind of the request that times out</param>
    /// <param name="step">Expected step</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("token", "requesting the registry token")]
    [DataRow("manifest", "fetching the manifest")]
    [DataRow("platform", "fetching the manifest")]
    [DataRow("blob", "fetching the configuration blob")]
    public async Task DockerHubClientImageConfigurationRequestTimeoutNamesStepAsync(string failingRequest, string step)
    {
        var logger = new TestLogger<DockerHubClient>();

        using var handler = new DelegateHttpMessageHandler(request => Answer(request, failingRequest, ImageConfigurationTimeoutHelper.TimeOut));
        using var httpClient = ImageConfigurationTimeoutHelper.CreateHttpClient(handler);

        var client = CreateClient(httpClient, logger);

        var result = await client.GetImageConfigurationAsync(CreateReference(), TestContext.CancellationToken).ConfigureAwait(false);

        ImageConfigurationTimeoutHelper.AssertSingleFailureWarning(logger, 3213);

        ImageConfigurationTimeoutHelper.AssertTimedOut(result, ImageConfigurationTimeoutHelper.ExpectedMessage(ImageName, step));
    }

    /// <summary>
    /// Verify a body that stops arriving names the step of its request and the setting in the Docker Hub client
    /// </summary>
    /// <param name="stalledRequest">Kind of the request whose body stalls</param>
    /// <param name="step">Expected step</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("token", "requesting the registry token")]
    [DataRow("manifest", "fetching the manifest")]
    [DataRow("platform", "fetching the manifest")]
    [DataRow("blob", "fetching the configuration blob")]
    public async Task DockerHubClientImageConfigurationStalledBodyNamesStepAsync(string stalledRequest, string step)
    {
        var logger = new TestLogger<DockerHubClient>();

        var result = await ImageConfigurationTimeoutHelper.RunStalledAsync((request, failure) => Answer(request, stalledRequest, failure),
                                                                           httpClient => CreateClient(httpClient, logger).GetImageConfigurationAsync(CreateReference(), TestContext.CancellationToken))
                                                          .ConfigureAwait(false);

        ImageConfigurationTimeoutHelper.AssertSingleFailureWarning(logger, 3213);
        ImageConfigurationTimeoutHelper.AssertTimedOut(result, ImageConfigurationTimeoutHelper.ExpectedMessage(ImageName, step));
    }

    /// <summary>
    /// Verify the message carries no digest while the warning names the full reference
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task DockerHubClientImageConfigurationTimeoutLeavesDigestToLogAsync()
    {
        const string digest = "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        var logger = new TestLogger<DockerHubClient>();
        var reference = CreateReference(digest);

        using var handler = new DelegateHttpMessageHandler(request => Answer(request, "manifest", ImageConfigurationTimeoutHelper.TimeOut));
        using var httpClient = ImageConfigurationTimeoutHelper.CreateHttpClient(handler);

        var client = CreateClient(httpClient, logger);

        var result = await client.GetImageConfigurationAsync(reference, TestContext.CancellationToken).ConfigureAwait(false);

        var warning = ImageConfigurationTimeoutHelper.AssertSingleFailureWarning(logger, 3213);

        ImageConfigurationTimeoutHelper.AssertDigestLeftToLog(result,
                                                              warning,
                                                              reference,
                                                              ImageConfigurationTimeoutHelper.ExpectedMessage(ImageName, "fetching the manifest"));
    }

    #endregion // Methods
}