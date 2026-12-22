using System.Net;
using System.Text;

using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Tests.Data;

using Microsoft.Extensions.Logging;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Answers and assertions shared by the image configuration timeout tests of the registry clients
/// </summary>
internal static class ImageConfigurationTimeoutHelper
{
    #region Methods

    /// <summary>
    /// Build the expected message of a timed out lookup
    /// </summary>
    /// <param name="name">Reference of the image without digest</param>
    /// <param name="step">Step that timed out</param>
    /// <returns>Expected message</returns>
    public static string ExpectedMessage(string name, string step)
    {
        return $"Reading the image configuration of '{name}' timed out after 30 seconds while {step} (DockerUpdateGuard:DockerHub:RequestTimeoutSeconds)";
    }

    /// <summary>
    /// Create an HTTP client with the request timeout of the tests
    /// </summary>
    /// <param name="handler">Message handler</param>
    /// <returns>HTTP client</returns>
    public static HttpClient CreateHttpClient(HttpMessageHandler handler)
    {
        return new HttpClient(handler, false)
               {
                   Timeout = TimeSpan.FromSeconds(30),
               };
    }

    /// <summary>
    /// Create a JSON response
    /// </summary>
    /// <param name="json">JSON content</param>
    /// <param name="mediaType">Media type</param>
    /// <returns>Response</returns>
    public static HttpResponseMessage CreateJsonResponse(string json, string mediaType = "application/json")
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
               {
                   Content = new StringContent(json, Encoding.UTF8, mediaType),
               };
    }

    /// <summary>
    /// Answer a manifest request: with an image index before the platform manifest, otherwise with an image manifest
    /// </summary>
    /// <param name="isIndex">Whether the request is answered with an image index</param>
    /// <returns>Response</returns>
    public static HttpResponseMessage CreateManifestResponse(bool isIndex)
    {
        if (isIndex)
        {
            return CreateJsonResponse("""{ "schemaVersion": 2, "manifests": [ { "digest": "sha256:platform", "platform": { "os": "linux", "architecture": "amd64" } } ] }""",
                                      "application/vnd.oci.image.index.v1+json");
        }

        return CreateJsonResponse("""{ "schemaVersion": 2, "config": { "digest": "sha256:config" } }""", "application/vnd.oci.image.manifest.v1+json");
    }

    /// <summary>
    /// Raise the exception of an elapsed request timeout
    /// </summary>
    /// <returns>Never returns</returns>
    public static HttpResponseMessage TimeOut()
    {
        throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout of 30 seconds elapsing.", new TimeoutException());
    }

    /// <summary>
    /// Run a lookup in which the body of one request stops arriving and let its deadline elapse
    /// </summary>
    /// <param name="answer">Answers a request, the stalled one with the given answer</param>
    /// <param name="lookup">Runs the lookup with the HTTP client</param>
    /// <returns>Result of the lookup</returns>
    public static async Task<ExternalOperationResult<RegistryImageConfigurationData>> RunStalledAsync(Func<HttpRequestMessage, Func<HttpResponseMessage>, HttpResponseMessage> answer,
                                                                                                      Func<HttpClient, Task<ExternalOperationResult<RegistryImageConfigurationData>>> lookup)
    {
        var recorder = new DeadlineTimerRecorder();
        var stalledSent = false;

        using var handler = new DelegateHttpMessageHandler(request => answer(request,
                                                                             () =>
                                                                             {
                                                                                 stalledSent = true;

                                                                                 return DeadlineTimerRecorder.CreateStalledResponse(HttpStatusCode.OK);
                                                                             }));
        using var httpClient = recorder.CreateHttpClient(handler, null);

        var stalled = lookup(httpClient);

        Assert.IsTrue(stalledSent, "The call must have sent the request whose body stalls");
        Assert.IsFalse(stalled.IsCompleted, "The call must still be waiting for the stalled body");

        recorder.FireLast();

        return await stalled.ConfigureAwait(false);
    }

    /// <summary>
    /// Assert exactly one warning of the failed lookup was logged and return it
    /// </summary>
    /// <typeparam name="TCategoryName">Category of the logger</typeparam>
    /// <param name="logger">Captured logger</param>
    /// <param name="eventId">Event id of the warning</param>
    /// <returns>Logged warning</returns>
    public static TestLogEntry AssertSingleFailureWarning<TCategoryName>(TestLogger<TCategoryName> logger, int eventId)
    {
        return Assert.ContainsSingle(entry => entry.EventId.Id == eventId && entry.LogLevel == LogLevel.Warning,
                                     logger.Entries,
                                     $"A timed out lookup must be logged once as warning {eventId}");
    }

    /// <summary>
    /// Assert the lookup failed with the expected message of a timeout
    /// </summary>
    /// <param name="result">Result of the lookup</param>
    /// <param name="expectedMessage">Expected message</param>
    public static void AssertTimedOut(ExternalOperationResult<RegistryImageConfigurationData> result, string expectedMessage)
    {
        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A timed out request must be answered as failed");
        Assert.AreEqual(expectedMessage, result.Message, "The timeout must name the step and the setting");
    }

    /// <summary>
    /// Assert the message carries no digest while the warning names the full reference
    /// </summary>
    /// <param name="result">Result of the lookup</param>
    /// <param name="warning">Logged warning</param>
    /// <param name="reference">Looked up reference</param>
    /// <param name="expectedMessage">Expected message</param>
    public static void AssertDigestLeftToLog(ExternalOperationResult<RegistryImageConfigurationData> result,
                                             TestLogEntry warning,
                                             ImageReference reference,
                                             string expectedMessage)
    {
        Assert.AreEqual(expectedMessage, result.Message, "The message must name the reference without its digest");
        Assert.Contains(reference.FullReference, warning.Message, "The warning must name the full reference with its digest");
    }

    #endregion // Methods
}