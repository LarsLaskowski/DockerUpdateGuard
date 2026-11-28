using System.Net;
using System.Text;
using System.Text.Json;

using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.DockerHub;
using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.Extensions.Logging;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="DockerHubClient"/>: answers and listing items that are not a JSON object
/// </summary>
[TestClass]
public class DockerHubClientNonObjectAnswersTests
{
    #region Constants

    /// <summary>
    /// Docker Hub login response
    /// </summary>
    private const string LoginResponseJson = """{ "token": "header.eyJleHAiOjQxMDI0NDQ4MDB9.signature" }""";

    /// <summary>
    /// Tag record of a listing item that can be read
    /// </summary>
    private const string ReadableTagRecordJson = """{ "name": "1.27", "digest": "sha256:ab" }""";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Context for the tests
    /// </summary>
    public TestContext TestContext { get; set; }

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Answers of the image configuration lookup that can be no JSON object, each with the bodies that are none
    /// </summary>
    /// <returns>Rows of answer and body</returns>
    public static IEnumerable<object[]> GetNoObjectRegistryAnswers()
    {
        string[] answers = ["token", "manifest", "platform", "blob"];
        string[] bodies = ["[]", "\"x\"", "7", "null"];

        foreach (var answer in answers)
        {
            foreach (var body in bodies)
            {
                yield return [answer, body];
            }
        }
    }

    /// <summary>
    /// Manifests of the image configuration lookup that carry a config, each with the values of config that are no JSON object
    /// </summary>
    /// <returns>Rows of manifest kind and config value</returns>
    public static IEnumerable<object[]> GetNoObjectConfigs()
    {
        string[] manifestKinds = ["manifest", "platform"];
        string[] configs = ["[]", "\"x\"", "7", "null", "true"];

        foreach (var manifestKind in manifestKinds)
        {
            foreach (var config in configs)
            {
                yield return [manifestKind, config];
            }
        }
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify a tag listing page whose root is not a JSON object is answered as an invalid response
    /// </summary>
    /// <param name="pageJson">Body of the tag listing page</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("[]")]
    [DataRow("\"x\"")]
    [DataRow("7")]
    [DataRow("null")]
    public async Task DockerHubClientGetTagsAsyncWhenTagPageIsNoObjectReturnsInvalidResponseAsync(string pageJson)
    {
        var logger = new TestLogger<DockerHubClient>();

        using var handler = new DelegateHttpMessageHandler(request => CreateHubResponse(request, () => CreateJsonResponse(pageJson)));
        using var httpClient = CreateHubHttpClient(handler);

        var client = CreateClient(httpClient, logger: logger);

        var result = await client.GetTagsAsync("docker.io", "acme/api", cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

        AssertInvalidResponse(result, "Tag lookup failed for 'acme/api': invalid response", "acme/api", logger);
        AssertNotAnObjectRefusal(logger);
    }

    /// <summary>
    /// Verify a repository listing page whose root is not a JSON object is answered as an invalid response
    /// </summary>
    /// <param name="pageJson">Body of the repository listing page</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("[]")]
    [DataRow("\"x\"")]
    [DataRow("7")]
    [DataRow("null")]
    public async Task DockerHubClientGetRepositoriesAsyncWhenRepositoryPageIsNoObjectReturnsInvalidResponseAsync(string pageJson)
    {
        var logger = new TestLogger<DockerHubClient>();

        using var handler = new DelegateHttpMessageHandler(request => CreateHubResponse(request, () => CreateJsonResponse(pageJson)));
        using var httpClient = CreateHubHttpClient(handler);

        var client = CreateClient(httpClient, logger: logger);

        var result = await client.GetRepositoriesAsync("acme", TestContext.CancellationToken).ConfigureAwait(false);

        AssertInvalidResponse(result, "Docker Hub repository listing failed for 'acme': invalid response", "acme", logger);
        AssertNotAnObjectRefusal(logger);
    }

    /// <summary>
    /// Verify a tag record whose root is not a JSON object is answered as an invalid response
    /// </summary>
    /// <param name="recordJson">Body of the tag record</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("[]")]
    [DataRow("\"x\"")]
    [DataRow("7")]
    [DataRow("null")]
    public async Task DockerHubClientGetTagAsyncWhenTagRecordIsNoObjectReturnsInvalidResponseAsync(string recordJson)
    {
        var logger = new TestLogger<DockerHubClient>();

        using var handler = new DelegateHttpMessageHandler(request => CreateHubResponse(request, () => CreateJsonResponse(recordJson)));
        using var httpClient = CreateHubHttpClient(handler);

        var client = CreateClient(httpClient, logger: logger);
        var imageReference = new ImageReference
                             {
                                 Registry = "docker.io",
                                 Repository = "acme/api",
                                 Tag = "latest",
                             };

        var result = await client.GetTagAsync(imageReference, "linux", "amd64", TestContext.CancellationToken).ConfigureAwait(false);

        AssertInvalidResponse(result, $"Tag metadata lookup failed for '{imageReference.FullReference}': invalid response", imageReference.FullReference, logger);
        AssertNotAnObjectRefusal(logger);
    }

    /// <summary>
    /// Verify a repository record whose root is not a JSON object is answered as an invalid response
    /// </summary>
    /// <param name="recordJson">Body of the repository record</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("[]")]
    [DataRow("\"x\"")]
    [DataRow("7")]
    [DataRow("null")]
    public async Task DockerHubClientGetRepositoryAsyncWhenRepositoryRecordIsNoObjectReturnsInvalidResponseAsync(string recordJson)
    {
        var logger = new TestLogger<DockerHubClient>();

        using var handler = new DelegateHttpMessageHandler(request => CreateHubResponse(request, () => CreateJsonResponse(recordJson)));
        using var httpClient = CreateHubHttpClient(handler);

        var client = CreateClient(httpClient, logger: logger);

        var result = await client.GetRepositoryAsync(new ImageReference
                                                     {
                                                         Registry = "docker.io",
                                                         Repository = "acme/api",
                                                         Tag = "latest",
                                                     },
                                                     TestContext.CancellationToken)
                                 .ConfigureAwait(false);

        AssertInvalidResponse(result, "Repository metadata lookup failed for 'acme/api': invalid response", "acme/api", logger);
        AssertNotAnObjectRefusal(logger);
    }

    /// <summary>
    /// Verify a current-user answer whose root is not a JSON object is answered as an invalid response
    /// </summary>
    /// <param name="userJson">Body of the current-user answer</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("[]")]
    [DataRow("\"x\"")]
    [DataRow("7")]
    [DataRow("null")]
    public async Task DockerHubClientGetCurrentUserAsyncWhenUserAnswerIsNoObjectReturnsInvalidResponseAsync(string userJson)
    {
        var logger = new TestLogger<DockerHubClient>();

        using var handler = new DelegateHttpMessageHandler(request => CreateHubResponse(request, () => CreateJsonResponse(userJson)));
        using var httpClient = CreateHubHttpClient(handler);

        var client = CreateClient(httpClient, logger: logger);

        var result = await client.GetCurrentUserAsync(TestContext.CancellationToken).ConfigureAwait(false);

        AssertInvalidResponse(result, "Docker Hub current user lookup failed: invalid response", "current-user", logger);
        AssertNotAnObjectRefusal(logger);
    }

    /// <summary>
    /// Verify a tag lookup whose login answer is not a JSON object is answered as an invalid response
    /// </summary>
    /// <param name="loginJson">Body of the login answer</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("[]")]
    [DataRow("\"x\"")]
    [DataRow("7")]
    [DataRow("null")]
    public async Task DockerHubClientGetTagAsyncWhenLoginAnswerIsNoObjectReturnsInvalidResponseAsync(string loginJson)
    {
        var logger = new TestLogger<DockerHubClient>();

        using var handler = new DelegateHttpMessageHandler(request => request.RequestUri!.AbsolutePath.EndsWith("/users/login", StringComparison.Ordinal)
                                                                          ? CreateJsonResponse(loginJson)
                                                                          : CreateJsonResponse("""{ "name": "latest", "digest": "sha256:ab" }"""));
        using var httpClient = CreateHubHttpClient(handler);

        var client = CreateClient(httpClient, logger: logger);
        var imageReference = new ImageReference
                             {
                                 Registry = "docker.io",
                                 Repository = "acme/api",
                                 Tag = "latest",
                             };

        var result = await client.GetTagAsync(imageReference, "linux", "amd64", TestContext.CancellationToken).ConfigureAwait(false);

        AssertInvalidResponse(result, $"Tag metadata lookup failed for '{imageReference.FullReference}': invalid response", imageReference.FullReference, logger);
        AssertNotAnObjectRefusal(logger);
    }

    /// <summary>
    /// Verify an image configuration lookup whose registry token answer, manifest, platform manifest or configuration blob is not a JSON object is answered as an invalid response
    /// </summary>
    /// <param name="answer">Answer that is not a JSON object: token, manifest, platform or blob</param>
    /// <param name="answerJson">Body of that answer</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DynamicData(nameof(GetNoObjectRegistryAnswers))]
    public async Task DockerHubClientGetImageConfigurationAsyncWhenRegistryAnswerIsNoObjectReturnsInvalidResponseAsync(string answer, string answerJson)
    {
        var logger = new TestLogger<DockerHubClient>();

        using var handler = new DelegateHttpMessageHandler(request => CreateRegistryAnswerResponse(request, answer, answerJson));
        using var httpClient = new HttpClient(handler);

        var client = CreateClient(httpClient, logger: logger);
        var imageReference = new ImageReference
                             {
                                 Registry = "docker.io",
                                 Repository = "library/app",
                                 Tag = "latest",
                             };

        var result = await client.GetImageConfigurationAsync(imageReference, TestContext.CancellationToken).ConfigureAwait(false);

        AssertInvalidResponse(result, $"Image configuration lookup failed for '{imageReference.FullReference}': invalid response", imageReference.FullReference, logger);
        AssertNotAnObjectRefusal(logger);
    }

    /// <summary>
    /// Verify a manifest or platform manifest whose config is not a JSON object names no configuration blob: the lookup answers not found without a blob request or a warning
    /// </summary>
    /// <param name="manifestKind">Manifest that carries the config: manifest or platform</param>
    /// <param name="configJson">Value of the config of that manifest</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [DynamicData(nameof(GetNoObjectConfigs))]
    public async Task DockerHubClientGetImageConfigurationAsyncWhenManifestConfigIsNoObjectReturnsNotFoundAsync(string manifestKind, string configJson)
    {
        var logger = new TestLogger<DockerHubClient>();
        var requests = new List<string>();
        var manifestJson = ImageManifestSamples.CreateOciExampleManifest(configJson);

        using var handler = new DelegateHttpMessageHandler(request =>
                                                           {
                                                               requests.Add(request.RequestUri!.AbsoluteUri);

                                                               return CreateRegistryAnswerResponse(request, manifestKind, manifestJson);
                                                           });
        using var httpClient = new HttpClient(handler);

        var client = CreateClient(httpClient, logger: logger);
        var imageReference = new ImageReference
                             {
                                 Registry = "docker.io",
                                 Repository = "library/app",
                                 Tag = "latest",
                             };

        var result = await client.GetImageConfigurationAsync(imageReference, TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.NotFound, result.Status, $"A {manifestKind} config {configJson} that is not an object must be answered as not found");
        Assert.AreEqual($"Config blob digest could not be resolved for '{imageReference.FullReference}'", result.Message, "The message must be the one of an unresolvable configuration digest");
        Assert.DoesNotContain(request => request.Contains("/blobs/", StringComparison.Ordinal), requests, "No configuration blob may be requested");
        Assert.DoesNotContain(entry => entry.LogLevel == LogLevel.Warning, logger.Entries, "A config that is not an object must not be logged as a failure");
    }

    /// <summary>
    /// Verify an item of a tag listing page that is not a JSON object is left out without a log entry and the readable items are listed
    /// </summary>
    /// <param name="itemJson">JSON of the item that is not an object</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow("[]")]
    [DataRow("\"x\"")]
    [DataRow("7")]
    [DataRow("null")]
    public async Task DockerHubClientGetTagsAsyncWhenTagItemIsNoObjectLeavesItOutAsync(string itemJson)
    {
        var pageJson = $$"""{ "next": null, "results": [ {{itemJson}}, {{ReadableTagRecordJson}} ] }""";
        var logger = new TestLogger<DockerHubClient>();

        using var handler = new DelegateHttpMessageHandler(request => CreateHubResponse(request, () => CreateJsonResponse(pageJson)));
        using var httpClient = CreateHubHttpClient(handler);

        var client = CreateClient(httpClient, logger: logger);

        var result = await client.GetTagsAsync("docker.io", "library/nginx", cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, $"An item {itemJson} that is not an object must not fail the listing");
        Assert.IsNotNull(result.Data, "The listing must return the readable tags");
        Assert.AreSequenceEqual(["1.27"],
                                result.Data.Select(entity => entity.Tag)
                                           .ToArray(),
                                "Exactly the readable item must be listed");
        Assert.DoesNotContain(entry => entry.LogLevel >= LogLevel.Warning, logger.Entries, "A left-out item must not be logged as a failure");
    }

    /// <summary>
    /// Verify an item of a repository listing page that is not a JSON object is left out without a log entry and the readable items are listed
    /// </summary>
    /// <param name="itemJson">JSON of the item that is not an object</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow("[]")]
    [DataRow("\"x\"")]
    [DataRow("7")]
    [DataRow("null")]
    public async Task DockerHubClientGetRepositoriesAsyncWhenRepositoryItemIsNoObjectLeavesItOutAsync(string itemJson)
    {
        var pageJson = $$"""{ "next": null, "results": [ {{itemJson}}, { "namespace": "acme", "name": "web" } ] }""";
        var logger = new TestLogger<DockerHubClient>();

        using var handler = new DelegateHttpMessageHandler(request => CreateHubResponse(request, () => CreateJsonResponse(pageJson)));
        using var httpClient = CreateHubHttpClient(handler);

        var client = CreateClient(httpClient, logger: logger);

        var result = await client.GetRepositoriesAsync("acme", TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, $"An item {itemJson} that is not an object must not fail the listing");
        Assert.IsNotNull(result.Data, "The listing must return the readable repositories");
        Assert.AreSequenceEqual(["acme/web"],
                                result.Data.Select(entity => entity.Repository)
                                           .ToArray(),
                                "Exactly the readable item must be listed, the item that is not an object must not appear as an empty repository");
        Assert.DoesNotContain(entry => entry.LogLevel >= LogLevel.Warning, logger.Entries, "A left-out item must not be logged as a failure");
    }

    /// <summary>
    /// Answer the requests of an image configuration lookup of library/app:latest with one answer replaced by the given body: token (registry token), manifest (the manifest of the tag),
    /// platform (the platform manifest the image index names) or blob (the configuration blob)
    /// </summary>
    /// <param name="request">Request</param>
    /// <param name="answer">Answer to replace</param>
    /// <param name="answerJson">Body of that answer</param>
    /// <returns>Response</returns>
    private static HttpResponseMessage CreateRegistryAnswerResponse(HttpRequestMessage request, string answer, string answerJson)
    {
        var uri = request.RequestUri!;

        if (string.Equals(uri.Host, "auth.docker.io", StringComparison.Ordinal))
        {
            return CreateJsonResponse(answer == "token" ? answerJson : """{ "token": "registry-token" }""");
        }

        if (uri.AbsolutePath.Contains("/blobs/", StringComparison.Ordinal))
        {
            return CreateJsonResponse(answer == "blob" ? answerJson : """{ "config": { "Labels": {} } }""");
        }

        if (uri.AbsolutePath.EndsWith("/sha256%3Aplatform", StringComparison.Ordinal))
        {
            return CreateJsonResponse(answer == "platform" ? answerJson : """{ "schemaVersion": 2, "config": { "digest": "sha256:config" } }""");
        }

        if (answer == "platform")
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
                   {
                       Content = new StringContent("""{ "schemaVersion": 2, "manifests": [ { "digest": "sha256:platform", "platform": { "os": "linux", "architecture": "amd64" } } ] }""",
                                                   Encoding.UTF8,
                                                   "application/vnd.oci.image.index.v1+json"),
                   };
        }

        return CreateJsonResponse(answer == "manifest" ? answerJson : """{ "schemaVersion": 2, "config": { "digest": "sha256:config" } }""");
    }

    /// <summary>
    /// Assert the one warning 3213 carries the refusal of an answer whose root is not a JSON object: a JSON exception with the fixed message and no inner exception
    /// </summary>
    /// <param name="logger">Captured logger</param>
    private static void AssertNotAnObjectRefusal(TestLogger<DockerHubClient> logger)
    {
        var exception = AssertSingleFailureWarning(logger).Exception;

        Assert.IsInstanceOfType<JsonException>(exception, "The warning must carry the refusal of an answer that is not a JSON object");
        Assert.AreEqual("The remote response is not a JSON object", exception.Message, "The refusal must carry the fixed message");
        Assert.IsNull(exception.InnerException, "The refusal must carry no inner exception");
    }

    /// <summary>
    /// Create a JSON response
    /// </summary>
    /// <param name="json">JSON content</param>
    /// <returns>Response</returns>
    private static HttpResponseMessage CreateJsonResponse(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
               {
                   Content = new StringContent(json, Encoding.UTF8, "application/json"),
               };
    }

    /// <summary>
    /// Create a Docker Hub client for tests
    /// </summary>
    /// <param name="httpClient">Configured HTTP client</param>
    /// <param name="registry">Configured Docker Hub registry value</param>
    /// <param name="userName">Configured Docker Hub user name</param>
    /// <param name="logger">Logger that captures the client's entries; null creates a new one</param>
    /// <param name="loginRetryAfterRegistry">Registry of the login windows; null creates a new one</param>
    /// <param name="accessTokenCache">Shared cache of the access token; null creates a new one</param>
    /// <param name="pat">Configured personal access token</param>
    /// <param name="requestLimiter">Shared request limiter; null creates a new one from the options</param>
    /// <returns>Docker Hub client</returns>
    private static DockerHubClient CreateClient(HttpClient httpClient,
                                                string registry = "docker.io",
                                                string? userName = "acme",
                                                TestLogger<DockerHubClient>? logger = null,
                                                LoginRetryAfterRegistry? loginRetryAfterRegistry = null,
                                                DockerHubAccessTokenCache? accessTokenCache = null,
                                                string pat = "test-pat",
                                                DockerHubRequestLimiter? requestLimiter = null)
    {
        var options = new DockerUpdateGuardOptions
                      {
                          DockerHub = new DockerHubOptions
                                      {
                                          Registry = registry,
                                          UserName = userName,
                                          Pat = pat,
                                          RequestTimeoutSeconds = 30,
                                      },
                      };

        var optionsMonitor = new TestOptionsMonitor<DockerUpdateGuardOptions>(options);

        return new DockerHubClient(httpClient,
                                   logger ?? new TestLogger<DockerHubClient>(),
                                   optionsMonitor,
                                   loginRetryAfterRegistry ?? new LoginRetryAfterRegistry(TimeProvider.System),
                                   accessTokenCache ?? new DockerHubAccessTokenCache(TimeProvider.System),
                                   requestLimiter ?? new DockerHubRequestLimiter(optionsMonitor));
    }

    /// <summary>
    /// Answer the Docker Hub login with a token and every other request with the given response
    /// </summary>
    /// <param name="request">Request</param>
    /// <param name="otherResponse">Factory of the response to every other request</param>
    /// <returns>Response</returns>
    private static HttpResponseMessage CreateHubResponse(HttpRequestMessage request, Func<HttpResponseMessage> otherResponse)
    {
        if (request.RequestUri!.AbsolutePath.EndsWith("/users/login", StringComparison.Ordinal))
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
                   {
                       Content = new StringContent(LoginResponseJson, Encoding.UTF8, "application/json"),
                   };
        }

        return otherResponse();
    }

    /// <summary>
    /// Create an HTTP client for the Docker Hub API with the request timeout of the options
    /// </summary>
    /// <param name="handler">Handler that answers the requests</param>
    /// <returns>HTTP client</returns>
    private static HttpClient CreateHubHttpClient(HttpMessageHandler handler)
    {
        return new HttpClient(handler)
               {
                   BaseAddress = new Uri("https://hub.docker.com/"),
                   Timeout = TimeSpan.FromSeconds(30),
               };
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
                                     "A failed call must be logged once as warning 3213");
    }

    /// <summary>
    /// Assert a call answered an unreadable body as failed with the fixed text and logged one warning 3213 with its exception
    /// </summary>
    /// <typeparam name="T">Result data type</typeparam>
    /// <param name="result">Result of the call</param>
    /// <param name="expectedMessage">Expected failure message</param>
    /// <param name="targetName">Target the warning names</param>
    /// <param name="logger">Captured logger</param>
    private static void AssertInvalidResponse<T>(ExternalOperationResult<T> result,
                                                 string expectedMessage,
                                                 string targetName,
                                                 TestLogger<DockerHubClient> logger)
    {
        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "An unreadable body must be answered as failed");
        Assert.AreEqual(expectedMessage, result.Message, "An unreadable body must be reported as an invalid response");

        var warning = Assert.ContainsSingle(entry => entry.EventId.Id == 3213 && entry.LogLevel == LogLevel.Warning,
                                            logger.Entries,
                                            "An unreadable body must be logged once as warning 3213");

        Assert.IsNotNull(warning.Exception, "The warning must carry the exception");
        Assert.StartsWith("Docker Hub ", warning.Message, "The warning must name Docker Hub");
        Assert.EndsWith($" request for {targetName} failed", warning.Message, "The warning must name the target of the call");
    }

    #endregion // Methods
}