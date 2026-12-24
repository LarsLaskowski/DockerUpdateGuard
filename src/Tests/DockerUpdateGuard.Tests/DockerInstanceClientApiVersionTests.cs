using System.Net;

using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Docker;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the API version negotiation of the operations of <see cref="DockerInstanceClient"/>
/// </summary>
[TestClass]
public class DockerInstanceClientApiVersionTests
{
    #region Constants

    /// <summary>
    /// Image reference of the inspect and history operations
    /// </summary>
    private const string ImageReference = "app:latest";

    /// <summary>
    /// Container list of two running containers on two local images
    /// </summary>
    private const string ContainerListJson = """
                                             [
                                               { "Id": "c1", "Names": ["/one"], "Image": "app:1", "ImageID": "sha256:a", "State": "running" },
                                               { "Id": "c2", "Names": ["/two"], "Image": "app:2", "ImageID": "sha256:b", "State": "running" }
                                             ]
                                             """;

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Test context
    /// </summary>
    public TestContext TestContext { get; set; } = null!;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Verify every operation repeats its refused request under the engine's minimum, sends the later requests under it and succeeds
    /// </summary>
    /// <param name="operation">Operation</param>
    /// <param name="firstPath">Path of the operation's first request without the version prefix</param>
    /// <param name="laterPaths">Paths of the later requests without the version prefix, separated by a pipe</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("Discovery", "containers/json?all=1", "images/sha256%3Aa/json|images/sha256%3Ab/json")]
    [DataRow("Sampling", "containers/json", "containers/c1/stats?stream=false|containers/c2/stats?stream=false")]
    [DataRow("Inspect", "images/app%3Alatest/json", "")]
    [DataRow("History", "images/app%3Alatest/history", "")]
    [DataRow("HostInfo", "info", "")]
    public async Task DockerInstanceClientOperationWhenEngineRefusesDefaultVersionUsesEngineMinimumAsync(string operation, string firstPath, string laterPaths)
    {
        var paths = new List<string>();
        using var httpClient = CreateEngineClient(paths, () => DockerEngineVersionAnswers.Sample);
        using var client = new DockerInstanceClient(new TestLogger<DockerInstanceClient>(), (_, _) => httpClient);

        var (status, message) = await RunOperationAsync(client, operation, TestContext.CancellationToken).ConfigureAwait(false);

        var expected = new List<string>
                       {
                           $"/v1.41/{firstPath}",
                           "/version",
                           $"/v1.44/{firstPath}"
                       };

        expected.AddRange(laterPaths.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(path => $"/v1.44/{path}"));

        Assert.AreEqual(ExternalOperationStatus.Succeeded, status, $"{operation} must succeed under the engine's minimum: {message}");
        Assert.AreSequenceEqual([.. expected],
                                [.. paths],
                                $"{operation} must repeat the refused request and send every later request under 1.44");
    }

    /// <summary>
    /// Verify every operation fails with its frame and the fixed reason when no common version exists, and sends nothing after the version request
    /// </summary>
    /// <param name="operation">Operation</param>
    /// <param name="newest">Newest version of the engine</param>
    /// <param name="minimum">Minimum version of the engine</param>
    /// <param name="expectedMessage">Expected failure message</param>
    /// <param name="eventId">Expected event identifier of the failure log entry</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("Discovery", "1.23", "1.12", "Docker container discovery failed for 'Production': no common API version: the engine's newest is older than 1.24", 3104)]
    [DataRow("Discovery", "1.60", "1.58", "Docker container discovery failed for 'Production': no common API version: the engine's oldest is newer than 1.57", 3104)]
    [DataRow("Sampling", "1.23", "1.12", "Docker container resource sampling failed for 'Production': no common API version: the engine's newest is older than 1.24", 3107)]
    [DataRow("Sampling", "1.60", "1.58", "Docker container resource sampling failed for 'Production': no common API version: the engine's oldest is newer than 1.57", 3107)]
    [DataRow("Inspect", "1.23", "1.12", "Docker image inspect failed for 'Production': no common API version: the engine's newest is older than 1.24", 3108)]
    [DataRow("Inspect", "1.60", "1.58", "Docker image inspect failed for 'Production': no common API version: the engine's oldest is newer than 1.57", 3108)]
    [DataRow("History", "1.23", "1.12", "Docker image history failed for 'Production': no common API version: the engine's newest is older than 1.24", 3109)]
    [DataRow("History", "1.60", "1.58", "Docker image history failed for 'Production': no common API version: the engine's oldest is newer than 1.57", 3109)]
    [DataRow("HostInfo", "1.23", "1.12", "Docker host info request failed for 'Production': no common API version: the engine's newest is older than 1.24", 3110)]
    [DataRow("HostInfo", "1.60", "1.58", "Docker host info request failed for 'Production': no common API version: the engine's oldest is newer than 1.57", 3110)]
    public async Task DockerInstanceClientOperationWhenNoCommonApiVersionExistsReturnsFailedAsync(string operation,
                                                                                                  string newest,
                                                                                                  string minimum,
                                                                                                  string expectedMessage,
                                                                                                  int eventId)
    {
        var paths = new List<string>();
        var logger = new TestLogger<DockerInstanceClient>();
        var versionBody = DockerEngineVersionAnswers.CreateVersionBody($"\"{newest}\"", $"\"{minimum}\"");
        using var httpClient = CreateEngineClient(paths, () => versionBody);
        using var client = new DockerInstanceClient(logger, (_, _) => httpClient);

        var (status, message) = await RunOperationAsync(client, operation, TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, status, "Without a common version the operation must fail");
        Assert.AreEqual(expectedMessage, message, "The failure must carry the operation's frame and the fixed reason");
        Assert.HasCount(2, paths, "Only the refused request and the version request must be sent");
        Assert.AreEqual("/version", paths[1], "No request must follow the version request");
        Assert.ContainsSingle(entry => entry.EventId.Id == eventId,
                              logger.Entries,
                              "The failure must be logged as the operation's usual failure");
    }

    /// <summary>
    /// Verify discovery reads the engine's version once per operation and the next operation starts with 1.41 again
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task DockerInstanceClientDiscoverContainersAsyncReadsEngineVersionOncePerOperationAsync()
    {
        var paths = new List<string>();
        var versionBody = DockerEngineVersionAnswers.Sample;
        using var httpClient = CreateEngineClient(paths, () => versionBody, "/images/sha256%3Ab/json");
        using var client = new DockerInstanceClient(new TestLogger<DockerInstanceClient>(), (_, _) => httpClient);

        var first = await client.DiscoverContainersAsync(CreateInstanceOptions(), TestContext.CancellationToken).ConfigureAwait(false);

        versionBody = DockerEngineVersionAnswers.CreateVersionBody("\"1.57\"", "\"1.50\"");

        var second = await client.DiscoverContainersAsync(CreateInstanceOptions(), TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, first.Status, "The first discovery must succeed");
        Assert.AreEqual(ExternalOperationStatus.Succeeded, second.Status, "The second discovery must succeed");
        Assert.AreSequenceEqual([
                                    "/v1.41/containers/json?all=1",
                                    "/version",
                                    "/v1.44/containers/json?all=1",
                                    "/v1.44/images/sha256%3Aa/json",
                                    "/v1.44/images/sha256%3Ab/json",
                                    "/v1.41/containers/json?all=1",
                                    "/version",
                                    "/v1.50/containers/json?all=1",
                                    "/v1.50/images/sha256%3Aa/json",
                                    "/v1.50/images/sha256%3Ab/json"
                                ],
                                [.. paths],
                                "Each operation must read the version at most once, also when a later request is refused, and use its own answer");
    }

    /// <summary>
    /// Verify resource sampling of two containers reads the engine's version once and sends every stats request under it
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task DockerInstanceClientCollectContainerResourceUsageAsyncReadsEngineVersionOncePerOperationAsync()
    {
        var paths = new List<string>();
        using var httpClient = CreateEngineClient(paths, () => DockerEngineVersionAnswers.Sample);
        using var client = new DockerInstanceClient(new TestLogger<DockerInstanceClient>(), (_, _) => httpClient);

        var result = await client.CollectContainerResourceUsageAsync(CreateInstanceOptions(), TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "Sampling must succeed under the engine's minimum");
        Assert.IsNotNull(result.Data, "Sampling must return the samples");
        Assert.HasCount(2, result.Data, "Both containers must be sampled");
        Assert.AreSequenceEqual([
                                    "/v1.41/containers/json",
                                    "/version",
                                    "/v1.44/containers/json",
                                    "/v1.44/containers/c1/stats?stream=false",
                                    "/v1.44/containers/c2/stats?stream=false"
                                ],
                                [.. paths],
                                "One version request must serve the list and every stats request");
    }

    /// <summary>
    /// Verify a timeout or transport failure of the version request or of the repeated request ends the operation as that failure of its first request does
    /// </summary>
    /// <param name="operation">Operation</param>
    /// <param name="phase">Failing request: Version or Repetition</param>
    /// <param name="failureKind">Kind of the failure: Timeout or Transport</param>
    /// <param name="expectedMessage">Expected failure message</param>
    /// <param name="eventId">Expected event identifier of the only log entry, or zero for none</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow("Discovery", "Version", "Timeout", "Docker container discovery for 'Production' timed out after 1 seconds", 3105)]
    [DataRow("Sampling", "Version", "Timeout", "Docker container resource sampling timed out for 'Production' after 1 seconds", 0)]
    [DataRow("Inspect", "Version", "Timeout", "Docker image inspect for 'app:latest' timed out after 1 seconds", 0)]
    [DataRow("History", "Version", "Timeout", "Docker image history for 'app:latest' timed out after 1 seconds", 0)]
    [DataRow("HostInfo", "Version", "Timeout", "Docker host info request timed out for 'Production' after 1 seconds", 0)]
    [DataRow("Discovery", "Version", "Transport", "Docker container discovery failed for 'Production': connection failed", 3104)]
    [DataRow("Sampling", "Version", "Transport", "Docker container resource sampling failed for 'Production': connection failed", 3107)]
    [DataRow("Inspect", "Version", "Transport", "Docker image inspect failed for 'Production': connection failed", 3108)]
    [DataRow("History", "Version", "Transport", "Docker image history failed for 'Production': connection failed", 3109)]
    [DataRow("HostInfo", "Version", "Transport", "Docker host info request failed for 'Production': connection failed", 3110)]
    [DataRow("Discovery", "Repetition", "Timeout", "Docker container discovery for 'Production' timed out after 1 seconds", 3105)]
    [DataRow("HostInfo", "Repetition", "Timeout", "Docker host info request timed out for 'Production' after 1 seconds", 0)]
    [DataRow("Discovery", "Repetition", "Transport", "Docker container discovery failed for 'Production': connection failed", 3104)]
    [DataRow("Sampling", "Repetition", "Transport", "Docker container resource sampling failed for 'Production': connection failed", 3107)]
    [DataRow("Inspect", "Repetition", "Transport", "Docker image inspect failed for 'Production': connection failed", 3108)]
    [DataRow("History", "Repetition", "Transport", "Docker image history failed for 'Production': connection failed", 3109)]
    [DataRow("HostInfo", "Repetition", "Transport", "Docker host info request failed for 'Production': connection failed", 3110)]
    public async Task DockerInstanceClientOperationWhenVersionRequestFailsReportsOperationFailureAsync(string operation,
                                                                                                       string phase,
                                                                                                       string failureKind,
                                                                                                       string expectedMessage,
                                                                                                       int eventId)
    {
        var paths = new List<string>();
        var logger = new TestLogger<DockerInstanceClient>();
        using var httpClient = DockerEngineVersionAnswers.CreateRecordingClient(paths,
                                                                                (path, cancellationToken) => AnswerFailingAsync(path, phase, failureKind, cancellationToken));
        using var client = new DockerInstanceClient(logger, (_, _) => httpClient);

        var (status, message) = await RunOperationAsync(client, operation, TestContext.CancellationToken, 1).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, status, "The operation must fail");
        Assert.AreEqual(expectedMessage, message, "The failure must be reported as that of the first request");
        Assert.HasCount(phase == "Version" ? 2 : 3, paths, $"The {phase} request must be the last one sent");

        int[] expectedEventIds = eventId == 0 ? [] : [eventId];

        Assert.AreSequenceEqual(expectedEventIds,
                                [.. logger.Entries.Select(entry => entry.EventId.Id)],
                                "The log must be that of the same failure of the first request");
    }

    /// <summary>
    /// Verify a cancellation of the caller while the version request is pending propagates and is not logged as a failed discovery
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task DockerInstanceClientDiscoverContainersAsyncWhenCancelledDuringVersionRequestThrowsAsync()
    {
        var paths = new List<string>();
        var logger = new TestLogger<DockerInstanceClient>();
        using var cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        using var httpClient = DockerEngineVersionAnswers.CreateRecordingClient(paths,
                                                                                async (path, cancellationToken) =>
                                                                                {
                                                                                    if (path == "/version")
                                                                                    {
                                                                                        await cancellationTokenSource.CancelAsync().ConfigureAwait(false);
                                                                                        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
                                                                                    }

                                                                                    return DockerEngineVersionAnswers.CreateResponse(HttpStatusCode.BadRequest, DockerEngineVersionAnswers.Refusal);
                                                                                });
        using var client = new DockerInstanceClient(logger, (_, _) => httpClient);

        await Assert.ThrowsAsync<OperationCanceledException>(() => client.DiscoverContainersAsync(CreateInstanceOptions(), cancellationTokenSource.Token),
                                                             "A cancellation during the version request must propagate")
                    .ConfigureAwait(false);

        Assert.AreSequenceEqual(["/v1.41/containers/json?all=1", "/version"], [.. paths], "The cancelled request must be the version request");
        Assert.IsEmpty(logger.Entries, "A cancellation must not be logged");
    }

    /// <summary>
    /// Create the options of an enabled Docker instance
    /// </summary>
    /// <returns>Instance options</returns>
    private static DockerInstanceOptions CreateInstanceOptions()
    {
        return new DockerInstanceOptions
               {
                   Name = "Production",
                   BaseUrl = "https://docker.example.test",
                   Enabled = true,
               };
    }

    /// <summary>
    /// Create an HTTP client of an engine that refuses 1.41 and answers every other version
    /// </summary>
    /// <param name="paths">Receives the path and query of every request</param>
    /// <param name="versionBody">Body of the version answer at the time of the request</param>
    /// <param name="refusedSuffix">Path without version prefix that is refused under every version, or null</param>
    /// <returns>HTTP client</returns>
    private static HttpClient CreateEngineClient(List<string> paths, Func<string> versionBody, string? refusedSuffix = null)
    {
        return DockerEngineVersionAnswers.CreateRecordingClient(paths,
                                                                (path, _) => Task.FromResult(path == "/version"
                                                                                                 ? DockerEngineVersionAnswers.CreateResponse(HttpStatusCode.OK, versionBody())
                                                                                                 : CreateEngineResponse(path, refusedSuffix)));
    }

    /// <summary>
    /// Create the engine's answer of a versioned request
    /// </summary>
    /// <param name="path">Path and query with the version prefix</param>
    /// <param name="refusedSuffix">Path without version prefix that is refused under every version, or null</param>
    /// <returns>Response</returns>
    private static HttpResponseMessage CreateEngineResponse(string path, string? refusedSuffix)
    {
        var suffix = path[path.IndexOf('/', 1)..];

        if (path.StartsWith("/v1.41/", StringComparison.Ordinal) || suffix == refusedSuffix)
        {
            return DockerEngineVersionAnswers.CreateResponse(HttpStatusCode.BadRequest, DockerEngineVersionAnswers.Refusal);
        }

        var body = suffix switch
                   {
                       "/info" => """{ "MemTotal": 123 }""",
                       _ when suffix.StartsWith("/containers/json", StringComparison.Ordinal) => ContainerListJson,
                       _ when suffix.Contains("/stats", StringComparison.Ordinal) => """{ "read": "2025-06-01T12:00:00Z", "memory_stats": { "usage": 1000, "limit": 2000 } }""",
                       _ when suffix.EndsWith("/history", StringComparison.Ordinal) => """[{ "Created": 1398108230, "CreatedBy": "RUN true" }]""",
                       _ => """{ "RepoDigests": [] }""",
                   };

        return DockerEngineVersionAnswers.CreateResponse(HttpStatusCode.OK, body);
    }

    /// <summary>
    /// Refuse the first request, answer the version and fail the version request or the repetition
    /// </summary>
    /// <param name="path">Path and query of the request</param>
    /// <param name="phase">Failing request: Version or Repetition</param>
    /// <param name="failureKind">Kind of the failure: Timeout or Transport</param>
    /// <param name="cancellationToken">Cancellation token of the request</param>
    /// <returns>Response</returns>
    private static async Task<HttpResponseMessage> AnswerFailingAsync(string path, string phase, string failureKind, CancellationToken cancellationToken)
    {
        if (path.StartsWith("/v1.41/", StringComparison.Ordinal))
        {
            return DockerEngineVersionAnswers.CreateResponse(HttpStatusCode.BadRequest, DockerEngineVersionAnswers.Refusal);
        }

        if (path == "/version" && phase == "Repetition")
        {
            return DockerEngineVersionAnswers.CreateResponse(HttpStatusCode.OK, DockerEngineVersionAnswers.Sample);
        }

        if (failureKind == "Timeout")
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
        }

        throw new HttpRequestException("connection refused");
    }

    /// <summary>
    /// Run one operation of the client
    /// </summary>
    /// <param name="client">Client</param>
    /// <param name="operation">Operation: Discovery, Sampling, Inspect, History or HostInfo</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <param name="requestTimeoutSeconds">Request timeout of the instance</param>
    /// <returns>Status and message of the result</returns>
    private static async Task<(ExternalOperationStatus Status, string? Message)> RunOperationAsync(DockerInstanceClient client,
                                                                                                   string operation,
                                                                                                   CancellationToken cancellationToken,
                                                                                                   int requestTimeoutSeconds = 30)
    {
        var instanceOptions = CreateInstanceOptions();

        instanceOptions.RequestTimeoutSeconds = requestTimeoutSeconds;

        return operation switch
               {
                   "Discovery" => Summarize(await client.DiscoverContainersAsync(instanceOptions, cancellationToken).ConfigureAwait(false)),
                   "Sampling" => Summarize(await client.CollectContainerResourceUsageAsync(instanceOptions, cancellationToken).ConfigureAwait(false)),
                   "Inspect" => Summarize(await client.InspectImageAsync(instanceOptions, ImageReference, cancellationToken).ConfigureAwait(false)),
                   "History" => Summarize(await client.GetImageHistoryAsync(instanceOptions, ImageReference, cancellationToken).ConfigureAwait(false)),
                   "HostInfo" => Summarize(await client.GetHostMemoryTotalAsync(instanceOptions, cancellationToken).ConfigureAwait(false)),
                   _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unknown operation"),
               };
    }

    /// <summary>
    /// Reduce an operation result to its status and message
    /// </summary>
    /// <typeparam name="T">Data type</typeparam>
    /// <param name="result">Result</param>
    /// <returns>Status and message</returns>
    private static (ExternalOperationStatus Status, string? Message) Summarize<T>(ExternalOperationResult<T> result)
    {
        return (result.Status, result.Message);
    }

    #endregion // Methods
}