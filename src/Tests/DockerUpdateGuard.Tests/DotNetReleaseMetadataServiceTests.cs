using System.Net;
using System.Text.Json;

using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="DotNetReleaseMetadataService"/>
/// </summary>
[TestClass]
public partial class DotNetReleaseMetadataServiceTests
{
    #region Properties

    /// <summary>
    /// Context for the tests
    /// </summary>
    public TestContext TestContext { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Verify an end-of-life date without an offset is reported as midnight UTC of that date
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [OSCondition(OperatingSystems.Linux)]
    public async Task DotNetReleaseMetadataServiceGetChannelReleaseAsyncEndOfLifeDateWithoutOffsetReadsUtcMidnightAsync()
    {
        using var handler = new StaticHttpJsonMessageHandler("""
                                                             {
                                                               "releases-index": [
                                                                 {
                                                                   "channel-version": "9.0",
                                                                   "latest-runtime": "9.0.15",
                                                                   "latest-release-date": "2025-06-10",
                                                                   "security": false,
                                                                   "support-phase": "eol",
                                                                   "eol-date": "2026-05-12",
                                                                   "releases.json": "https://example.test/9.0/releases.json"
                                                                 }
                                                               ]
                                                             }
                                                             """);
        using var httpClient = new HttpClient(handler)
                               {
                                   BaseAddress = new Uri("https://dotnet.example.test/"),
                               };

        var service = new DotNetReleaseMetadataService(httpClient, new TestLogger<DotNetReleaseMetadataService>());

        ExternalOperationResult<DotNetChannelReleaseData> result;

        using (new LocalTimeZoneScope("Etc/GMT+5"))
        {
            result = await service.GetChannelReleaseAsync("9.0", TestContext.CancellationToken).ConfigureAwait(false);
        }

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "The lookup must succeed");
        Assert.IsNotNull(result.Data, "The lookup must return the channel");
        Assert.IsNotNull(result.Data.EndOfLifeDateUtc, "The end of life must be known");
        Assert.AreEqual(new DateTimeOffset(2026, 5, 12, 0, 0, 0, TimeSpan.Zero), result.Data.EndOfLifeDateUtc.Value, "An end-of-life date must be midnight UTC of that date");
        Assert.AreEqual(TimeSpan.Zero, result.Data.EndOfLifeDateUtc.Value.Offset, "The end of life must be kept with offset zero");
    }

    /// <summary>
    /// Verify the release index resolves the latest runtime for a channel
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task DotNetReleaseMetadataServiceGetChannelReleaseAsyncReturnsLatestRuntimeAsync()
    {
        var handler = new StaticHttpJsonMessageHandler("""
                                                       {
                                                         "releases-index": [
                                                           {
                                                             "channel-version": "9.0",
                                                             "latest-runtime": "9.0.15",
                                                             "latest-release-date": "2025-06-10",
                                                             "security": true,
                                                             "support-phase": "active",
                                                             "eol-date": "2026-05-12",
                                                             "releases.json": "https://example.test/9.0/releases.json"
                                                           }
                                                         ]
                                                       }
                                                       """);
        var httpClient = new HttpClient(handler)
                         {
                             BaseAddress = new Uri("https://dotnet.example.test/"),
                         };

        try
        {
            var service = new DotNetReleaseMetadataService(httpClient,
                                                           new TestLogger<DotNetReleaseMetadataService>());

            var result = await service.GetChannelReleaseAsync("9.0", CancellationToken.None)
                                      .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Succeeded,
                            result.Status,
                            "The release metadata service must succeed when the releases index is available");
            Assert.IsNotNull(result.Data, "The release metadata service must return normalized channel metadata");
            Assert.AreEqual(new Version(9, 0, 15),
                            result.Data.LatestRuntimeVersion,
                            "The release metadata service must parse the latest runtime version");
            Assert.IsTrue(result.Data.IsSecurityRelease,
                          "The release metadata service must expose the security flag from the feed");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify missing channels produce a not-found result
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task DotNetReleaseMetadataServiceGetChannelReleaseAsyncForMissingChannelReturnsNotFoundAsync()
    {
        var handler = new StaticHttpJsonMessageHandler("""
                                                       {
                                                         "releases-index": []
                                                       }
                                                       """);

        var httpClient = new HttpClient(handler)
                         {
                             BaseAddress = new Uri("https://dotnet.example.test/"),
                         };

        try
        {
            var service = new DotNetReleaseMetadataService(httpClient,
                                                           new TestLogger<DotNetReleaseMetadataService>());

            var result = await service.GetChannelReleaseAsync("9.0", CancellationToken.None)
                                      .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.NotFound,
                            result.Status,
                            "Missing channels must return a not-found result instead of a false positive");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify an unreachable release feed reports the fixed connection-failed reason
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task DotNetReleaseMetadataServiceGetChannelReleaseAsyncWhenTransportFailsReportsConnectionFailedAsync()
    {
        var injected = new HttpRequestException(HttpRequestError.ConnectionError, "Connection refused (dotnet.internal.test:443)");
        var logger = new TestLogger<DotNetReleaseMetadataService>();

        using var handler = new RetryProbeHttpMessageHandler([null], HttpStatusCode.OK)
                            {
                                FailureFactory = () => injected,
                            };
        using var httpClient = new HttpClient(handler)
                               {
                                   BaseAddress = new Uri("https://dotnet.example.test/"),
                               };

        var service = new DotNetReleaseMetadataService(httpClient, logger);

        var result = await service.GetChannelReleaseAsync("9.0", CancellationToken.None)
                                  .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "An unreachable release feed must fail the lookup");
        Assert.AreEqual("Loading .NET release metadata failed: connection failed", result.Message, "A transport failure must report the fixed connection-failed reason");
        Assert.IsNotNull(result.Message, "A failed result must carry a message");
        Assert.DoesNotContain("internal.test", result.Message, "The exception text must not reach the result message");
        Assert.Contains(entry => ReferenceEquals(entry.Exception, injected),
                        logger.Entries,
                        "The transport failure must still be logged with the exception");
    }

    /// <summary>
    /// Verify a malformed release index reports the fixed invalid-response reason
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task DotNetReleaseMetadataServiceGetChannelReleaseAsyncWhenIndexIsMalformedReportsInvalidResponseAsync()
    {
        using var handler = new StaticHttpJsonMessageHandler("{ \"releases-index\": [ internal.test");
        using var httpClient = new HttpClient(handler)
                               {
                                   BaseAddress = new Uri("https://dotnet.example.test/"),
                               };

        var service = new DotNetReleaseMetadataService(httpClient, new TestLogger<DotNetReleaseMetadataService>());

        var result = await service.GetChannelReleaseAsync("9.0", CancellationToken.None)
                                  .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A malformed release index must fail the lookup");
        Assert.AreEqual("Loading .NET release metadata failed: invalid response", result.Message, "A malformed index must report the fixed invalid-response reason");
        Assert.IsNotNull(result.Message, "A failed result must carry a message");
        Assert.DoesNotContain("internal.test", result.Message, "The parser text must not reach the result message");
    }

    /// <summary>
    /// Verify a malformed release index is logged with the fixed JSON message and none of the index's text
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task DotNetReleaseMetadataServiceGetChannelReleaseAsyncWhenIndexIsMalformedLogsFixedJsonMessageAsync()
    {
        var body = JsonParseFailureAssert.CreateForgedLineBody();

        JsonParseFailureAssert.CarriesForgedLine(body);

        var logger = new TestLogger<DotNetReleaseMetadataService>();

        using var handler = new StaticHttpJsonMessageHandler(body);
        using var httpClient = new HttpClient(handler)
                               {
                                   BaseAddress = new Uri("https://dotnet.example.test/"),
                               };

        var service = new DotNetReleaseMetadataService(httpClient, logger);

        await service.GetChannelReleaseAsync("9.0", TestContext.CancellationToken).ConfigureAwait(false);

        var loadFailure = Assert.ContainsSingle(entry => entry.EventId.Id == 2101,
                                                logger.Entries,
                                                "A malformed release index must be logged once as load failure 2101");

        JsonParseFailureAssert.IsForgedLineRewritten(loadFailure.Exception, "Load failure 2101");
    }

    /// <summary>
    /// Verify a cancelled caller token is reported as cancelled without throwing
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task DotNetReleaseMetadataServiceGetChannelReleaseAsyncWhenCallerCancelsReportsCancelledAsync()
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);

        await cts.CancelAsync().ConfigureAwait(false);

        var token = cts.Token;

        using var handler = new RetryProbeHttpMessageHandler([null], HttpStatusCode.OK)
                            {
                                FailureFactory = () => new TaskCanceledException("A task was canceled. internal.test", null, token),
                            };
        using var httpClient = new HttpClient(handler)
                               {
                                   BaseAddress = new Uri("https://dotnet.example.test/"),
                               };

        var service = new DotNetReleaseMetadataService(httpClient, new TestLogger<DotNetReleaseMetadataService>());

        var result = await service.GetChannelReleaseAsync("9.0", token)
                                  .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A cancelled lookup must end as failed instead of throwing");
        Assert.AreEqual("Loading .NET release metadata failed: cancelled", result.Message, "A cancelled caller token must report the fixed cancelled reason");
        Assert.IsNotNull(result.Message, "A failed result must carry a message");
        Assert.DoesNotContain("internal.test", result.Message, "The exception text must not reach the result message");
    }

    /// <summary>
    /// Verify a failed release feed answer with a long body reports an excerpt of the body
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task DotNetReleaseMetadataServiceGetChannelReleaseAsyncWhenErrorBodyIsLongReturnsBoundedExcerptAsync()
    {
        using var handler = new DelegateHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)
                                                                {
                                                                    Content = new StringContent(new string('x', OversizedRemoteText.BodyLength)),
                                                                });
        using var httpClient = new HttpClient(handler)
                               {
                                   BaseAddress = new Uri("https://feed.example.test/"),
                               };

        var service = new DotNetReleaseMetadataService(httpClient, new TestLogger<DotNetReleaseMetadataService>());

        var result = await service.GetChannelReleaseAsync("9.0", TestContext.CancellationToken)
                                  .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A Bad Request answer must fail the lookup");
        Assert.AreEqual($"The .NET release index returned 400: {OversizedRemoteText.CreateExpectedExcerpt()}",
                        result.Message,
                        "The failure message must keep its text and carry the first 500 characters of the body followed by the ellipsis");
    }

    /// <summary>
    /// Verify a loaded index serves repeated and further channel requests without another download
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task DotNetReleaseMetadataServiceGetChannelReleaseAsyncWhenIndexIsLoadedServesCacheAsync()
    {
        var requests = 0;
        using var handler = new DelegateHttpMessageHandler(_ =>
                                                           {
                                                               requests++;

                                                               return new HttpResponseMessage(HttpStatusCode.OK)
                                                                      {
                                                                          Content = new StringContent("{\"releases-index\":[{\"channel-version\":\"9.0\",\"latest-runtime\":\"9.0.15\"}]}"),
                                                                      };
                                                           });
        using var httpClient = new HttpClient(handler)
                               {
                                   BaseAddress = new Uri("https://dotnet.example.test/"),
                               };
        var service = new DotNetReleaseMetadataService(httpClient, new TestLogger<DotNetReleaseMetadataService>());

        var first = await service.GetChannelReleaseAsync("9.0", CancellationToken.None)
                                 .ConfigureAwait(false);
        var cached = await service.GetChannelReleaseAsync("9.0", CancellationToken.None)
                                  .ConfigureAwait(false);
        var missing = await service.GetChannelReleaseAsync("1.0", CancellationToken.None)
                                   .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, first.Status, "The first request must succeed");
        Assert.AreEqual(ExternalOperationStatus.Succeeded, cached.Status, "The cached request must succeed");
        Assert.AreEqual(ExternalOperationStatus.NotFound, missing.Status, "A channel missing from the loaded index must be not found");
        Assert.AreEqual(1, requests, "The index must be downloaded once");
    }

    /// <summary>
    /// Verify an index without a releases-index array is reported as failed
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task DotNetReleaseMetadataServiceGetChannelReleaseAsyncWhenIndexHasNoReleasesArrayReturnsFailedAsync()
    {
        using var handler = new StaticHttpJsonMessageHandler("{}");
        using var httpClient = new HttpClient(handler)
                               {
                                   BaseAddress = new Uri("https://dotnet.example.test/"),
                               };
        var service = new DotNetReleaseMetadataService(httpClient, new TestLogger<DotNetReleaseMetadataService>());

        var result = await service.GetChannelReleaseAsync("9.0", CancellationToken.None)
                                  .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "An index without a releases-index array must fail");
        Assert.AreEqual("The .NET release index does not contain a valid releases-index array", result.Message, "The failure must name the missing array");
    }

    /// <summary>
    /// Verify an index whose root is not a JSON object reports the fixed invalid-response reason
    /// </summary>
    /// <param name="body">Index body</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("[]")]
    [DataRow("\"text\"")]
    [DataRow("42")]
    [DataRow("true")]
    [DataRow("false")]
    [DataRow("null")]
    public async Task DotNetReleaseMetadataServiceGetChannelReleaseAsyncWhenIndexRootIsNotAnObjectReportsInvalidResponseAsync(string body)
    {
        using var handler = new StaticHttpJsonMessageHandler(body);
        using var httpClient = new HttpClient(handler)
                               {
                                   BaseAddress = new Uri("https://dotnet.example.test/"),
                               };
        var service = new DotNetReleaseMetadataService(httpClient, new TestLogger<DotNetReleaseMetadataService>());

        var result = await service.GetChannelReleaseAsync("9.0", TestContext.CancellationToken)
                                  .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "An index whose root is not an object must fail the lookup");
        Assert.AreEqual("Loading .NET release metadata failed: invalid response", result.Message, "A root that is not an object must report the fixed invalid-response reason");
    }

    /// <summary>
    /// Verify an index whose root is not a JSON object is logged with the fixed refusal and no inner exception
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task DotNetReleaseMetadataServiceGetChannelReleaseAsyncWhenIndexRootIsNotAnObjectLogsFixedRefusalAsync()
    {
        var logger = new TestLogger<DotNetReleaseMetadataService>();

        using var handler = new StaticHttpJsonMessageHandler("[]");
        using var httpClient = new HttpClient(handler)
                               {
                                   BaseAddress = new Uri("https://dotnet.example.test/"),
                               };
        var service = new DotNetReleaseMetadataService(httpClient, logger);

        await service.GetChannelReleaseAsync("9.0", TestContext.CancellationToken).ConfigureAwait(false);

        var loadFailure = Assert.ContainsSingle(entry => entry.EventId.Id == 2101,
                                                logger.Entries,
                                                "A root that is not an object must be logged once as load failure 2101");

        Assert.IsInstanceOfType<JsonException>(loadFailure.Exception, "The warning must carry the refusal of a root that is not an object");
        Assert.AreEqual("The remote response is not a JSON object", loadFailure.Exception.Message, "The refusal must carry its fixed message");
        Assert.IsNull(loadFailure.Exception.InnerException, "The refusal must carry no inner exception");
    }

    /// <summary>
    /// Verify an index with a string that does not decode reports the fixed invalid-response reason
    /// </summary>
    /// <param name="body">Index body</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("""{"releases-index":[{"channel-version":"9\ud800","latest-runtime":"9.0.15"}]}""")]
    [DataRow("""{"releases-index":[{"channel-version":"9.0","latest-runtime":"9.0.15","unread":"a\ud800b"}]}""")]
    public async Task DotNetReleaseMetadataServiceGetChannelReleaseAsyncWhenIndexStringDoesNotDecodeReportsInvalidResponseAsync(string body)
    {
        Assert.Contains("\\ud800", body, "The test input must carry the escaped lone surrogate");

        using var handler = new StaticHttpJsonMessageHandler(body);
        using var httpClient = new HttpClient(handler)
                               {
                                   BaseAddress = new Uri("https://dotnet.example.test/"),
                               };
        var service = new DotNetReleaseMetadataService(httpClient, new TestLogger<DotNetReleaseMetadataService>());

        var result = await service.GetChannelReleaseAsync("9.0", TestContext.CancellationToken)
                                  .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A string that does not decode must fail the lookup");
        Assert.AreEqual("Loading .NET release metadata failed: invalid response", result.Message, "A string that does not decode must report the fixed invalid-response reason");
    }

    /// <summary>
    /// Verify an index entry that is not a JSON object is left out and a valid entry beside it is returned
    /// </summary>
    /// <param name="entry">Entry that is not an object</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("42")]
    [DataRow("\"text\"")]
    [DataRow("[]")]
    [DataRow("null")]
    [DataRow("true")]
    public async Task DotNetReleaseMetadataServiceGetChannelReleaseAsyncWhenIndexEntryIsNotAnObjectLeavesItOutAsync(string entry)
    {
        var body = $$"""{"releases-index":[{{entry}},{"channel-version":"9.0","latest-runtime":"9.0.15"}]}""";

        using var handler = new StaticHttpJsonMessageHandler(body);
        using var httpClient = new HttpClient(handler)
                               {
                                   BaseAddress = new Uri("https://dotnet.example.test/"),
                               };
        var service = new DotNetReleaseMetadataService(httpClient, new TestLogger<DotNetReleaseMetadataService>());

        var result = await service.GetChannelReleaseAsync("9.0", TestContext.CancellationToken)
                                  .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "An entry that is not an object must not fail the index");
        Assert.IsNotNull(result.Data, "The valid entry beside it must be returned");
        Assert.AreEqual(new Version(9, 0, 15), result.Data.LatestRuntimeVersion, "The valid entry must carry its latest runtime");
    }

    #endregion // Methods
}