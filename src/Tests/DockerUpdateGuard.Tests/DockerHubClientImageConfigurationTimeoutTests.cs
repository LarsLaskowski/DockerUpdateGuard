using System.Net;
using System.Text;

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
    /// Build the expected message of a timed out lookup of the image of <see cref="CreateReference"/>
    /// </summary>
    /// <param name="step">Step that timed out</param>
    /// <returns>Expected message</returns>
    private static string ExpectedMessage(string step)
    {
        return $"Reading the image configuration of 'docker.io/library/app:latest' timed out after 30 seconds while {step} (DockerUpdateGuard:DockerHub:RequestTimeoutSeconds)";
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
    /// Create a JSON response
    /// </summary>
    /// <param name="json">JSON content</param>
    /// <param name="mediaType">Media type</param>
    /// <returns>Response</returns>
    private static HttpResponseMessage CreateJsonResponse(string json, string mediaType = "application/json")
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
               {
                   Content = new StringContent(json, Encoding.UTF8, mediaType),
               };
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
            return CreateJsonResponse("""{ "token": "registry-token" }""");
        }

        if (kind == "manifest" && failingRequest == "platform")
        {
            return CreateJsonResponse("""{ "schemaVersion": 2, "manifests": [ { "digest": "sha256:platform", "platform": { "os": "linux", "architecture": "amd64" } } ] }""",
                                      "application/vnd.oci.image.index.v1+json");
        }

        return CreateJsonResponse("""{ "schemaVersion": 2, "config": { "digest": "sha256:config" } }""");
    }

    /// <summary>
    /// Raise the exception of an elapsed request timeout
    /// </summary>
    /// <returns>Never returns</returns>
    private static HttpResponseMessage TimeOut()
    {
        throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout of 30 seconds elapsing.", new TimeoutException());
    }

    /// <summary>
    /// Assert exactly one warning 3213 was logged and return it
    /// </summary>
    /// <param name="logger">Captured logger</param>
    /// <returns>Logged warning</returns>
    private static TestLogEntry AssertSingleFailureWarning(TestLogger<DockerHubClient> logger)
    {
        return Assert.ContainsSingle(entry => entry.EventId.Id == 3213 && entry.LogLevel == LogLevel.Warning,
                                     logger.Entries,
                                     "A timed out lookup must be logged once as warning 3213");
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify a request that times out before its headers names its step and the setting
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

        using var handler = new DelegateHttpMessageHandler(request => Answer(request, failingRequest, TimeOut));
        using var httpClient = new HttpClient(handler)
                               {
                                   Timeout = TimeSpan.FromSeconds(30),
                               };

        var client = CreateClient(httpClient, logger);

        var result = await client.GetImageConfigurationAsync(CreateReference(), TestContext.CancellationToken).ConfigureAwait(false);

        AssertSingleFailureWarning(logger);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A timed out request must be answered as failed");
        Assert.AreEqual(ExpectedMessage(step), result.Message, "The timeout must name the step and the setting");
    }

    /// <summary>
    /// Verify a body that stops arriving names the step of its request and the setting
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
        var recorder = new DeadlineTimerRecorder();
        var logger = new TestLogger<DockerHubClient>();
        var stalledSent = false;

        using var handler = new DelegateHttpMessageHandler(request => Answer(request,
                                                                             stalledRequest,
                                                                             () =>
                                                                             {
                                                                                 stalledSent = true;

                                                                                 return DeadlineTimerRecorder.CreateStalledResponse(HttpStatusCode.OK);
                                                                             }));
        using var httpClient = recorder.CreateHttpClient(handler, null);

        var client = CreateClient(httpClient, logger);
        var stalled = client.GetImageConfigurationAsync(CreateReference(), TestContext.CancellationToken);

        Assert.IsTrue(stalledSent, "The call must have sent the request whose body stalls");
        Assert.IsFalse(stalled.IsCompleted, "The call must still be waiting for the stalled body");

        recorder.FireLast();

        var result = await stalled.ConfigureAwait(false);

        AssertSingleFailureWarning(logger);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A body stopped by the deadline must be answered as failed");
        Assert.AreEqual(ExpectedMessage(step), result.Message, "A body stopped by the deadline must name the step and the setting");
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

        using var handler = new DelegateHttpMessageHandler(request => Answer(request, "manifest", TimeOut));
        using var httpClient = new HttpClient(handler)
                               {
                                   Timeout = TimeSpan.FromSeconds(30),
                               };

        var client = CreateClient(httpClient, logger);

        var result = await client.GetImageConfigurationAsync(reference, TestContext.CancellationToken).ConfigureAwait(false);

        var warning = AssertSingleFailureWarning(logger);

        Assert.AreEqual(ExpectedMessage("fetching the manifest"), result.Message, "The message must name the reference without its digest");
        Assert.Contains(reference.FullReference, warning.Message, "The warning must name the full reference with its digest");
    }

    #endregion // Methods
}