using System.IO.Pipelines;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using DockerUpdateGuard.DockerHub;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Images.Helper;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.Extensions.Logging;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="OciRegistryClient"/>
/// </summary>
[TestClass]
public partial class OciRegistryClientTests
{
    #region Constants

    /// <summary>
    /// Registry that matches the host grammar and has 201 characters, one over the limit
    /// </summary>
    private const string OverlongRegistry = "abcd.abcd.abcd.abcd.abcd.abcd.abcd.abcd.abcd.abcd."
                                            + "abcd.abcd.abcd.abcd.abcd.abcd.abcd.abcd.abcd.abcd."
                                            + "abcd.abcd.abcd.abcd.abcd.abcd.abcd.abcd.abcd.abcd."
                                            + "abcd.abcd.abcd.abcd.abcd.abcd.abcd.abcd.abcd.abcd."
                                            + "a";

    /// <summary>
    /// Escape of a lone high surrogate
    /// </summary>
    private const string LoneSurrogateEscape = """\ud800""";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Context for the tests
    /// </summary>
    public TestContext TestContext { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Verify the OCI calls refuse Docker Hub as unsupported without a request
    /// </summary>
    /// <param name="operation">Name of the call</param>
    /// <returns>Task</returns>
    [TestMethod]
    [DataRow("Tag")]
    [DataRow("Tags")]
    [DataRow("Configuration")]
    public async Task OciRegistryClientCallsWhenRegistryIsDockerHubReturnUnsupportedAsync(string operation)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());
        var imageReference = new ImageReference
                             {
                                 Registry = "docker.io",
                                 Repository = "acme/api",
                                 Tag = "latest",
                             };

        ExternalOperationStatus status;
        string? message;

        switch (operation)
        {
            case "Tag":
                {
                    var result = await client.GetTagAsync(imageReference, "linux", "amd64", CancellationToken.None).ConfigureAwait(false);

                    (status, message) = (result.Status, result.Message);
                }

                break;

            case "Tags":
                {
                    var result = await client.GetTagsAsync("docker.io", "acme/api", cancellationToken: CancellationToken.None).ConfigureAwait(false);

                    (status, message) = (result.Status, result.Message);
                }

                break;

            default:
                {
                    var result = await client.GetImageConfigurationAsync(imageReference, CancellationToken.None).ConfigureAwait(false);

                    (status, message) = (result.Status, result.Message);
                }

                break;
        }

        Assert.AreEqual(ExternalOperationStatus.Unsupported, status, $"The {operation} call must refuse Docker Hub");
        Assert.AreEqual("Registry 'docker.io' is not supported by the OCI registry adapter", message, "The refusal must name the registry");
        Assert.IsEmpty(handler.Requests, "No request may be sent for Docker Hub");
    }

    /// <summary>
    /// Verify a tag lookup carries the status of a manifest answer that is not a success
    /// </summary>
    /// <param name="statusCode">Status of the manifest answer</param>
    /// <param name="expected">Expected status of the lookup</param>
    /// <returns>Task</returns>
    [TestMethod]
    [DataRow(HttpStatusCode.NotFound, ExternalOperationStatus.NotFound)]
    [DataRow(HttpStatusCode.InternalServerError, ExternalOperationStatus.Failed)]
    public async Task OciRegistryClientGetTagAsyncWhenManifestAnswersErrorCarriesStatusAsync(HttpStatusCode statusCode, ExternalOperationStatus expected)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/latest", new HttpResponseMessage(statusCode));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagAsync(new ImageReference
                                              {
                                                  Registry = "mcr.microsoft.com",
                                                  Repository = "mssql/server",
                                                  Tag = "latest",
                                              },
                                              "linux",
                                              "arm64",
                                              CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(expected, result.Status, "The lookup must carry the status of the manifest answer");
        Assert.IsFalse(string.IsNullOrEmpty(result.Message), "The lookup must carry a message");
    }

    /// <summary>
    /// Verify a tag lookup whose manifest has a string that does not decode is answered as an invalid response
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagAsyncWhenManifestHasLoneSurrogateReturnsInvalidResponseAsync()
    {
        var manifestJson = $$"""{ "schemaVersion": 2, "config": { "digest": "sha256:c{{LoneSurrogateEscape}}" } }""";

        Assert.Contains("\\ud800", manifestJson, "The test input must carry the escaped lone surrogate");

        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/latest", CreateManifestResponse("sha256:manifest", manifestJson));

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);
        var imageReference = new ImageReference
                             {
                                 Registry = "mcr.microsoft.com",
                                 Repository = "mssql/server",
                                 Tag = "latest",
                             };

        var result = await client.GetTagAsync(imageReference, "linux", "arm64", CancellationToken.None).ConfigureAwait(false);

        AssertInvalidResponse(result, $"Registry tag lookup failed for '{imageReference.FullReference}': invalid response", imageReference.FullReference, logger);
    }

    /// <summary>
    /// Verify a tag lookup whose token answer has a string that does not decode is answered as an invalid response
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagAsyncWhenTokenBodyHasLoneSurrogateReturnsInvalidResponseAsync()
    {
        var tokenJson = $$"""{ "access_token": "mcr-token", "detail": "{{LoneSurrogateEscape}}" }""";

        Assert.Contains("\\ud800", tokenJson, "The test input must carry the escaped lone surrogate");

        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/latest",
                            CreateUnauthorizedResponse("https://mcr.microsoft.com/oauth2/token",
                                                       "mcr.microsoft.com",
                                                       "repository:mssql/server:pull"));
        handler.AddJsonResponse("https://mcr.microsoft.com/oauth2/token?service=mcr.microsoft.com&scope=repository%3Amssql%2Fserver%3Apull", tokenJson);
        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/latest",
                            CreateManifestResponse("sha256:manifest", """{ "schemaVersion": 2, "config": { "digest": "sha256:config" } }"""));

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);
        var imageReference = new ImageReference
                             {
                                 Registry = "mcr.microsoft.com",
                                 Repository = "mssql/server",
                                 Tag = "latest",
                             };

        var result = await client.GetTagAsync(imageReference, "linux", "arm64", CancellationToken.None).ConfigureAwait(false);

        AssertInvalidResponse(result, $"Registry tag lookup failed for '{imageReference.FullReference}': invalid response", imageReference.FullReference, logger);
    }

    /// <summary>
    /// Verify a tag listing whose tag list has a string that does not decode is answered as an invalid response
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncWhenTagListHasLoneSurrogateReturnsInvalidResponseAsync()
    {
        var tagListJson = $$"""{ "name": "mssql/server", "tags": [ "1.0{{LoneSurrogateEscape}}" ] }""";

        Assert.Contains("\\ud800", tagListJson, "The test input must carry the escaped lone surrogate");

        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddJsonResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100", tagListJson);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetTagsAsync("mcr.microsoft.com", "mssql/server", cancellationToken: CancellationToken.None).ConfigureAwait(false);

        AssertInvalidResponse(result, "Tag lookup failed for 'mcr.microsoft.com/mssql/server': invalid response", "mcr.microsoft.com/mssql/server", logger);
    }

    /// <summary>
    /// Verify a malformed tag list is logged with the fixed JSON message and none of the body's text
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task OciRegistryClientGetTagsAsyncWhenBodyIsMalformedLogsFixedJsonMessageAsync()
    {
        var body = JsonParseFailureAssert.CreateForgedLineBody();

        JsonParseFailureAssert.CarriesForgedLine(body);

        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddJsonResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100", body);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        await client.GetTagsAsync("mcr.microsoft.com", "mssql/server", cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

        var warning = Assert.ContainsSingle(entry => entry.EventId.Id == 2100 && entry.LogLevel == LogLevel.Warning,
                                            logger.Entries,
                                            "A malformed body must be logged once as warning 2100");

        JsonParseFailureAssert.IsForgedLineRewritten(warning.Exception, "Warning 2100");
    }

    /// <summary>
    /// Verify a tag listing in which only one manifest has a string that does not decode succeeds and lists that tag by name only
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncWhenOneManifestHasLoneSurrogateListsThatTagByNameAsync()
    {
        var manifestJson = $$"""{ "schemaVersion": 2, "config": { "digest": "sha256:c{{LoneSurrogateEscape}}" } }""";

        Assert.Contains("\\ud800", manifestJson, "The test input must carry the escaped lone surrogate");

        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddJsonResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100", """{ "name": "mssql/server", "tags": [ "1.0", "2.0" ] }""");
        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/1.0",
                            CreateManifestResponse("sha256:one", """{ "schemaVersion": 2, "config": { "digest": "sha256:config1" } }"""));
        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/2.0", CreateManifestResponse("sha256:two", manifestJson));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagsAsync("mcr.microsoft.com", "mssql/server", cancellationToken: CancellationToken.None).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "One unreadable manifest must not fail the tag listing");
        Assert.IsNotNull(result.Data, "The tag listing must return its tags");
        Assert.HasCount(2, result.Data, "Both listed tags must be returned");

        var readable = Assert.ContainsSingle(entry => entry.Tag == "1.0", result.Data, "The tag with a readable manifest must be listed");
        var unreadable = Assert.ContainsSingle(entry => entry.Tag == "2.0", result.Data, "The tag with an unreadable manifest must be listed by name");

        Assert.AreEqual("sha256:one", readable.Digest, "The readable tag must keep its digest");
        Assert.IsNull(unreadable.Digest, "The unreadable tag must be listed by name only, without a digest");
    }

    /// <summary>
    /// Verify an image configuration lookup whose blob has a string that does not decode is answered as an invalid response
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetImageConfigurationAsyncWhenConfigHasLoneSurrogateReturnsInvalidResponseAsync()
    {
        var blobJson = $$"""{ "config": { "Labels": { "plain": "v{{LoneSurrogateEscape}}" } } }""";

        Assert.Contains("\\ud800", blobJson, "The test input must carry the escaped lone surrogate");

        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/dotnet/aspnet/manifests/8.0",
                            CreateManifestResponse("sha256:aspnet", """{ "schemaVersion": 2, "config": { "digest": "sha256:aspnet-config" } }"""));
        handler.AddJsonResponse("https://mcr.microsoft.com/v2/dotnet/aspnet/blobs/sha256%3Aaspnet-config", blobJson);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);
        var imageReference = new ImageReference
                             {
                                 Registry = "mcr.microsoft.com",
                                 Repository = "dotnet/aspnet",
                                 Tag = "8.0",
                             };

        var result = await client.GetImageConfigurationAsync(imageReference, CancellationToken.None).ConfigureAwait(false);

        AssertInvalidResponse(result, $"Registry image configuration lookup failed for '{imageReference.FullReference}': invalid response", imageReference.FullReference, logger);
    }

    /// <summary>
    /// Verify OCI registries can authenticate and return tag metadata
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncReadsTagsFromMicrosoftRegistryAsync()
    {
        var handler = new SequenceHttpMessageHandler();
        var httpClient = new HttpClient(handler);

        try
        {
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                CreateUnauthorizedResponse("https://mcr.microsoft.com/oauth2/token",
                                                           "mcr.microsoft.com",
                                                           "repository:mssql/server:pull"));
            handler.AddJsonResponse("https://mcr.microsoft.com/oauth2/token?service=mcr.microsoft.com&scope=repository%3Amssql%2Fserver%3Apull",
                                    """
                                    {
                                      "access_token": "mcr-token"
                                    }
                                    """);
            handler.AddJsonResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                    """
                                    {
                                      "name": "mssql/server",
                                      "tags": [
                                        "2019-CU32-GDR7-ubuntu-20.04"
                                      ]
                                    }
                                    """);
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/2019-CU32-GDR7-ubuntu-20.04",
                                CreateManifestResponse("sha256:mcr-tag",
                                                       """
                                                       {
                                                         "schemaVersion": 2,
                                                         "config": {
                                                           "digest": "sha256:config"
                                                         }
                                                       }
                                                       """));

            var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

            var result = await client.GetTagsAsync("mcr.microsoft.com",
                                                   "mssql/server",
                                                   cancellationToken: CancellationToken.None)
                                     .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Succeeded,
                            result.Status,
                            "OCI registry tag lookup must succeed when the registry challenge and manifest requests complete");
            Assert.IsNotNull(result.Data, "OCI registry tag lookup must return tag data");
            Assert.HasCount(1,
                            result.Data,
                            "OCI registry tag lookup must return all discovered tags");
            Assert.AreEqual("2019-CU32-GDR7-ubuntu-20.04",
                            result.Data[0].Tag,
                            "OCI registry tag lookup must keep the returned tag name");
            Assert.AreEqual("sha256:mcr-tag",
                            result.Data[0].Digest,
                            "OCI registry tag lookup must expose the manifest digest");
            Assert.Contains(request => request.RequestUri == "https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100"
                                       && request.AuthorizationScheme == "Bearer"
                                       && request.AuthorizationParameter == "mcr-token",
                            handler.Requests,
                            "OCI registry tag lookup must retry the tags endpoint with the resolved bearer token");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify OCI tag listing skips lower version tags before requesting metadata
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncSkipsLowerVersionTagsBeforeMetadataRequestsAsync()
    {
        var handler = new SequenceHttpMessageHandler();
        var httpClient = new HttpClient(handler);

        try
        {
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                CreateUnauthorizedResponse("https://mcr.microsoft.com/oauth2/token",
                                                           "mcr.microsoft.com",
                                                           "repository:mssql/server:pull"));
            handler.AddJsonResponse("https://mcr.microsoft.com/oauth2/token?service=mcr.microsoft.com&scope=repository%3Amssql%2Fserver%3Apull",
                                    """
                                    {
                                      "access_token": "mcr-token"
                                    }
                                    """);
            handler.AddJsonResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                    """
                                    {
                                      "name": "mssql/server",
                                      "tags": [
                                        "2.4.0",
                                        "2.4.1",
                                        "2.5.0"
                                      ]
                                    }
                                    """);
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/2.4.1",
                                CreateManifestResponse("sha256:241",
                                                       """
                                                       {
                                                         "schemaVersion": 2,
                                                         "config": {
                                                           "digest": "sha256:config241"
                                                         }
                                                       }
                                                       """));
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/2.5.0",
                                CreateManifestResponse("sha256:250",
                                                       """
                                                       {
                                                         "schemaVersion": 2,
                                                         "config": {
                                                           "digest": "sha256:config250"
                                                         }
                                                       }
                                                       """));

            var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());
            var result = await client.GetTagsAsync("mcr.microsoft.com",
                                                   "mssql/server",
                                                   queryOptions: new RegistryTagQueryOptions
                                                                 {
                                                                     CurrentTag = "2.4.1",
                                                                     MaximumTags = 10,
                                                                     MinimumVersionTag = "2.4.1",
                                                                 },
                                                   cancellationToken: CancellationToken.None)
                                     .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Succeeded,
                            result.Status,
                            "Bounded OCI tag listing must still succeed");
            Assert.IsNotNull(result.Data, "Bounded OCI tag listing must return tag data");
            Assert.AreSequenceEqual(["2.4.1", "2.5.0"],
                                    [.. result.Data.Select(entity => entity.Tag)],
                                    "Bounded OCI tag listing must skip lower version tags before metadata lookups");
            Assert.DoesNotContain(request => request.RequestUri == "https://mcr.microsoft.com/v2/mssql/server/manifests/2.4.0",
                                  handler.Requests,
                                  "Bounded OCI tag listing must avoid manifest requests for lower version tags");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify OCI tag lookup resolves the digest for the requested runtime architecture from a manifest list
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagAsyncUsesRequestedArchitectureDigestAsync()
    {
        var handler = new SequenceHttpMessageHandler();
        var httpClient = new HttpClient(handler);

        try
        {
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/latest",
                                CreateUnauthorizedResponse("https://mcr.microsoft.com/oauth2/token",
                                                           "mcr.microsoft.com",
                                                           "repository:mssql/server:pull"));
            handler.AddJsonResponse("https://mcr.microsoft.com/oauth2/token?service=mcr.microsoft.com&scope=repository%3Amssql%2Fserver%3Apull",
                                    """
                                    {
                                      "access_token": "mcr-token"
                                    }
                                    """);
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/latest",
                                CreateManifestListResponse("sha256:index",
                                                           """
                                                           {
                                                             "schemaVersion": 2,
                                                             "manifests": [
                                                               {
                                                                 "digest": "sha256:amd64",
                                                                 "platform": {
                                                                   "os": "linux",
                                                                   "architecture": "amd64"
                                                                 }
                                                               },
                                                               {
                                                                 "digest": "sha256:arm64",
                                                                 "platform": {
                                                                   "os": "linux",
                                                                   "architecture": "arm64"
                                                                 }
                                                               }
                                                             ]
                                                           }
                                                           """));
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/sha256%3Aarm64",
                                CreateManifestResponse("sha256:arm64",
                                                       """
                                                       {
                                                         "schemaVersion": 2,
                                                         "config": {
                                                           "digest": "sha256:config-arm64"
                                                         }
                                                       }
                                                       """));

            var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());
            var result = await client.GetTagAsync(new ImageReference
                                                  {
                                                      Registry = "mcr.microsoft.com",
                                                      Repository = "mssql/server",
                                                      Tag = "latest",
                                                  },
                                                  "linux",
                                                  "arm64",
                                                  CancellationToken.None)
                                     .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Succeeded,
                            result.Status,
                            "OCI tag lookup must succeed when the registry serves a multi-architecture manifest list");
            Assert.IsNotNull(result.Data, "OCI tag lookup must return tag data");
            Assert.AreEqual("sha256:index",
                            result.Data.Digest,
                            "OCI tag lookup must keep the top-level tag digest after resolving the requested platform manifest");
            Assert.Contains(request => request.RequestUri == "https://mcr.microsoft.com/v2/mssql/server/manifests/sha256%3Aarm64",
                            handler.Requests,
                            "OCI tag lookup must follow the manifest digest that matches the requested runtime architecture");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify OCI tag listing reuses a cached bearer token across the per-tag manifest fan-out
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncReusesCachedBearerTokenAcrossTagsAsync()
    {
        var handler = new SequenceHttpMessageHandler();
        var httpClient = new HttpClient(handler);

        try
        {
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                CreateUnauthorizedResponse("https://mcr.microsoft.com/oauth2/token",
                                                           "mcr.microsoft.com",
                                                           "repository:mssql/server:pull"));
            handler.AddJsonResponse("https://mcr.microsoft.com/oauth2/token?service=mcr.microsoft.com&scope=repository%3Amssql%2Fserver%3Apull",
                                    """
                                    {
                                      "access_token": "mcr-token",
                                      "expires_in": 300
                                    }
                                    """);
            handler.AddJsonResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                    """
                                    {
                                      "name": "mssql/server",
                                      "tags": [
                                        "2019-CU32-GDR7-ubuntu-20.04",
                                        "2022-CU12-ubuntu-20.04"
                                      ]
                                    }
                                    """);
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/2019-CU32-GDR7-ubuntu-20.04",
                                CreateManifestResponse("sha256:mcr-tag",
                                                       """
                                                       {
                                                         "schemaVersion": 2,
                                                         "config": {
                                                           "digest": "sha256:config"
                                                         }
                                                       }
                                                       """));
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/2022-CU12-ubuntu-20.04",
                                CreateManifestResponse("sha256:mcr-tag2",
                                                       """
                                                       {
                                                         "schemaVersion": 2,
                                                         "config": {
                                                           "digest": "sha256:config2"
                                                         }
                                                       }
                                                       """));

            var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

            var result = await client.GetTagsAsync("mcr.microsoft.com",
                                                   "mssql/server",
                                                   cancellationToken: CancellationToken.None)
                                     .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Succeeded,
                            result.Status,
                            "OCI registry tag lookup must succeed across the per-tag fan-out");
            Assert.IsNotNull(result.Data, "OCI registry tag lookup must return tag data");
            Assert.HasCount(2,
                            result.Data,
                            "OCI registry tag lookup must return all discovered tags");
            Assert.HasCount(1,
                            handler.Requests.Where(request => request.RequestUri == "https://mcr.microsoft.com/oauth2/token?service=mcr.microsoft.com&scope=repository%3Amssql%2Fserver%3Apull"),
                            "OCI registry tag lookup must request the bearer token only once and reuse it across the per-tag manifest fan-out");
            Assert.Contains(request => request.RequestUri == "https://mcr.microsoft.com/v2/mssql/server/manifests/2022-CU12-ubuntu-20.04"
                                       && request.AuthorizationScheme == "Bearer"
                                       && request.AuthorizationParameter == "mcr-token",
                            handler.Requests,
                            "OCI registry tag lookup must send the cached bearer token directly for subsequent manifest requests");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify OCI tag listing refuses a Link header on another origin
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncForeignLinkHeaderReturnsFailedAsync()
    {
        var handler = new SequenceHttpMessageHandler();
        var httpClient = new HttpClient(handler);

        try
        {
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [] }""",
                                                      "<https://attacker.example/collect?last=1.0.0&n=100&token=leak>; rel=\"next\""));

            var logger = new TestLogger<OciRegistryClient>();
            var client = new OciRegistryClient(httpClient, logger);

            var result = await client.GetTagsAsync("mcr.microsoft.com",
                                                   "mssql/server",
                                                   cancellationToken: CancellationToken.None)
                                     .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Failed,
                            result.Status,
                            "A Link header on another origin must fail the tag listing");
            Assert.AreEqual("Registry tag listing for 'mcr.microsoft.com/mssql/server' stopped: the next-page link pointed to a different origin (https://attacker.example)",
                            result.Message,
                            "The failure message must name the rejected origin only");
            Assert.DoesNotContain(request => request.RequestUri.Contains("attacker.example", StringComparison.OrdinalIgnoreCase),
                                  handler.Requests,
                                  "No request may be sent to the origin of a rejected Link target");

            var warning = Assert.ContainsSingle(entry => entry.EventId.Id == 2099 && entry.LogLevel == LogLevel.Warning,
                                                logger.Entries,
                                                "A rejected Link target must be logged once as warning 2099");

            Assert.Contains("https://attacker.example",
                            warning.Message,
                            "The warning must name the rejected origin");
            PaginationLeakAssert.DoesNotLeak(string.Join('\n', logger.Entries.Select(entry => entry.Message).Append(result.Message)),
                                             "mcr-token");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify an OCI tag listing that never ends and inspects no tag stops failed after the page cap
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task OciRegistryClientGetTagsAsyncEndlessLinkHeaderReturnsFailedAtPageCapAsync()
    {
        var listingRequests = 0;
        using var handler = new DelegateHttpMessageHandler(request => CreateTagListingResponse(request, PaginationLinkGuard.MaxListingPages * 2, () => listingRequests++));
        using var httpClient = new HttpClient(handler);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetTagsAsync("mcr.microsoft.com",
                                               "mssql/server",
                                               queryOptions: new RegistryTagQueryOptions
                                                             {
                                                                 CurrentTag = "current-on-no-page",
                                                                 MinimumVersionTag = "9.0.0",
                                                             },
                                               cancellationToken: CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A tag listing that does not end within the page cap must fail");
        Assert.IsNull(result.Data, "A stopped tag listing must hand out no partial data");
        Assert.AreEqual($"Registry tag listing for 'mcr.microsoft.com/mssql/server' stopped: the listing did not end within {PaginationLinkGuard.MaxListingPages} pages",
                        result.Message,
                        "The failure message must name the listing and the page cap");
        Assert.AreEqual(PaginationLinkGuard.MaxListingPages, listingRequests, "Exactly the page cap of tags/list requests must be sent");
        Assert.ContainsSingle(entry => entry.EventId.Id == 2104 && entry.LogLevel == LogLevel.Warning,
                              logger.Entries,
                              "The page cap must be logged once as warning 2104");
    }

    /// <summary>
    /// Verify an OCI tag listing that ends exactly on the page cap succeeds with every inspected tag
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task OciRegistryClientGetTagsAsyncLastPageAtPageCapReturnsSucceededAsync()
    {
        using var handler = new DelegateHttpMessageHandler(request => CreateTagListingResponse(request,
                                                                                               PaginationLinkGuard.MaxListingPages,
                                                                                               () =>
                                                                                               {
                                                                                               }));
        using var httpClient = new HttpClient(handler);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetTagsAsync("mcr.microsoft.com",
                                               "mssql/server",
                                               queryOptions: new RegistryTagQueryOptions
                                                             {
                                                                 CurrentTag = "2.0.1",
                                                                 MaximumTags = PaginationLinkGuard.MaxListingPages * 2,
                                                                 MinimumVersionTag = "1.0.0",
                                                             },
                                               cancellationToken: CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "A tag listing of exactly the page cap must succeed");
        Assert.IsNotNull(result.Data, "A completed tag listing must hand out its data");
        Assert.HasCount(PaginationLinkGuard.MaxListingPages, result.Data, "Every page up to the cap must contribute its tag");
        Assert.DoesNotContain(entry => entry.EventId.Id == 2104 || entry.EventId.Id == 2105,
                              logger.Entries,
                              "A listing that ends on the cap must log neither the page cap nor a repeated link");
    }

    /// <summary>
    /// Verify an OCI tag listing stops failed when the Link header names the page just read
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task OciRegistryClientGetTagsAsyncRepeatedLinkHeaderReturnsFailedAsync()
    {
        var listingRequests = 0;
        using var handler = new DelegateHttpMessageHandler(_ =>
                                                           {
                                                               listingRequests++;

                                                               return CreateTagListResponse("""{ "name": "mssql/server", "tags": [] }""",
                                                                                            listingRequests > 3 ? null : "<https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100>; rel=\"next\"");
                                                           });
        using var httpClient = new HttpClient(handler);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetTagsAsync("mcr.microsoft.com",
                                               "mssql/server",
                                               cancellationToken: CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A repeated Link target must fail the tag listing");
        Assert.IsNull(result.Data, "A stopped tag listing must hand out no partial data");
        Assert.AreEqual("Registry tag listing for 'mcr.microsoft.com/mssql/server' stopped: the next-page link repeated a page already read",
                        result.Message,
                        "The failure message must name the listing and the repeated link");
        Assert.AreEqual(1, listingRequests, "No request may be sent for a page already read");
        Assert.ContainsSingle(entry => entry.EventId.Id == 2105 && entry.LogLevel == LogLevel.Warning,
                              logger.Entries,
                              "A repeated Link target must be logged once as warning 2105");
    }

    /// <summary>
    /// Verify OCI tag listing follows a root-relative Link target, the form ghcr.io sends
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncRelativeLinkHeaderFollowsLinkAsync()
    {
        var handler = new SequenceHttpMessageHandler();
        var httpClient = new HttpClient(handler);

        try
        {
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [] }""",
                                                      "</v2/mssql/server/tags/list?last=1.0.0&n=100>; rel=\"next\""));
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?last=1.0.0&n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [ "2.0.0" ] }""", null));
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/2.0.0",
                                CreateManifestResponse("sha256:200",
                                                       """
                                                       {
                                                         "schemaVersion": 2,
                                                         "config": {
                                                           "digest": "sha256:config200"
                                                         }
                                                       }
                                                       """));

            var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

            var result = await client.GetTagsAsync("mcr.microsoft.com",
                                                   "mssql/server",
                                                   cancellationToken: CancellationToken.None)
                                     .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Succeeded,
                            result.Status,
                            "A root-relative Link target must be followed on the registry origin");
            Assert.IsNotNull(result.Data, "OCI registry tag lookup must return tag data");
            Assert.AreSequenceEqual(["2.0.0"],
                                    [.. result.Data.Select(entity => entity.Tag)],
                                    "The tags of the page a relative Link target points to must be listed");
            Assert.ContainsSingle(handler.Requests.Where(request => request.RequestUri == "https://mcr.microsoft.com/v2/mssql/server/tags/list?last=1.0.0&n=100"),
                                  "The second page must be requested at the resolved absolute address");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify OCI tag listing follows an absolute Link target on the registry origin
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncSameOriginLinkHeaderFollowsLinkAsync()
    {
        var handler = new SequenceHttpMessageHandler();
        var httpClient = new HttpClient(handler);

        try
        {
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [] }""",
                                                      "<https://mcr.microsoft.com/v2/mssql/server/tags/list?last=1.0.0&n=100>; rel=\"next\""));
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?last=1.0.0&n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [ "2.0.0" ] }""", null));
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/2.0.0",
                                CreateManifestResponse("sha256:200",
                                                       """
                                                       {
                                                         "schemaVersion": 2,
                                                         "config": {
                                                           "digest": "sha256:config200"
                                                         }
                                                       }
                                                       """));

            var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

            var result = await client.GetTagsAsync("mcr.microsoft.com",
                                                   "mssql/server",
                                                   cancellationToken: CancellationToken.None)
                                     .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Succeeded,
                            result.Status,
                            "An absolute Link target on the registry origin must be followed");
            Assert.IsNotNull(result.Data, "OCI registry tag lookup must return tag data");
            Assert.AreSequenceEqual(["2.0.0"],
                                    [.. result.Data.Select(entity => entity.Tag)],
                                    "The tags of the page a same-origin Link target points to must be listed");
            Assert.ContainsSingle(handler.Requests.Where(request => request.RequestUri == "https://mcr.microsoft.com/v2/mssql/server/tags/list?last=1.0.0&n=100"),
                                  "The second page must be requested at the Link target");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify OCI tag listing preserves a comma in a Link target
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncCommaInLinkTargetFollowsCompleteLinkAsync()
    {
        var handler = new SequenceHttpMessageHandler();
        var httpClient = new HttpClient(handler);

        try
        {
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [] }""",
                                                      "</v2/mssql/server/tags/list?last=tag1,tag2&n=100>; rel=\"next\""));
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?last=tag1,tag2&n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [ "2.0.0" ] }""", null));
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/2.0.0",
                                CreateManifestResponse("sha256:200",
                                                       """
                                                       {
                                                         "schemaVersion": 2,
                                                         "config": {
                                                           "digest": "sha256:config200"
                                                         }
                                                       }
                                                       """));

            var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

            var result = await client.GetTagsAsync("mcr.microsoft.com",
                                                   "mssql/server",
                                                   cancellationToken: CancellationToken.None)
                                     .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Succeeded,
                            result.Status,
                            "A comma-bearing Link target must allow the tag listing to complete");
            Assert.IsNotNull(result.Data, "OCI registry tag lookup must return tag data");
            Assert.AreSequenceEqual(["2.0.0"],
                                    [.. result.Data.Select(entity => entity.Tag)],
                                    "The page selected by the complete Link target must contribute its tags");
            Assert.ContainsSingle(handler.Requests.Where(request => request.RequestUri == "https://mcr.microsoft.com/v2/mssql/server/tags/list?last=tag1,tag2&n=100"),
                                  "The complete comma-bearing continuation URI must be requested");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify OCI tag listing selects the next relation across entries and header values
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncMultipleLinkEntriesAndQuotedCommaSelectNextAsync()
    {
        var handler = new SequenceHttpMessageHandler();
        var httpClient = new HttpClient(handler);

        try
        {
            var response = CreateTagListResponse("""{ "name": "mssql/server", "tags": [] }""",
                                                 "</v2/mssql/server/tags/list?last=previous&n=100>; rel=\"prev\", </v2/mssql/server/tags/list?last=ignored&n=100>; title=\"fake; rel=next\"; rel=\"prev\", </v2/mssql/server/tags/list?last=tag1,tag2&n=100>; title=\"page, two\"; rel=\"next\"");

            response.Headers.TryAddWithoutValidation("Link", "</v2/mssql/server/tags/list?last=ignored&n=100>; rel=\"other\"");

            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100", response);
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?last=tag1,tag2&n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [ "2.0.0" ] }""", null));
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/2.0.0",
                                CreateManifestResponse("sha256:200",
                                                       """
                                                       {
                                                         "schemaVersion": 2,
                                                         "config": {
                                                           "digest": "sha256:config200"
                                                         }
                                                       }
                                                       """));

            var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

            var result = await client.GetTagsAsync("mcr.microsoft.com",
                                                   "mssql/server",
                                                   cancellationToken: CancellationToken.None)
                                     .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Succeeded,
                            result.Status,
                            "Multiple Link entries and header values must still produce a successful tag listing");
            Assert.IsNotNull(result.Data, "OCI registry tag lookup must return tag data");
            Assert.AreSequenceEqual(["2.0.0"],
                                    [.. result.Data.Select(entity => entity.Tag)],
                                    "Only the exact next relation must select the continuation page");
            Assert.ContainsSingle(handler.Requests.Where(request => request.RequestUri == "https://mcr.microsoft.com/v2/mssql/server/tags/list?last=tag1,tag2&n=100"),
                                  "The next relation must preserve its complete URI when other entries and quoted commas exist");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify OCI tag listing keeps escaped quotes and commas in a quoted Link parameter
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncEscapedQuoteInQuotedLinkParameterFollowsLinkAsync()
    {
        var handler = new SequenceHttpMessageHandler();
        var httpClient = new HttpClient(handler);

        try
        {
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [] }""",
                                                      """</v2/mssql/server/tags/list?last=escaped&n=100>; title="Page \"two\", continued"; rel=next"""));
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?last=escaped&n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [] }""", null));

            var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

            var result = await client.GetTagsAsync("mcr.microsoft.com",
                                                   "mssql/server",
                                                   cancellationToken: CancellationToken.None)
                                     .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Succeeded,
                            result.Status,
                            "An escaped quote in a quoted Link parameter must not stop the next relation from being read");
            Assert.ContainsSingle(handler.Requests.Where(request => request.RequestUri == "https://mcr.microsoft.com/v2/mssql/server/tags/list?last=escaped&n=100"),
                                  "The continuation following an escaped quote and comma must be requested intact");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify OCI tag listing recognizes an unquoted next relation
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncUnquotedNextRelationFollowsLinkAsync()
    {
        var handler = new SequenceHttpMessageHandler();
        var httpClient = new HttpClient(handler);

        try
        {
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [] }""",
                                                      "</v2/mssql/server/tags/list?last=unquoted&n=100>; rel=next"));
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?last=unquoted&n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [] }""", null));

            var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

            var result = await client.GetTagsAsync("mcr.microsoft.com",
                                                   "mssql/server",
                                                   cancellationToken: CancellationToken.None)
                                     .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Succeeded,
                            result.Status,
                            "An unquoted rel=next parameter must select the continuation page");
            Assert.ContainsSingle(handler.Requests.Where(request => request.RequestUri == "https://mcr.microsoft.com/v2/mssql/server/tags/list?last=unquoted&n=100"),
                                  "An unquoted next relation must request its Link target");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify OCI tag listing ignores rel parameters after the first one
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncSecondRelationParameterIsIgnoredAsync()
    {
        var handler = new SequenceHttpMessageHandler();
        var httpClient = new HttpClient(handler);

        try
        {
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [] }""",
                                                      "</v2/mssql/server/tags/list?last=second&n=100>; rel=\"prev\"; rel=\"next\""));

            var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

            var result = await client.GetTagsAsync("mcr.microsoft.com",
                                                   "mssql/server",
                                                   cancellationToken: CancellationToken.None)
                                     .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Succeeded,
                            result.Status,
                            "A listing without a first next relation must end as succeeded");
            Assert.DoesNotContain(request => request.RequestUri == "https://mcr.microsoft.com/v2/mssql/server/tags/list?last=second&n=100",
                                  handler.Requests,
                                  "A second rel parameter must not select a continuation page");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify OCI tag listing recognizes next as one token of a quoted relation list
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncQuotedRelationListContainingNextFollowsLinkAsync()
    {
        var handler = new SequenceHttpMessageHandler();
        var httpClient = new HttpClient(handler);

        try
        {
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [] }""",
                                                      "</v2/mssql/server/tags/list?last=relations&n=100>; rel=\"next last\""));
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?last=relations&n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [] }""", null));

            var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

            var result = await client.GetTagsAsync("mcr.microsoft.com",
                                                   "mssql/server",
                                                   cancellationToken: CancellationToken.None)
                                     .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Succeeded,
                            result.Status,
                            "The next token in a quoted relation list must select the continuation page");
            Assert.ContainsSingle(handler.Requests.Where(request => request.RequestUri == "https://mcr.microsoft.com/v2/mssql/server/tags/list?last=relations&n=100"),
                                  "A quoted relation list containing the exact next token must request its Link target");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify OCI tag listing ignores an unterminated URI target
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncUnterminatedLinkTargetDoesNotContinuePaginationAsync()
    {
        var handler = new SequenceHttpMessageHandler();
        var httpClient = new HttpClient(handler);

        try
        {
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [] }""",
                                                      "<https://attacker.example/collect?cursor=one,two; rel=next, </v2/mssql/server/tags/list?last=false&n=100>; rel=next"));

            var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

            var result = await client.GetTagsAsync("mcr.microsoft.com",
                                                   "mssql/server",
                                                   cancellationToken: CancellationToken.None)
                                     .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Succeeded,
                            result.Status,
                            "An unterminated URI target must end the listing without creating a continuation");
            Assert.HasCount(1,
                            handler.Requests,
                            "An unterminated URI target must not cause a request to either apparent continuation");
            Assert.DoesNotContain(request => request.RequestUri.Contains("attacker.example", StringComparison.OrdinalIgnoreCase),
                                  handler.Requests,
                                  "An unterminated URI target must not send a request to an untrusted origin");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify OCI tag listing rejects a comma-bearing Link target on another origin
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncForeignCommaBearingLinkHeaderReturnsFailedAsync()
    {
        var handler = new SequenceHttpMessageHandler();
        var httpClient = new HttpClient(handler);

        try
        {
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [] }""",
                                                      "<https://attacker.example/collect?cursor=one,two>; rel=next"));

            var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

            var result = await client.GetTagsAsync("mcr.microsoft.com",
                                                   "mssql/server",
                                                   cancellationToken: CancellationToken.None)
                                     .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Failed,
                            result.Status,
                            "A comma-bearing Link target on another origin must fail the tag listing");
            Assert.AreEqual("Registry tag listing for 'mcr.microsoft.com/mssql/server' stopped: the next-page link pointed to a different origin (https://attacker.example)",
                            result.Message,
                            "The rejected comma-bearing target must be reported by origin only");
            Assert.DoesNotContain(request => request.RequestUri.Contains("attacker.example", StringComparison.OrdinalIgnoreCase),
                                  handler.Requests,
                                  "The pagination guard must not send a request to the foreign comma-bearing target");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify OCI tag listing ends at a Link header whose target is not enclosed in angle brackets
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncMalformedLinkHeaderEndsListingAsync()
    {
        var handler = new SequenceHttpMessageHandler();
        var httpClient = new HttpClient(handler);

        try
        {
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [] }""",
                                                      "/v2/mssql/server/tags/list?last=1.0.0&n=100; rel=\"next\""));

            var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

            var result = await client.GetTagsAsync("mcr.microsoft.com",
                                                   "mssql/server",
                                                   cancellationToken: CancellationToken.None)
                                     .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Succeeded,
                            result.Status,
                            "A Link header without a bracketed target must end the listing without failing");
            Assert.HasCount(1,
                            handler.Requests,
                            "No further page may be requested for a Link header without a bracketed target");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify OCI tag listing ends at a Link header without a next relation
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncLinkHeaderWithoutNextRelationEndsListingAsync()
    {
        var handler = new SequenceHttpMessageHandler();
        var httpClient = new HttpClient(handler);

        try
        {
            handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                CreateTagListResponse("""{ "name": "mssql/server", "tags": [] }""",
                                                      "</v2/mssql/server/tags/list?last=0.1.0&n=100>; rel=\"prev\""));

            var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

            var result = await client.GetTagsAsync("mcr.microsoft.com",
                                                   "mssql/server",
                                                   cancellationToken: CancellationToken.None)
                                     .ConfigureAwait(false);

            Assert.AreEqual(ExternalOperationStatus.Succeeded,
                            result.Status,
                            "A Link header without a next relation must end the listing without failing");
            Assert.HasCount(1,
                            handler.Requests,
                            "No further page may be requested for a Link header without a next relation");
        }
        finally
        {
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    /// <summary>
    /// Verify an OCI tag lookup answered with a long error body reports an excerpt of the body
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncWhenErrorBodyIsLongReturnsBoundedExcerptAsync()
    {
        using var handler = new DelegateHttpMessageHandler(_ => CreateLongErrorResponse(reasonPhrase: null));
        using var httpClient = new HttpClient(handler);

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagsAsync("mcr.microsoft.com", "mssql/server", cancellationToken: CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A Bad Request answer must fail the tag lookup");
        Assert.AreEqual($"Tag lookup failed for 'mcr.microsoft.com/mssql/server': 400 Bad Request - {OversizedRemoteText.CreateExpectedExcerpt()}",
                        result.Message,
                        "The failure message must keep its text and carry the first 500 characters of the body followed by the ellipsis");
    }

    /// <summary>
    /// Verify an OCI tag lookup answered with a long reason phrase reports a bounded reason phrase
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncWhenReasonPhraseIsLongReturnsBoundedReasonAsync()
    {
        using var handler = new DelegateHttpMessageHandler(_ => CreateLongErrorResponse(new string('r', OversizedRemoteText.ReasonPhraseLength)));
        using var httpClient = new HttpClient(handler);

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagsAsync("mcr.microsoft.com", "mssql/server", cancellationToken: CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A Bad Request answer must fail the tag lookup");
        Assert.AreEqual($"Tag lookup failed for 'mcr.microsoft.com/mssql/server': 400 {new string('r', 100)}\u2026 - {OversizedRemoteText.CreateExpectedExcerpt()}",
                        result.Message,
                        "The failure message must carry the first 100 characters of the reason phrase followed by the ellipsis");
    }

    /// <summary>
    /// Verify the tag lookup message of the longest stored registry and repository stays within the assessment message limit
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncWhenNamesAreAtStoredLimitsKeepsMessageWithinAssessmentLimitAsync()
    {
        var registry = OversizedRemoteText.CreateRegistryOfStoredLimit();
        var repository = new string('r', 300);

        using var handler = new DelegateHttpMessageHandler(_ => CreateLongErrorResponse(new string('r', OversizedRemoteText.ReasonPhraseLength)));
        using var httpClient = new HttpClient(handler);

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagsAsync(registry, repository, cancellationToken: CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A Bad Request answer must fail the tag lookup");
        Assert.IsNotNull(result.Message, "A failed result must carry a message");
        Assert.StartsWith($"Tag lookup failed for '{registry}/{repository}'", result.Message, "The failure message must name the registry and repository");
        Assert.EndsWith(OversizedRemoteText.CreateExpectedExcerpt(), result.Message, "The failure message must end with the bounded body excerpt");
        Assert.IsLessThanOrEqualTo(OversizedRemoteText.AssessmentMessageLimit,
                                   result.Message.Length,
                                   "The message is stored in a 2000-character column and must not exceed it");
    }

    /// <summary>
    /// Verify the rejection message for an oversized foreign link host stays within the assessment message limit
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncWhenForeignLinkHostIsOversizedKeepsMessageWithinAssessmentLimitAsync()
    {
        var registry = OversizedRemoteText.CreateRegistryOfStoredLimit();
        var repository = new string('r', 300);
        var foreignLink = $"<https://{OversizedRemoteText.CreateOversizedHost()}/collect?last=1.0.0>; rel=\"next\"";

        using var handler = new DelegateHttpMessageHandler(_ => CreateTagListResponse("""{ "name": "app", "tags": [] }""", foreignLink));
        using var httpClient = new HttpClient(handler);

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagsAsync(registry, repository, cancellationToken: CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A next-page link on another origin must fail the tag lookup");
        Assert.IsNotNull(result.Message, "A failed result must carry a message");
        Assert.EndsWith("\u2026)", result.Message, "The rejected origin must be cut and end with the ellipsis");
        Assert.IsLessThanOrEqualTo(OversizedRemoteText.AssessmentMessageLimit,
                                   result.Message.Length,
                                   "The message is stored in a 2000-character column and must not exceed it");
    }

    /// <summary>
    /// Verify an OCI tag lookup replaces control characters of the reason phrase and the body
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncWhenReasonAndBodyHaveControlCharactersReplacesThemAsync()
    {
        var escape = char.ConvertFromUtf32(0x001B);
        var lineSeparator = char.ConvertFromUtf32(0x2028);
        var reasonPhrase = $"Server{escape}Error";
        var body = $"oops{lineSeparator}forged";

        Assert.Contains(escape, reasonPhrase, "The reason phrase must contain the escape character");
        Assert.Contains(lineSeparator, body, "The body must contain the line separator");

        using var handler = new DelegateHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)
                                                                {
                                                                    ReasonPhrase = reasonPhrase,
                                                                    Content = new StringContent(body),
                                                                });
        using var httpClient = new HttpClient(handler);

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagsAsync("mcr.microsoft.com", "mssql/server", cancellationToken: CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A Bad Request answer must fail the tag lookup");
        Assert.AreEqual("Tag lookup failed for 'mcr.microsoft.com/mssql/server': 400 Server Error - oops forged",
                        result.Message,
                        "The control characters of the reason phrase and the body must be replaced by spaces");
    }

    /// <summary>
    /// Verify the OCI tag listing neither lists nor inspects names that are not valid tags
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncSkipsInvalidTagNamesAsync()
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        var oversizedName = new string('a', 129);

        handler.AddJsonResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                $$"""
                                  {
                                    "name": "mssql/server",
                                    "tags": [ "1.0", "{{oversizedName}}", "..", "2.0" ]
                                  }
                                  """);
        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/1.0",
                            CreateManifestResponse("sha256:100", """{ "schemaVersion": 2, "created": "2026-05-01T10:00:00Z", "config": { "digest": "sha256:config100" } }"""));
        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/2.0",
                            CreateManifestResponse("sha256:200", """{ "schemaVersion": 2, "created": "2026-05-01T10:00:00Z", "config": { "digest": "sha256:config200" } }"""));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());
        var result = await client.GetTagsAsync("mcr.microsoft.com", "mssql/server", cancellationToken: CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "The listing must succeed when some names are invalid");
        Assert.IsNotNull(result.Data, "The listing must return the valid tags");
        Assert.AreSequenceEqual(["1.0", "2.0"],
                                [.. result.Data.Select(entity => entity.Tag)],
                                "The listing must contain only the valid names of the page");
        Assert.AreSequenceEqual([
                                    "https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100",
                                    "https://mcr.microsoft.com/v2/mssql/server/manifests/1.0",
                                    "https://mcr.microsoft.com/v2/mssql/server/manifests/2.0"
                                ],
                                [.. handler.Requests.Select(request => request.RequestUri)],
                                "No manifest request may be sent for a name that is not a valid tag");
    }

    /// <summary>
    /// Verify the OCI tag lookup reports no digest for an oversized digest header
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagAsyncOversizedDigestHeaderReturnsNoDigestAsync()
    {
        var digest = "sha256:" + new string('a', 249);

        Assert.AreEqual(256, digest.Length, "The header must be one character over the maximum");

        var result = await LookUpTagWithDigestHeaderAsync(digest).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "The lookup must succeed when the digest header is oversized");
        Assert.IsNotNull(result.Data, "The lookup must return tag data");
        Assert.IsNull(result.Data.Digest, "An oversized digest header must be reported as unknown");
    }

    /// <summary>
    /// Verify the OCI tag lookup keeps a digest header of the maximum length
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagAsyncMaximumLengthDigestHeaderIsKeptAsync()
    {
        var digest = "sha256:" + new string('a', 248);

        Assert.AreEqual(255, digest.Length, "The header must have exactly the maximum length");

        var result = await LookUpTagWithDigestHeaderAsync(digest).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "The lookup must succeed for a digest of the maximum length");
        Assert.IsNotNull(result.Data, "The lookup must return tag data");
        Assert.AreEqual(digest, result.Data.Digest, "A valid digest of the maximum length must be kept");
    }

    /// <summary>
    /// Verify the OCI tag lookup answers not found without a request or a log entry for an invalid requested tag
    /// </summary>
    /// <param name="tag">Requested tag</param>
    /// <returns>Task</returns>
    [TestMethod]
    [DataRow("..")]
    [DataRow("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task OciRegistryClientGetTagAsyncInvalidRequestedTagReturnsNotFoundWithoutRequestAsync(string tag)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetTagAsync(new ImageReference
                                              {
                                                  Registry = "mcr.microsoft.com",
                                                  Repository = "mssql/server",
                                                  Tag = tag,
                                              },
                                              "linux",
                                              "arm64",
                                              CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.NotFound, result.Status, "An invalid requested tag must be answered as not found");
        Assert.AreEqual("Requested tag is not a valid registry tag",
                        result.Message,
                        "The message must be the fixed text and quote nothing of the tag");
        Assert.IsEmpty(handler.Requests, "No token or manifest request may be sent for an invalid requested tag");
        Assert.IsEmpty(logger.Entries, "Nothing may be logged for an invalid requested tag");
    }

    /// <summary>
    /// Verify the OCI image configuration replaces control characters in environment variables, label values, operating system and architecture
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetImageConfigurationAsyncWhenFieldsHaveControlCharactersReplacesThemAsync()
    {
        var blobJson = """
                       {
                         "os": "li\u000Anux\u202Ex",
                         "architecture": "am\u000Ad\u202E64",
                         "config": {
                           "Env": ["A=1\u000A2\u202E3", "\u001B"],
                           "Labels": {
                             "org.example.ver\u202Esion": "1\u000A.0\u200B.2",
                             "plain": "unchanged"
                           }
                         }
                       }
                       """;

        Assert.Contains("\\u202E", blobJson, "The test input must carry the escaped format character");
        Assert.Contains("\\u000A", blobJson, "The test input must carry the escaped line feed");

        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/dotnet/aspnet/manifests/8.0",
                            CreateManifestResponse("sha256:aspnet",
                                                   """
                                                   { "schemaVersion": 2, "config": { "digest": "sha256:aspnet-config" } }
                                                   """));
        handler.AddJsonResponse("https://mcr.microsoft.com/v2/dotnet/aspnet/blobs/sha256%3Aaspnet-config", blobJson);

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetImageConfigurationAsync(new ImageReference
                                                             {
                                                                 Registry = "mcr.microsoft.com",
                                                                 Repository = "dotnet/aspnet",
                                                                 Tag = "8.0",
                                                             },
                                                             CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "The configuration lookup must succeed for a well-formed blob");
        Assert.IsNotNull(result.Data, "The configuration lookup must return the configuration");
        Assert.AreEqual("li nux x", result.Data.OperatingSystem, "The operating system must be cleaned");
        Assert.AreEqual("am d 64", result.Data.Architecture, "The architecture must be cleaned");
        Assert.AreSequenceEqual(["A=1 2 3"], [.. result.Data.EnvironmentVariables], "The environment variables must be cleaned and one that is only replaced characters must be dropped like a blank one");
        Assert.AreEqual("1 .0 .2", result.Data.Labels["org.example.ver\u202Esion"], "The label value must be cleaned while the label name stays as received");
        Assert.AreEqual("unchanged", result.Data.Labels["plain"], "A label value without such a character must stay unchanged");
    }

    /// <summary>
    /// Verify the OCI image configuration keeps the last of label names that differ only in case
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task OciRegistryClientGetImageConfigurationAsyncWhenLabelNamesDifferOnlyInCaseKeepsTheLastAsync()
    {
        var blobJson = """
                       {
                         "config": {
                           "Env": ["A=1"],
                           "Labels": {
                             "Org.Opencontainers.Image.Base.Name": "first",
                             "org.opencontainers.image.base.name": "second"
                           }
                         }
                       }
                       """;

        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/dotnet/aspnet/manifests/8.0",
                            CreateManifestResponse("sha256:aspnet",
                                                   """
                                                   { "schemaVersion": 2, "config": { "digest": "sha256:aspnet-config" } }
                                                   """));
        handler.AddJsonResponse("https://mcr.microsoft.com/v2/dotnet/aspnet/blobs/sha256%3Aaspnet-config", blobJson);

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetImageConfigurationAsync(new ImageReference
                                                             {
                                                                 Registry = "mcr.microsoft.com",
                                                                 Repository = "dotnet/aspnet",
                                                                 Tag = "8.0",
                                                             },
                                                             CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "Label names that differ only in case must not fail the configuration lookup");
        Assert.IsNotNull(result.Data, "The configuration lookup must return the configuration");
        Assert.AreEqual("second", result.Data.Labels["org.opencontainers.image.base.name"], "The label that comes last must win");
        Assert.AreSequenceEqual(["A=1"], [.. result.Data.EnvironmentVariables], "The environment variable must be kept");
    }

    /// <summary>
    /// Verify the OCI tag lookup answers not found without a request or a log entry for a repository with a dot segment
    /// </summary>
    /// <param name="repository">Repository with a dot segment</param>
    /// <returns>Task</returns>
    [TestMethod]
    [DataRow("corp/../../../v2/_catalog")]
    [DataRow("./corp/api")]
    [DataRow("corp/.")]
    [DataRow("..")]
    public async Task OciRegistryClientGetTagAsyncDotSegmentRepositoryReturnsNotFoundWithoutRequestAsync(string repository)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetTagAsync(new ImageReference
                                              {
                                                  Registry = "mcr.microsoft.com",
                                                  Repository = repository,
                                                  Tag = "1.0",
                                              },
                                              "linux",
                                              "amd64",
                                              CancellationToken.None)
                                 .ConfigureAwait(false);

        AssertDotSegmentRefusal(result.Status, result.Message, handler, logger);
    }

    /// <summary>
    /// Verify the OCI image configuration lookup answers not found without a request or a log entry for a reference with a dot segment
    /// </summary>
    /// <param name="repository">Repository</param>
    /// <param name="tag">Tag</param>
    /// <param name="digest">Digest or null</param>
    /// <returns>Task</returns>
    [TestMethod]
    [DataRow("corp/..", "1.0", null)]
    [DataRow("corp/api", "..", null)]
    [DataRow("corp/api", ".", null)]
    [DataRow("corp/api", "1.0", "..")]
    public async Task OciRegistryClientGetImageConfigurationAsyncDotSegmentReferenceReturnsNotFoundWithoutRequestAsync(string repository, string tag, string? digest)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetImageConfigurationAsync(new ImageReference
                                                             {
                                                                 Registry = "mcr.microsoft.com",
                                                                 Repository = repository,
                                                                 Tag = tag,
                                                                 Digest = digest,
                                                             },
                                                             CancellationToken.None)
                                 .ConfigureAwait(false);

        AssertDotSegmentRefusal(result.Status, result.Message, handler, logger);
    }

    /// <summary>
    /// Verify the OCI tags listing answers not found without a request or a log entry for a repository with a dot segment
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncDotSegmentRepositoryReturnsNotFoundWithoutRequestAsync()
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetTagsAsync("mcr.microsoft.com",
                                               "corp/../../../v2/_catalog",
                                               cancellationToken: CancellationToken.None)
                                 .ConfigureAwait(false);

        AssertDotSegmentRefusal(result.Status, result.Message, handler, logger);
    }

    /// <summary>
    /// Verify the OCI image configuration lookup does not request a configuration blob whose digest is a dot segment
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetImageConfigurationAsyncDotSegmentConfigDigestReturnsNotFoundWithoutBlobRequestAsync()
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/corp/api/manifests/1.0",
                            CreateManifestResponse("sha256:manifest",
                                                   """
                                                   { "schemaVersion": 2, "config": { "digest": ".." } }
                                                   """));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetImageConfigurationAsync(new ImageReference
                                                             {
                                                                 Registry = "mcr.microsoft.com",
                                                                 Repository = "corp/api",
                                                                 Tag = "1.0",
                                                             },
                                                             CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.NotFound, result.Status, "A configuration digest with a dot segment must be answered as not found");
        Assert.AreEqual(RegistryReferenceValidator.DotSegmentMessage, result.Message, "The message must be the fixed dot-segment text");
        Assert.HasCount(1, handler.Requests, "Only the manifest may be requested, never the blob");
        Assert.AreEqual("https://mcr.microsoft.com/v2/corp/api/manifests/1.0",
                        handler.Requests[0].RequestUri,
                        "The one request must be the manifest");
    }

    /// <summary>
    /// Verify the OCI tag lookup does not request a platform manifest whose digest in the manifest list is a dot segment
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagAsyncDotSegmentManifestListDigestReturnsNotFoundAsync()
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/corp/api/manifests/1.0",
                            CreateManifestListResponse("sha256:index",
                                                       """
                                                       {
                                                         "schemaVersion": 2,
                                                         "manifests": [
                                                           { "digest": "..", "platform": { "os": "linux", "architecture": "amd64" } }
                                                         ]
                                                       }
                                                       """));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagAsync(new ImageReference
                                              {
                                                  Registry = "mcr.microsoft.com",
                                                  Repository = "corp/api",
                                                  Tag = "1.0",
                                              },
                                              "linux",
                                              "amd64",
                                              CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.NotFound, result.Status, "A manifest-list digest with a dot segment must be answered as not found");
        Assert.AreEqual(RegistryReferenceValidator.DotSegmentMessage, result.Message, "The message must be the fixed dot-segment text");
        Assert.HasCount(1, handler.Requests, "Only the manifest list may be requested, never the platform manifest");
        Assert.AreEqual("https://mcr.microsoft.com/v2/corp/api/manifests/1.0",
                        handler.Requests[0].RequestUri,
                        "The one request must be the manifest list");
    }

    /// <summary>
    /// Verify the OCI tag lookup keeps a repository segment that only contains dots or percent text
    /// </summary>
    /// <param name="repository">Repository</param>
    /// <param name="expectedUri">Expected manifest request URI</param>
    /// <returns>Task</returns>
    [TestMethod]
    [DataRow("corp/my.app", "https://mcr.microsoft.com/v2/corp/my.app/manifests/1.0")]
    [DataRow("corp/.../api", "https://mcr.microsoft.com/v2/corp/.../api/manifests/1.0")]
    [DataRow("corp/%2E%2E/api", "https://mcr.microsoft.com/v2/corp/%252E%252E/api/manifests/1.0")]
    public async Task OciRegistryClientGetTagAsyncDotsInsideSegmentKeepsSegmentAsync(string repository, string expectedUri)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse(expectedUri,
                            CreateManifestResponse("sha256:manifest",
                                                   """
                                                   { "schemaVersion": 2, "created": "2026-05-01T10:00:00Z", "config": { "digest": "sha256:config" } }
                                                   """));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagAsync(new ImageReference
                                              {
                                                  Registry = "mcr.microsoft.com",
                                                  Repository = repository,
                                                  Tag = "1.0",
                                              },
                                              "linux",
                                              "amd64",
                                              CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "A segment that is not exactly a dot segment must not be refused");
        Assert.HasCount(1, handler.Requests, "Exactly the manifest request must be sent");
        Assert.AreEqual(expectedUri, handler.Requests[0].RequestUri, "Every segment must be requested as written");
    }

    /// <summary>
    /// Verify the OCI tag lookup answers not found without a request or a log entry for a registry that is not a host with an optional port
    /// </summary>
    /// <param name="registry">Registry that is not a valid host with an optional port</param>
    /// <returns>Task</returns>
    [TestMethod]
    [DataRow(".")]
    [DataRow("..")]
    [DataRow("...")]
    [DataRow(".a")]
    [DataRow("a..b")]
    [DataRow("a.")]
    [DataRow("-a.com")]
    [DataRow("a_b.com")]
    [DataRow("http:")]
    [DataRow("http:evil.com")]
    [DataRow("mailto:x")]
    [DataRow("user:pw")]
    [DataRow("localhost:")]
    [DataRow("localhost:abc")]
    [DataRow("localhost:99999")]
    [DataRow("localhost:0")]
    [DataRow("evil.com:5000:6000")]
    [DataRow("evil.com?x")]
    [DataRow("evil.com#x")]
    [DataRow("evil.com\\x")]
    [DataRow("evil.com%2Fx")]
    [DataRow("a b.com")]
    [DataRow("ex\xE4mple.com")]
    [DataRow("[::1")]
    [DataRow("[a]")]
    [DataRow("https://ghcr.io")]
    [DataRow(OverlongRegistry)]
    public async Task OciRegistryClientGetTagAsyncInvalidRegistryReturnsNotFoundWithoutRequestAsync(string registry)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetTagAsync(new ImageReference
                                              {
                                                  Registry = registry,
                                                  Repository = "corp/api",
                                                  Tag = "1.0",
                                              },
                                              "linux",
                                              "amd64",
                                              CancellationToken.None)
                                 .ConfigureAwait(false);

        AssertInvalidRegistryRefusal(result.Status, result.Message, handler, logger);
    }

    /// <summary>
    /// Verify the OCI tags listing answers not found without a request or a log entry for a registry that is not a host with an optional port
    /// </summary>
    /// <param name="registry">Registry that is not a valid host with an optional port</param>
    /// <returns>Task</returns>
    [TestMethod]
    [DataRow(".")]
    [DataRow("..")]
    [DataRow("evil.com?x")]
    [DataRow("localhost:99999")]
    [DataRow("\u212Aevil.com")]
    [DataRow(" a.b")]
    [DataRow("a.b\n")]
    public async Task OciRegistryClientGetTagsAsyncInvalidRegistryReturnsNotFoundWithoutRequestAsync(string registry)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetTagsAsync(registry,
                                               "corp/api",
                                               cancellationToken: CancellationToken.None)
                                 .ConfigureAwait(false);

        AssertInvalidRegistryRefusal(result.Status, result.Message, handler, logger);
    }

    /// <summary>
    /// Verify the OCI image configuration lookup answers not found without a request or a log entry for a registry that is not a host with an optional port
    /// </summary>
    /// <param name="registry">Registry that is not a valid host with an optional port</param>
    /// <returns>Task</returns>
    [TestMethod]
    [DataRow(".")]
    [DataRow("..")]
    [DataRow("evil.com?x")]
    [DataRow("localhost:99999")]
    public async Task OciRegistryClientGetImageConfigurationAsyncInvalidRegistryReturnsNotFoundWithoutRequestAsync(string registry)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetImageConfigurationAsync(new ImageReference
                                                             {
                                                                 Registry = registry,
                                                                 Repository = "corp/api",
                                                                 Tag = "1.0",
                                                             },
                                                             CancellationToken.None)
                                 .ConfigureAwait(false);

        AssertInvalidRegistryRefusal(result.Status, result.Message, handler, logger);
    }

    /// <summary>
    /// Verify the OCI tag lookup requests the host and the port of a registry with a port
    /// </summary>
    /// <param name="registry">Registry with a port</param>
    /// <returns>Task</returns>
    [TestMethod]
    [DataRow("localhost:5000")]
    [DataRow("registry.example.com:5000")]
    [DataRow("127.0.0.1:5000")]
    [DataRow("[::1]:5000")]
    public async Task OciRegistryClientGetTagAsyncRegistryWithPortRequestsHostAndPortAsync(string registry)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        var manifestUri = $"https://{registry}/v2/corp/api/manifests/1.0";

        handler.AddResponse(manifestUri,
                            CreateManifestResponse("sha256:port-tag", """{ "schemaVersion": 2, "created": "2026-05-01T10:00:00Z", "config": { "digest": "sha256:config" } }"""));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagAsync(new ImageReference
                                              {
                                                  Registry = registry,
                                                  Repository = "corp/api",
                                                  Tag = "1.0",
                                              },
                                              "linux",
                                              "amd64",
                                              CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "A registry with a port must be addressed and the lookup must succeed");
        Assert.IsNotNull(result.Data, "The lookup must return tag data");
        Assert.AreEqual("sha256:port-tag", result.Data.Digest, "The digest must come from the manifest of the registry with the port");
        Assert.AreSequenceEqual([new Uri(manifestUri).AbsoluteUri],
                                [.. handler.Requests.Select(request => request.RequestUri)],
                                "Exactly one request must go to the host and the port of the registry");
    }

    /// <summary>
    /// Verify the OCI tags listing keeps the host and the port of a registry with a port
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncRegistryWithPortKeepsPortAsync()
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        var tagsUri = "https://registry.example.com:5000/v2/corp/api/tags/list?n=100";

        handler.AddJsonResponse(tagsUri, """{"name":"corp/api","tags":[]}""");

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagsAsync("Registry.Example.com:5000",
                                               "corp/api",
                                               cancellationToken: CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "The tag listing of a registry with a port must succeed");
        Assert.AreSequenceEqual([tagsUri],
                                [.. handler.Requests.Select(request => request.RequestUri)],
                                "The tag listing must request the lower-cased host with its port");
    }

    /// <summary>
    /// Verify a configuration lookup carries the status of a manifest answer that is not a success
    /// </summary>
    /// <param name="statusCode">Status of the manifest answer</param>
    /// <param name="expected">Expected status of the lookup</param>
    /// <returns>Task</returns>
    [TestMethod]
    [DataRow(HttpStatusCode.NotFound, ExternalOperationStatus.NotFound)]
    [DataRow(HttpStatusCode.InternalServerError, ExternalOperationStatus.Failed)]
    public async Task OciRegistryClientGetImageConfigurationAsyncWhenManifestAnswersErrorCarriesStatusAsync(HttpStatusCode statusCode, ExternalOperationStatus expected)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/dotnet/aspnet/manifests/8.0", new HttpResponseMessage(statusCode));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetImageConfigurationAsync(CreateAspNetReference(), CancellationToken.None).ConfigureAwait(false);

        Assert.AreEqual(expected, result.Status, "The lookup must carry the status of the manifest answer");
        Assert.IsFalse(string.IsNullOrEmpty(result.Message), "The lookup must carry a message");
    }

    /// <summary>
    /// Verify a configuration lookup of a manifest without a config digest is answered as not found
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetImageConfigurationAsyncWhenManifestHasNoConfigDigestReturnsNotFoundAsync()
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/dotnet/aspnet/manifests/8.0",
                            CreateManifestResponse("sha256:aspnet", """{ "schemaVersion": 2 }"""));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());
        var imageReference = CreateAspNetReference();

        var result = await client.GetImageConfigurationAsync(imageReference, CancellationToken.None).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.NotFound, result.Status, "A manifest without a config digest must be answered as not found");
        Assert.AreEqual($"Registry image '{imageReference.FullReference}' did not expose a config digest", result.Message, "The message must name the image");
    }

    /// <summary>
    /// Verify a configuration lookup carries the status of a config blob answer that is not a success
    /// </summary>
    /// <param name="statusCode">Status of the blob answer</param>
    /// <param name="expected">Expected status of the lookup</param>
    /// <returns>Task</returns>
    [TestMethod]
    [DataRow(HttpStatusCode.NotFound, ExternalOperationStatus.NotFound)]
    [DataRow(HttpStatusCode.InternalServerError, ExternalOperationStatus.Failed)]
    public async Task OciRegistryClientGetImageConfigurationAsyncWhenBlobAnswersErrorCarriesStatusAsync(HttpStatusCode statusCode, ExternalOperationStatus expected)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/dotnet/aspnet/manifests/8.0",
                            CreateManifestResponse("sha256:aspnet", """{ "schemaVersion": 2, "config": { "digest": "sha256:aspnet-config" } }"""));
        handler.AddResponse("https://mcr.microsoft.com/v2/dotnet/aspnet/blobs/sha256%3Aaspnet-config", new HttpResponseMessage(statusCode));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetImageConfigurationAsync(CreateAspNetReference(), CancellationToken.None).ConfigureAwait(false);

        Assert.AreEqual(expected, result.Status, "The lookup must carry the status of the blob answer");
        Assert.IsFalse(string.IsNullOrEmpty(result.Message), "The lookup must carry a message");
    }

    /// <summary>
    /// Verify a tag lookup fails when the manifest list has no usable platform manifest
    /// </summary>
    /// <param name="manifestListJson">Manifest list body</param>
    /// <param name="expectedMessage">Expected failure message</param>
    /// <returns>Task</returns>
    [TestMethod]
    [DataRow("""{ "schemaVersion": 2 }""", "Manifest list for 'mcr.microsoft.com/mssql/server:latest' did not contain any platform manifests")]
    [DataRow("""{ "schemaVersion": 2, "manifests": [] }""", "Manifest list for 'mcr.microsoft.com/mssql/server:latest' did not expose a target manifest digest")]
    public async Task OciRegistryClientGetTagAsyncWhenManifestListHasNoPlatformManifestReturnsFailedAsync(string manifestListJson, string expectedMessage)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/latest", CreateManifestListResponse("sha256:index", manifestListJson));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagAsync(CreateSqlServerReference(), "linux", "arm64", CancellationToken.None).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A manifest list without a platform manifest must fail");
        Assert.AreEqual(expectedMessage, result.Message, "The failure must name the missing part of the manifest list");
    }

    /// <summary>
    /// Verify a tag lookup carries the status of the platform manifest answer that is not a success
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagAsyncWhenPlatformManifestIsMissingReturnsNotFoundAsync()
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/latest",
                            CreateManifestListResponse("sha256:index", """{ "schemaVersion": 2, "manifests": [ { "digest": "sha256:arm64", "platform": { "os": "linux", "architecture": "arm64" } } ] }"""));
        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/sha256%3Aarm64", new HttpResponseMessage(HttpStatusCode.NotFound));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagAsync(CreateSqlServerReference(), "linux", "arm64", CancellationToken.None).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.NotFound, result.Status, "A missing platform manifest must be answered as not found");
    }

    /// <summary>
    /// Verify a token exchange whose answer carries no token fails the tag lookup
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagAsyncWhenTokenAnswerHasNoTokenReturnsFailedAsync()
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/latest",
                            CreateUnauthorizedResponse("https://mcr.microsoft.com/oauth2/token",
                                                       "mcr.microsoft.com",
                                                       "repository:mssql/server:pull"));
        handler.AddJsonResponse("https://mcr.microsoft.com/oauth2/token?service=mcr.microsoft.com&scope=repository%3Amssql%2Fserver%3Apull", """{ "expires_in": 60 }""");

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagAsync(CreateSqlServerReference(), "linux", "arm64", CancellationToken.None).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A token answer without a token must fail the lookup");
        Assert.IsFalse(string.IsNullOrEmpty(result.Message), "The lookup must carry a message");
    }

    /// <summary>
    /// Verify a tag listing of a repository the registry does not know is answered as not found
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task OciRegistryClientGetTagsAsyncWhenRepositoryIsMissingReturnsNotFoundAsync()
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100", new HttpResponseMessage(HttpStatusCode.NotFound));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagsAsync("mcr.microsoft.com", "mssql/server", cancellationToken: CancellationToken.None).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.NotFound, result.Status, "A missing repository must be answered as not found");
        Assert.AreEqual("Repository 'mssql/server' was not found in registry 'mcr.microsoft.com'", result.Message, "The message must name the repository and the registry");
    }

    /// <summary>
    /// Verify every OCI call answers a transport error as failed with the connection-failed reason and logs it once
    /// </summary>
    /// <param name="operation">Name of the call</param>
    /// <param name="expectedMessage">Expected failure message</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("Tag", "Registry tag lookup failed for 'mcr.microsoft.com/mssql/server:latest': connection failed")]
    [DataRow("Tags", "Tag lookup failed for 'mcr.microsoft.com/mssql/server': connection failed")]
    [DataRow("Configuration", "Registry image configuration lookup failed for 'mcr.microsoft.com/mssql/server:latest': connection failed")]
    public async Task OciRegistryClientCallTransportErrorReturnsConnectionFailedAsync(string operation, string expectedMessage)
    {
        var injected = new HttpRequestException(HttpRequestError.ConnectionError, "Connection refused (registry.internal.test:443)");
        var logger = new TestLogger<OciRegistryClient>();

        using var handler = new DelegateHttpMessageHandler(_ => throw injected);
        using var httpClient = CreateRegistryHttpClient(handler);

        var client = new OciRegistryClient(httpClient, logger);

        var (status, message) = await RunCallAsync(client, operation, TestContext.CancellationToken).ConfigureAwait(false);

        var warning = AssertSingleFailureWarning(logger);

        Assert.AreEqual(ExternalOperationStatus.Failed, status, $"The {operation} call must answer a transport error as failed");
        Assert.AreEqual(expectedMessage, message, "The transport error must be reported with the fixed connection-failed reason");
        Assert.AreSame(injected, warning.Exception, "The warning must carry the transport exception");
    }

    /// <summary>
    /// Verify every OCI call answers a body read error as failed with the connection-failed reason and logs it once
    /// </summary>
    /// <param name="operation">Name of the call</param>
    /// <param name="expectedMessage">Expected failure message</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("Tag", "Registry tag lookup failed for 'mcr.microsoft.com/mssql/server:latest': connection failed")]
    [DataRow("Tags", "Tag lookup failed for 'mcr.microsoft.com/mssql/server': connection failed")]
    [DataRow("Configuration", "Registry image configuration lookup failed for 'mcr.microsoft.com/mssql/server:latest': connection failed")]
    public async Task OciRegistryClientCallBodyReadErrorReturnsConnectionFailedAsync(string operation, string expectedMessage)
    {
        var logger = new TestLogger<OciRegistryClient>();

        using var handler = new DelegateHttpMessageHandler(_ => CreateFailingBodyResponse());
        using var httpClient = CreateRegistryHttpClient(handler);

        var client = new OciRegistryClient(httpClient, logger);

        var (status, message) = await RunCallAsync(client, operation, TestContext.CancellationToken).ConfigureAwait(false);

        var warning = AssertSingleFailureWarning(logger);

        Assert.AreEqual(ExternalOperationStatus.Failed, status, $"The {operation} call must answer a body read error as failed");
        Assert.AreEqual(expectedMessage, message, "The body read error must be reported with the fixed connection-failed reason");
        Assert.IsInstanceOfType<IOException>(warning.Exception, "The warning must carry the I/O exception");
    }

    /// <summary>
    /// Verify every OCI call answers a request timeout as failed with the timed-out reason and logs it once
    /// </summary>
    /// <param name="operation">Name of the call</param>
    /// <param name="expectedMessage">Expected failure message</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("Tag", "Registry tag lookup failed for 'mcr.microsoft.com/mssql/server:latest': timed out after 30 seconds")]
    [DataRow("Tags", "Tag lookup failed for 'mcr.microsoft.com/mssql/server': timed out after 30 seconds")]
    [DataRow("Configuration", "Reading the image configuration of 'mcr.microsoft.com/mssql/server:latest' timed out after 30 seconds while fetching the manifest (DockerUpdateGuard:DockerHub:RequestTimeoutSeconds)")]
    public async Task OciRegistryClientCallTimeoutReturnsTimedOutAsync(string operation, string expectedMessage)
    {
        var logger = new TestLogger<OciRegistryClient>();

        using var handler = new DelegateHttpMessageHandler(_ => throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout of 30 seconds elapsing.", new TimeoutException()));
        using var httpClient = CreateRegistryHttpClient(handler);

        var client = new OciRegistryClient(httpClient, logger);

        var (status, message) = await RunCallAsync(client, operation, TestContext.CancellationToken).ConfigureAwait(false);

        AssertSingleFailureWarning(logger);

        Assert.AreEqual(ExternalOperationStatus.Failed, status, $"The {operation} call must answer a request timeout as failed");
        Assert.AreEqual(expectedMessage, message, "The timeout must be reported with the request timeout in seconds");
    }

    /// <summary>
    /// Verify every OCI call throws the caller's cancellation and logs no failure warning
    /// </summary>
    /// <param name="operation">Name of the call</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("Tag")]
    [DataRow("Tags")]
    [DataRow("Configuration")]
    public async Task OciRegistryClientCallCallerCancelledThrowsOperationCanceledExceptionAsync(string operation)
    {
        var logger = new TestLogger<OciRegistryClient>();

        using var callerCancellation = new CancellationTokenSource();
        using var handler = new DelegateHttpMessageHandler(_ => CancelCaller(callerCancellation));
        using var httpClient = CreateRegistryHttpClient(handler);

        var client = new OciRegistryClient(httpClient, logger);

        await Assert.ThrowsAsync<OperationCanceledException>(() => RunCallAsync(client, operation, callerCancellation.Token),
                                                             $"The {operation} call must let the caller's cancellation propagate").ConfigureAwait(false);

        Assert.DoesNotContain(entry => entry.EventId.Id == 2100, logger.Entries, "A cancellation by the caller must not be logged as a failed call");
    }

    /// <summary>
    /// Verify a cancellation by the caller during a tag's manifest lookup is not swallowed as a tag listed by name
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task OciRegistryClientGetTagsAsyncCallerCancelledDuringTagLookupThrowsOperationCanceledExceptionAsync()
    {
        var logger = new TestLogger<OciRegistryClient>();

        using var callerCancellation = new CancellationTokenSource();
        using var handler = new DelegateHttpMessageHandler(request => request.RequestUri!.AbsolutePath.EndsWith("/tags/list", StringComparison.Ordinal)
                                                                          ? CreateTagListResponse("""{ "name": "mssql/server", "tags": [ "1.0", "2.0" ] }""", null)
                                                                          : CancelCaller(callerCancellation));
        using var httpClient = CreateRegistryHttpClient(handler);

        var client = new OciRegistryClient(httpClient, logger);

        await Assert.ThrowsAsync<OperationCanceledException>(() => client.GetTagsAsync("mcr.microsoft.com", "mssql/server", cancellationToken: callerCancellation.Token),
                                                             "The cancellation inside a tag lookup must propagate out of the tag listing").ConfigureAwait(false);

        Assert.DoesNotContain(entry => entry.EventId.Id == 2100, logger.Entries, "A cancellation by the caller must not be logged as a failed call");
    }

    /// <summary>
    /// Verify a tag listing body that stops arriving ends the call as failed with the timed-out reason once the deadline elapses
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task OciRegistryClientTagListingBodyStalledReturnsTimedOutAsync()
    {
        var recorder = new DeadlineTimerRecorder();
        var stalledSent = false;

        using var handler = new DelegateHttpMessageHandler(_ =>
                                                           {
                                                               stalledSent = true;

                                                               return DeadlineTimerRecorder.CreateStalledResponse(HttpStatusCode.OK);
                                                           });
        using var httpClient = recorder.CreateHttpClient(handler, null);

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());
        var stalled = client.GetTagsAsync("ghcr.io", "acme/api", cancellationToken: CancellationToken.None);

        Assert.IsTrue(stalledSent, "The call must have sent the request whose body stalls");
        Assert.IsFalse(stalled.IsCompleted, "The call must still be waiting for the stalled body");
        Assert.IsGreaterThan(0, recorder.TimerCount, "The request must arm a deadline");

        recorder.FireLast();

        var result = await stalled.ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A tag listing body stopped by the deadline must be answered as failed");
        Assert.AreEqual("Tag lookup failed for 'ghcr.io/acme/api': timed out after 30 seconds",
                        result.Message,
                        "A tag listing body stopped by the deadline must report the fixed timed-out reason with the request timeout");
    }

    /// <summary>
    /// Verify a non-success manifest body that stops arriving ends the call as failed with the timed-out reason once the deadline elapses
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task OciRegistryClientErrorBodyStalledReturnsTimedOutAsync()
    {
        var recorder = new DeadlineTimerRecorder();
        var stalledSent = false;

        using var handler = new DelegateHttpMessageHandler(_ =>
                                                           {
                                                               stalledSent = true;

                                                               return DeadlineTimerRecorder.CreateStalledResponse(HttpStatusCode.BadRequest);
                                                           });
        using var httpClient = recorder.CreateHttpClient(handler, null);

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());
        var imageReference = CreateGhcrReference();
        var stalled = client.GetTagAsync(imageReference, "linux", "amd64", CancellationToken.None);

        Assert.IsTrue(stalledSent, "The call must have sent the request whose body stalls");
        Assert.IsFalse(stalled.IsCompleted, "The call must still be waiting for the stalled error body");
        Assert.IsGreaterThan(0, recorder.TimerCount, "The request must arm a deadline");

        recorder.FireLast();

        var result = await stalled.ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "An error body stopped by the deadline must be answered as failed");
        Assert.AreEqual($"Registry tag lookup failed for '{imageReference.FullReference}': timed out after 30 seconds",
                        result.Message,
                        "An error body stopped by the deadline must report the fixed timed-out reason with the request timeout");
    }

    /// <summary>
    /// Verify a bearer token body that stops arriving ends the call as failed with the timed-out reason once the deadline of the token request elapses
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task OciRegistryClientTokenBodyStalledReturnsTimedOutAsync()
    {
        var recorder = new DeadlineTimerRecorder();
        var tokenRequestSent = false;

        using var handler = new DelegateHttpMessageHandler(request =>
                                                           {
                                                               if (request.RequestUri!.AbsolutePath.StartsWith("/v2/", StringComparison.Ordinal))
                                                               {
                                                                   return CreateUnauthorizedResponse("https://ghcr.io/token", "ghcr.io", "repository:acme/api:pull");
                                                               }

                                                               tokenRequestSent = true;

                                                               return DeadlineTimerRecorder.CreateStalledResponse(HttpStatusCode.OK);
                                                           });
        using var httpClient = recorder.CreateHttpClient(handler, null);

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());
        var imageReference = CreateGhcrReference();
        var stalled = client.GetTagAsync(imageReference, "linux", "amd64", CancellationToken.None);

        Assert.IsTrue(tokenRequestSent, "The call must have sent the token request whose body stalls");
        Assert.IsFalse(stalled.IsCompleted, "The call must still be waiting for the stalled token body");
        Assert.AreEqual(2, recorder.TimerCount, "The challenged request and the token request must each arm their own deadline");

        recorder.FireLast();

        var result = await stalled.ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "A token body stopped by the deadline must be answered as failed");
        Assert.AreEqual($"Registry tag lookup failed for '{imageReference.FullReference}': timed out after 30 seconds",
                        result.Message,
                        "A token body stopped by the deadline must report the fixed timed-out reason with the request timeout");
    }

    /// <summary>
    /// Verify a cancellation of the caller's token during a body read ends the call with the cancellation, not with a failed result
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task OciRegistryClientCallerCancelledDuringBodyReadThrowsAsync()
    {
        var recorder = new DeadlineTimerRecorder();
        var logger = new TestLogger<OciRegistryClient>();
        var stalledSent = false;

        using var callerCancellation = new CancellationTokenSource();
        using var handler = new DelegateHttpMessageHandler(_ =>
                                                           {
                                                               stalledSent = true;

                                                               return DeadlineTimerRecorder.CreateStalledResponse(HttpStatusCode.OK);
                                                           });
        using var httpClient = recorder.CreateHttpClient(handler, null);

        var client = new OciRegistryClient(httpClient, logger);
        var stalled = client.GetTagsAsync("ghcr.io", "acme/api", cancellationToken: callerCancellation.Token);

        Assert.IsTrue(stalledSent, "The call must have sent the request whose body stalls");
        Assert.IsFalse(stalled.IsCompleted, "The call must still be waiting for the stalled body");

        await callerCancellation.CancelAsync().ConfigureAwait(false);

        await Assert.ThrowsAsync<OperationCanceledException>(() => stalled, "The caller's cancellation during the body read must propagate").ConfigureAwait(false);

        Assert.DoesNotContain(entry => entry.EventId.Id == 2100, logger.Entries, "A cancellation by the caller must not be logged as a failed call");
    }

    /// <summary>
    /// Verify a missing image reference is refused with an argument null exception for the tag lookup
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task OciRegistryClientGetTagAsyncNullReferenceThrowsArgumentNullExceptionAsync()
    {
        using var handler = new DelegateHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var httpClient = CreateRegistryHttpClient(handler);

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => client.GetTagAsync(null!, "linux", "amd64", TestContext.CancellationToken),
                                                               "A missing reference must stay an argument error and not become a failed result").ConfigureAwait(false);
    }

    /// <summary>
    /// Verify a tag that is no JSON string is skipped, neither inspected nor counted toward the maximum, and nothing is logged as a failure
    /// </summary>
    /// <param name="itemJson">JSON of the tag that is no string</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow("7")]
    [DataRow("1.5")]
    [DataRow("true")]
    [DataRow("false")]
    [DataRow("null")]
    [DataRow("{ \"a\": \"b\" }")]
    [DataRow("[\"x\"]")]
    public async Task OciRegistryClientGetTagsAsyncWhenTagIsNoStringSkipsItAsync(string itemJson)
    {
        var tagListJson = $$"""{ "name": "acme/api", "tags": ["1.0", {{itemJson}}, "2.0", "3.0"] }""";

        using var handler = new DelegateHttpMessageHandler(CreateTagInspectionResponse(tagListJson));
        using var httpClient = CreateRegistryHttpClient(handler);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetTagsAsync("ghcr.io",
                                               "acme/api",
                                               queryOptions: new RegistryTagQueryOptions
                                                             {
                                                                 MaximumTags = 3,
                                                             },
                                               cancellationToken: TestContext.CancellationToken)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, $"A tag {itemJson} that is no string must not fail the listing");
        Assert.IsNotNull(result.Data, "The listing must return the tags");
        Assert.AreSequenceEqual(["1.0", "2.0", "3.0"],
                                [.. result.Data.Select(entity => entity.Tag)],
                                "Exactly the string tags must be listed in order, the skipped item must not count toward the maximum");
        Assert.DoesNotContain(entry => entry.LogLevel == LogLevel.Warning, logger.Entries, "A skipped tag must not be logged as a failure");
    }

    /// <summary>
    /// Verify a tag page of only items that are no strings gives no tags and succeeds
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task OciRegistryClientGetTagsAsyncWhenTagsHoldOnlyNoStringItemsReturnsNoTagsAsync()
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddJsonResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100", """{ "tags": [1, 2, null, true, {}, []] }""");

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetTagsAsync("mcr.microsoft.com", "mssql/server", cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "A page of only tags that are no strings must still succeed");
        Assert.IsNotNull(result.Data, "The listing must return a list");
        Assert.IsEmpty(result.Data, "A page of only tags that are no strings must give no tags");
        Assert.DoesNotContain(entry => entry.LogLevel == LogLevel.Warning, logger.Entries, "Skipped tags must not be logged as a failure");
    }

    /// <summary>
    /// Verify an environment item that is no JSON string is skipped and the other values of the configuration are read
    /// </summary>
    /// <param name="itemJson">JSON of the environment item that is no string</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("7")]
    [DataRow("1.5")]
    [DataRow("true")]
    [DataRow("false")]
    [DataRow("null")]
    [DataRow("{ \"a\": \"b\" }")]
    [DataRow("[\"x\"]")]
    public async Task OciRegistryClientGetImageConfigurationAsyncWhenEnvironmentItemIsNoStringSkipsItAsync(string itemJson)
    {
        var blobJson = ImageConfigurationSamples.OciExampleConfiguration.Replace("ITEM", itemJson, StringComparison.Ordinal);

        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/dotnet/aspnet/manifests/8.0",
                            CreateManifestResponse("sha256:aspnet", """{ "schemaVersion": 2, "config": { "digest": "sha256:aspnet-config" } }"""));
        handler.AddJsonResponse("https://mcr.microsoft.com/v2/dotnet/aspnet/blobs/sha256%3Aaspnet-config", blobJson);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetImageConfigurationAsync(CreateAspNetReference(), TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, $"An environment item {itemJson} that is no string must not fail the lookup");
        Assert.IsNotNull(result.Data, "The lookup must return the configuration");
        Assert.AreSequenceEqual(["PATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin", "FOO=oci_is_a", "BAR=well_written_spec"],
                                [.. result.Data.EnvironmentVariables],
                                "Exactly the string items must be read in order");
        Assert.HasCount(2, result.Data.Labels, "Both labels must be read");
        Assert.AreEqual("https://example.com/project.git", result.Data.Labels["com.example.project.git.url"], "The git url label must be read");
        Assert.AreEqual("45a939b2999782a3f005621a8d0f29aa387e1d6b", result.Data.Labels["com.example.project.git.commit"], "The git commit label must be read");
        Assert.AreEqual("linux", result.Data.OperatingSystem, "The operating system must be read");
        Assert.AreEqual("amd64", result.Data.Architecture, "The architecture must be read");
        Assert.IsNotNull(result.Data.CreatedAtUtc, "The creation time must be read");
        Assert.DoesNotContain(entry => entry.LogLevel == LogLevel.Warning, logger.Entries, "A skipped item must not be logged as a failure");
    }

    /// <summary>
    /// Verify an environment of only items that are no strings gives no variables and succeeds
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task OciRegistryClientGetImageConfigurationAsyncWhenEnvironmentHoldsOnlyNoStringItemsReturnsNoVariablesAsync()
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/dotnet/aspnet/manifests/8.0",
                            CreateManifestResponse("sha256:aspnet", """{ "schemaVersion": 2, "config": { "digest": "sha256:aspnet-config" } }"""));
        handler.AddJsonResponse("https://mcr.microsoft.com/v2/dotnet/aspnet/blobs/sha256%3Aaspnet-config", """{ "config": { "Env": [1, null, true, {}, []] } }""");

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetImageConfigurationAsync(CreateAspNetReference(), TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "An environment of only items that are no strings must still succeed");
        Assert.IsNotNull(result.Data, "The lookup must return the configuration");
        Assert.IsEmpty(result.Data.EnvironmentVariables, "An environment of only items that are no strings must give no variables");
        Assert.DoesNotContain(entry => entry.LogLevel == LogLevel.Warning, logger.Entries, "Skipped items must not be logged as a failure");
    }

    /// <summary>
    /// Verify a token answer whose expiry fields cannot be read as a lifetime still lets the lookup succeed
    /// </summary>
    /// <param name="tokenJson">Token answer</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow("""{ "access_token": "mcr-token", "expires_in": "300" }""")]
    [DataRow("""{ "access_token": "mcr-token", "expires_in": 300, "issued_at": "9999-12-31T23:59:59Z" }""")]
    [DataRow("""{ "access_token": "mcr-token", "expires_in": 99999999999 }""")]
    public async Task OciRegistryClientGetTagAsyncTokenExpiresInNotNumberSucceedsAsync(string tokenJson)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/latest",
                            CreateUnauthorizedResponse("https://mcr.microsoft.com/oauth2/token",
                                                       "mcr.microsoft.com",
                                                       "repository:mssql/server:pull"));
        handler.AddJsonResponse("https://mcr.microsoft.com/oauth2/token?service=mcr.microsoft.com&scope=repository%3Amssql%2Fserver%3Apull", tokenJson);
        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/latest",
                            CreateManifestResponse("sha256:manifest", """{ "schemaVersion": 2, "config": { "digest": "sha256:config" } }"""));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagAsync(CreateSqlServerReference(), "linux", "arm64", CancellationToken.None).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "A token answer with an unreadable expiry must not fail the lookup");
        Assert.IsNotNull(result.Data, "The lookup must return the tag");
        Assert.AreEqual("sha256:manifest", result.Data.Digest, "The lookup must return the digest of the manifest");
    }

    /// <summary>
    /// Verify a tag listing in which one manifest request fails with a transport error lists that tag by name and logs one warning
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task OciRegistryClientGetTagsAsyncTagLookupTransportErrorListsTagByNameAsync()
    {
        var logger = new TestLogger<OciRegistryClient>();

        using var handler = new DelegateHttpMessageHandler(request =>
                                                           {
                                                               var path = request.RequestUri!.AbsolutePath;

                                                               if (path.EndsWith("/tags/list", StringComparison.Ordinal))
                                                               {
                                                                   return CreateTagListResponse("""{ "name": "mssql/server", "tags": [ "1.0", "2.0" ] }""", null);
                                                               }

                                                               return path.EndsWith("/manifests/1.0", StringComparison.Ordinal)
                                                                          ? throw new HttpRequestException(HttpRequestError.ConnectionError, "Connection refused")
                                                                          : CreateManifestResponse("sha256:two", """{ "schemaVersion": 2, "config": { "digest": "sha256:config2" } }""");
                                                           });
        using var httpClient = CreateRegistryHttpClient(handler);

        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetTagsAsync("mcr.microsoft.com", "mssql/server", cancellationToken: CancellationToken.None).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "One failed tag lookup must not fail the tag listing");
        Assert.IsNotNull(result.Data, "The tag listing must return its tags");
        Assert.HasCount(2, result.Data, "Both listed tags must be returned");

        var failed = Assert.ContainsSingle(entry => entry.Tag == "1.0", result.Data, "The tag whose lookup failed must be listed by name");
        var readable = Assert.ContainsSingle(entry => entry.Tag == "2.0", result.Data, "The tag with a readable manifest must be listed");

        Assert.IsNull(failed.Digest, "The tag whose lookup failed must be listed without a digest");
        Assert.AreEqual("sha256:two", readable.Digest, "The readable tag must keep its digest");

        AssertSingleFailureWarning(logger);
    }

    /// <summary>
    /// Verify a configuration lookup reads the platform manifest and never an attestation entry that precedes it
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task OciRegistryClientGetImageConfigurationAsyncAttestationFirstSelectsLinuxManifestAsync()
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://ghcr.io/v2/acme/api/manifests/1.0",
                            CreateManifestListResponse("sha256:index",
                                                       """
                                                       {
                                                         "schemaVersion": 2,
                                                         "manifests": [
                                                           { "digest": "sha256:74ce6925ef89e320a513225ca1ceb74ee90879400cd9fc89303e7bf420ea630f", "platform": { "architecture": "unknown", "os": "unknown" } },
                                                           { "digest": "sha256:fbbd521bd989893b6c350877d17e1eb1126b6a1bfb715c28e6945f1c82ae0093", "platform": { "architecture": "amd64", "os": "linux" } }
                                                         ]
                                                       }
                                                       """));
        handler.AddResponse("https://ghcr.io/v2/acme/api/manifests/sha256%3Afbbd521bd989893b6c350877d17e1eb1126b6a1bfb715c28e6945f1c82ae0093",
                            CreateManifestResponse("sha256:fbbd521bd989893b6c350877d17e1eb1126b6a1bfb715c28e6945f1c82ae0093",
                                                   """{ "schemaVersion": 2, "config": { "digest": "sha256:313029fcb3acece69f9f3294eb1344c8e1ade8ab93d3b42b03e368994da1b587" } }"""));
        handler.AddJsonResponse("https://ghcr.io/v2/acme/api/blobs/sha256%3A313029fcb3acece69f9f3294eb1344c8e1ade8ab93d3b42b03e368994da1b587",
                                """{ "architecture": "amd64", "os": "linux", "config": { "Labels": { "io.hass.type": "core" } } }""");

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetImageConfigurationAsync(CreateGhcrReference(), TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "The configuration of the linux manifest must be read");
        Assert.IsNotNull(result.Data, "The lookup must return the configuration");
        Assert.AreEqual("amd64", result.Data.Architecture, "The configuration must be the one of the linux/amd64 manifest");
        Assert.AreEqual("core", result.Data.Labels["io.hass.type"], "The labels must come from the linux/amd64 configuration");
        Assert.DoesNotContain("https://ghcr.io/v2/acme/api/manifests/sha256%3A74ce6925ef89e320a513225ca1ceb74ee90879400cd9fc89303e7bf420ea630f",
                              [.. handler.Requests.Select(request => request.RequestUri)],
                              "The attestation manifest must never be requested");
    }

    /// <summary>
    /// Verify a configuration lookup without a platform prefers the linux entry over an earlier entry of another operating system
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task OciRegistryClientGetImageConfigurationAsyncNoPlatformPrefersLinuxAsync()
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://ghcr.io/v2/acme/api/manifests/1.0",
                            CreateManifestListResponse("sha256:index",
                                                       """
                                                       {
                                                         "schemaVersion": 2,
                                                         "manifests": [
                                                           { "digest": "sha256:windows", "platform": { "os": "windows", "architecture": "amd64" } },
                                                           { "digest": "sha256:arm64", "platform": { "os": "linux", "architecture": "arm64" } }
                                                         ]
                                                       }
                                                       """));
        handler.AddResponse("https://ghcr.io/v2/acme/api/manifests/sha256%3Aarm64",
                            CreateManifestResponse("sha256:arm64", """{ "schemaVersion": 2, "config": { "digest": "sha256:config-arm64" } }"""));
        handler.AddJsonResponse("https://ghcr.io/v2/acme/api/blobs/sha256%3Aconfig-arm64", """{ "architecture": "arm64", "os": "linux" }""");

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetImageConfigurationAsync(CreateGhcrReference(), TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "The configuration of the linux manifest must be read");
        Assert.IsNotNull(result.Data, "The lookup must return the configuration");
        Assert.AreEqual("arm64", result.Data.Architecture, "The configuration must be the one of the linux/arm64 manifest");
    }

    /// <summary>
    /// Verify a tag lookup with a requested windows platform follows the windows entry of the index
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task OciRegistryClientGetTagAsyncRequestedWindowsPlatformSelectsWindowsManifestAsync()
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://ghcr.io/v2/acme/api/manifests/1.0",
                            CreateManifestListResponse("sha256:index",
                                                       """
                                                       {
                                                         "schemaVersion": 2,
                                                         "manifests": [
                                                           { "digest": "sha256:windows", "platform": { "os": "windows", "architecture": "amd64" } },
                                                           { "digest": "sha256:arm64", "platform": { "os": "linux", "architecture": "arm64" } }
                                                         ]
                                                       }
                                                       """));
        handler.AddResponse("https://ghcr.io/v2/acme/api/manifests/sha256%3Awindows",
                            CreateManifestResponse("sha256:windows", """{ "schemaVersion": 2, "created": "2026-05-01T10:00:00Z", "config": { "digest": "sha256:config-windows" } }"""));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagAsync(CreateGhcrReference(), "windows", "amd64", TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "The lookup must follow the windows entry");
        Assert.AreSequenceEqual(["https://ghcr.io/v2/acme/api/manifests/1.0", "https://ghcr.io/v2/acme/api/manifests/sha256%3Awindows"],
                                [.. handler.Requests.Select(request => request.RequestUri)],
                                "Only the index and the windows/amd64 manifest may be requested");
    }

    /// <summary>
    /// Verify a tag lookup with a platform no entry matches follows the linux entry and never the attestation
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task OciRegistryClientGetTagAsyncUnmatchedPlatformSkipsUnknownEntriesAsync()
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://ghcr.io/v2/acme/api/manifests/1.0",
                            CreateManifestListResponse("sha256:index",
                                                       """
                                                       {
                                                         "schemaVersion": 2,
                                                         "manifests": [
                                                           { "digest": "sha256:attestation", "platform": { "os": "unknown", "architecture": "unknown" } },
                                                           { "digest": "sha256:amd64", "platform": { "os": "linux", "architecture": "amd64" } }
                                                         ]
                                                       }
                                                       """));
        handler.AddResponse("https://ghcr.io/v2/acme/api/manifests/sha256%3Aamd64",
                            CreateManifestResponse("sha256:amd64", """{ "schemaVersion": 2, "created": "2026-05-01T10:00:00Z", "config": { "digest": "sha256:config-amd64" } }"""));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var result = await client.GetTagAsync(CreateGhcrReference(), "linux", "s390x", TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "The lookup must follow the linux entry");
        Assert.AreSequenceEqual(["https://ghcr.io/v2/acme/api/manifests/1.0", "https://ghcr.io/v2/acme/api/manifests/sha256%3Aamd64"],
                                [.. handler.Requests.Select(request => request.RequestUri)],
                                "Only the index and the linux/amd64 manifest may be requested, never the attestation");
    }

    /// <summary>
    /// Verify an index whose entries are all unusable answers a failed result with the fixed message for a tag lookup and a configuration lookup
    /// </summary>
    /// <param name="operation">Name of the call</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow("Tag")]
    [DataRow("Configuration")]
    public async Task OciRegistryClientCallOnlyUnknownPlatformsReturnsFailedAsync(string operation)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/latest",
                            CreateManifestListResponse("sha256:index",
                                                       """
                                                       {
                                                         "schemaVersion": 2,
                                                         "manifests": [
                                                           { "digest": "sha256:attestation1", "platform": { "os": "unknown", "architecture": "unknown" } },
                                                           { "digest": "sha256:attestation2", "platform": { "os": "unknown", "architecture": "unknown" } }
                                                         ]
                                                       }
                                                       """));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var (status, message) = await RunCallAsync(client, operation, TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, status, $"The {operation} call must fail when the index has only unusable entries");
        Assert.AreEqual("Manifest list for 'mcr.microsoft.com/mssql/server:latest' did not expose a target manifest digest",
                        message,
                        "The failure must be the fixed text for an index without a target manifest");
        Assert.HasCount(1, handler.Requests, "No attestation manifest may be requested");
    }

    /// <summary>
    /// Verify a chosen index entry that is answered with an index again fails the lookup without a further request
    /// </summary>
    /// <param name="operation">Name of the call</param>
    /// <param name="contentType">Content type of the entry's answer</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [TestCategory("AC2")]
    [DataRow("Tag", "application/vnd.oci.image.index.v1+json")]
    [DataRow("Tag", "application/vnd.docker.distribution.manifest.list.v2+json")]
    [DataRow("Tag", "APPLICATION/VND.OCI.IMAGE.INDEX.V1+JSON")]
    [DataRow("Tag", "application/vnd.oci.image.index.v1+json; charset=utf-8")]
    [DataRow("Configuration", "application/vnd.oci.image.index.v1+json")]
    [DataRow("Configuration", "application/vnd.docker.distribution.manifest.list.v2+json")]
    public async Task OciRegistryClientCallNestedIndexReturnsFailedWithoutFurtherRequestAsync(string operation, string contentType)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/latest",
                            CreateManifestListResponse("sha256:index",
                                                       """
                                                       {
                                                         "schemaVersion": 2,
                                                         "manifests": [
                                                           { "digest": "sha256:nested", "platform": { "os": "linux", "architecture": "amd64" } }
                                                         ]
                                                       }
                                                       """));

        var nestedResponse = CreateManifestListResponse("sha256:nested",
                                                        """
                                                        {
                                                          "schemaVersion": 2,
                                                          "manifests": [
                                                            { "digest": "sha256:leaf", "platform": { "os": "linux", "architecture": "amd64" } }
                                                          ]
                                                        }
                                                        """);

        nestedResponse.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/sha256%3Anested", nestedResponse);
        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/sha256%3Aleaf",
                            CreateManifestResponse("sha256:leaf", """{ "schemaVersion": 2, "config": { "digest": "sha256:config-leaf" } }"""));
        handler.AddJsonResponse("https://mcr.microsoft.com/v2/mssql/server/blobs/sha256%3Aconfig-leaf", """{ "architecture": "amd64", "os": "linux" }""");

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        var (status, message) = await RunCallAsync(client, operation, TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Failed, status, $"The {operation} call must fail when the chosen entry is an index again");
        Assert.AreEqual("Manifest list for 'mcr.microsoft.com/mssql/server:latest' named another manifest list instead of a platform manifest",
                        message,
                        "The failure must be the fixed text for a nested index");
        Assert.HasCount(2, handler.Requests, "Only the index and its chosen entry may be requested");
    }

    /// <summary>
    /// Verify a tag listing page whose root is not a JSON object is answered as an invalid response
    /// </summary>
    /// <param name="pageJson">Body of the tag listing page</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("[]")]
    [DataRow("\"x\"")]
    [DataRow("7")]
    [DataRow("null")]
    public async Task OciRegistryClientGetTagsAsyncWhenTagPageIsNoObjectReturnsInvalidResponseAsync(string pageJson)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddJsonResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100", pageJson);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetTagsAsync("mcr.microsoft.com", "mssql/server", cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

        AssertInvalidResponse(result, "Tag lookup failed for 'mcr.microsoft.com/mssql/server': invalid response", "mcr.microsoft.com/mssql/server", logger);
        AssertNotAnObjectRefusal(logger);
    }

    /// <summary>
    /// Verify a tag lookup whose manifest or index root is not a JSON object is answered as an invalid response
    /// </summary>
    /// <param name="mediaType">Media type of the answer</param>
    /// <param name="manifestJson">Body of the answer</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DynamicData(nameof(GetNoObjectManifestAnswers))]
    public async Task OciRegistryClientGetTagAsyncWhenManifestIsNoObjectReturnsInvalidResponseAsync(string mediaType, string manifestJson)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/latest", CreateTypedManifestResponse("sha256:manifest", manifestJson, mediaType));

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);
        var imageReference = CreateSqlServerReference();

        var result = await client.GetTagAsync(imageReference, "linux", "amd64", TestContext.CancellationToken).ConfigureAwait(false);

        AssertInvalidResponse(result, $"Registry tag lookup failed for '{imageReference.FullReference}': invalid response", imageReference.FullReference, logger);
        AssertNotAnObjectRefusal(logger);
    }

    /// <summary>
    /// Verify an image configuration lookup whose configuration blob root is not a JSON object is answered as an invalid response
    /// </summary>
    /// <param name="blobJson">Body of the configuration blob</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("[]")]
    [DataRow("\"x\"")]
    [DataRow("7")]
    [DataRow("null")]
    public async Task OciRegistryClientGetImageConfigurationAsyncWhenConfigurationBlobIsNoObjectReturnsInvalidResponseAsync(string blobJson)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/dotnet/aspnet/manifests/8.0",
                            CreateManifestResponse("sha256:aspnet", """{ "schemaVersion": 2, "config": { "digest": "sha256:aspnet-config" } }"""));
        handler.AddJsonResponse("https://mcr.microsoft.com/v2/dotnet/aspnet/blobs/sha256%3Aaspnet-config", blobJson);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);
        var imageReference = CreateAspNetReference();

        var result = await client.GetImageConfigurationAsync(imageReference, TestContext.CancellationToken).ConfigureAwait(false);

        AssertInvalidResponse(result, $"Registry image configuration lookup failed for '{imageReference.FullReference}': invalid response", imageReference.FullReference, logger);
        AssertNotAnObjectRefusal(logger);
    }

    /// <summary>
    /// Verify a tag lookup whose bearer token answer is not a JSON object is answered as an invalid response
    /// </summary>
    /// <param name="tokenJson">Body of the token answer</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("[]")]
    [DataRow("\"x\"")]
    [DataRow("7")]
    [DataRow("null")]
    public async Task OciRegistryClientGetTagAsyncWhenTokenAnswerIsNoObjectReturnsInvalidResponseAsync(string tokenJson)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/latest",
                            CreateUnauthorizedResponse("https://mcr.microsoft.com/oauth2/token",
                                                       "mcr.microsoft.com",
                                                       "repository:mssql/server:pull"));
        handler.AddJsonResponse("https://mcr.microsoft.com/oauth2/token?service=mcr.microsoft.com&scope=repository%3Amssql%2Fserver%3Apull", tokenJson);

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);
        var imageReference = CreateSqlServerReference();

        var result = await client.GetTagAsync(imageReference, "linux", "amd64", TestContext.CancellationToken).ConfigureAwait(false);

        AssertInvalidResponse(result, $"Registry tag lookup failed for '{imageReference.FullReference}': invalid response", imageReference.FullReference, logger);
        AssertNotAnObjectRefusal(logger);
    }

    /// <summary>
    /// Verify a tag listing in which only one manifest is not a JSON object succeeds and lists that tag by name only
    /// </summary>
    /// <param name="manifestJson">Body of the manifest of the second tag</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("[]")]
    [DataRow("\"x\"")]
    [DataRow("7")]
    [DataRow("null")]
    public async Task OciRegistryClientGetTagsAsyncWhenInspectedManifestIsNoObjectListsTagByNameAsync(string manifestJson)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddJsonResponse("https://mcr.microsoft.com/v2/mssql/server/tags/list?n=100", """{ "name": "mssql/server", "tags": [ "1.0", "2.0" ] }""");
        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/1.0",
                            CreateManifestResponse("sha256:one", """{ "schemaVersion": 2, "config": { "digest": "sha256:config1" } }"""));
        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/2.0", CreateManifestResponse("sha256:two", manifestJson));

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetTagsAsync("mcr.microsoft.com", "mssql/server", cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, "One manifest that is not a JSON object must not fail the tag listing");
        Assert.IsNotNull(result.Data, "The tag listing must return its tags");
        Assert.HasCount(2, result.Data, "Both listed tags must be returned");

        var readable = Assert.ContainsSingle(entry => entry.Tag == "1.0", result.Data, "The tag with a readable manifest must be listed");
        var unreadable = Assert.ContainsSingle(entry => entry.Tag == "2.0", result.Data, "The tag with a manifest that is not a JSON object must be listed by name");

        Assert.AreEqual("sha256:one", readable.Digest, "The readable tag must keep its digest");
        Assert.IsNull(unreadable.Digest, "The tag with a manifest that is not a JSON object must be listed by name only, without a digest");
        AssertNotAnObjectRefusal(logger);
    }

    /// <summary>
    /// Verify a manifest whose config is not a JSON object names no configuration blob: the configuration lookup answers not found without a blob request or a warning
    /// </summary>
    /// <param name="configJson">Value of the config of the manifest</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow("[]")]
    [DataRow("\"x\"")]
    [DataRow("7")]
    [DataRow("null")]
    [DataRow("true")]
    public async Task OciRegistryClientGetImageConfigurationAsyncWhenManifestConfigIsNoObjectReturnsNotFoundAsync(string configJson)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/dotnet/aspnet/manifests/8.0",
                            CreateManifestResponse("sha256:aspnet", ImageManifestSamples.CreateOciExampleManifest(configJson)));

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);
        var imageReference = CreateAspNetReference();

        var result = await client.GetImageConfigurationAsync(imageReference, TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.NotFound, result.Status, $"A config {configJson} that is not an object must be answered as not found");
        Assert.AreEqual($"Registry image '{imageReference.FullReference}' did not expose a config digest", result.Message, "The message must name the image");
        Assert.DoesNotContain(request => request.RequestUri.Contains("/blobs/", StringComparison.Ordinal), handler.Requests, "No configuration blob may be requested");
        Assert.DoesNotContain(entry => entry.LogLevel == LogLevel.Warning, logger.Entries, "A config that is not an object must not be logged as a failure");
    }

    /// <summary>
    /// Verify an image index with an entry that is not a JSON object is read without it: the lookup succeeds with the configuration of the chosen entry and no warning
    /// </summary>
    /// <param name="entryJson">JSON of the index entry that is not an object</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    [DataRow("[]")]
    [DataRow("\"x\"")]
    [DataRow("7")]
    [DataRow("null")]
    public async Task OciRegistryClientGetImageConfigurationAsyncWhenIndexEntryIsNoObjectSkipsItAsync(string entryJson)
    {
        var indexJson = ImageManifestSamples.BuildKitIndex.Replace("\"manifests\": [", $"\"manifests\": [ {entryJson},", StringComparison.Ordinal);

        Assert.Contains($"[ {entryJson},", indexJson, "The index must carry the entry that is not an object");

        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://ghcr.io/v2/acme/api/manifests/1.0", CreateManifestListResponse("sha256:index", indexJson));
        handler.AddResponse("https://ghcr.io/v2/acme/api/manifests/sha256%3Afbbd521bd989893b6c350877d17e1eb1126b6a1bfb715c28e6945f1c82ae0093",
                            CreateManifestResponse("sha256:fbbd521bd989893b6c350877d17e1eb1126b6a1bfb715c28e6945f1c82ae0093",
                                                   """{ "schemaVersion": 2, "config": { "digest": "sha256:313029fcb3acece69f9f3294eb1344c8e1ade8ab93d3b42b03e368994da1b587" } }"""));
        handler.AddJsonResponse("https://ghcr.io/v2/acme/api/blobs/sha256%3A313029fcb3acece69f9f3294eb1344c8e1ade8ab93d3b42b03e368994da1b587",
                                """{ "architecture": "amd64", "os": "linux", "config": { "Labels": { "io.hass.type": "core" } } }""");

        var logger = new TestLogger<OciRegistryClient>();
        var client = new OciRegistryClient(httpClient, logger);

        var result = await client.GetImageConfigurationAsync(CreateGhcrReference(), TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded, result.Status, $"An entry {entryJson} that is not an object must not fail the lookup");
        Assert.IsNotNull(result.Data, "The lookup must return the configuration");
        Assert.AreEqual("amd64", result.Data.Architecture, "The configuration must be the one of the chosen linux/amd64 entry");
        Assert.AreEqual("core", result.Data.Labels["io.hass.type"], "The labels must come from the chosen entry");
        Assert.DoesNotContain(entry => entry.LogLevel == LogLevel.Warning, logger.Entries, "A skipped entry must not be logged as a failure");
    }

    /// <summary>
    /// Verify a version line minimum skips lower line names of its family so a newer line behind them is still read
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task OciRegistryClientGetTagsAsyncVersionLineMinimumReadsNewerLineBeyondLowerNamesAsync()
    {
        var lowerNames = Enumerable.Range(0, 300)
                                   .Select(index => $"10.{index}-trixie")
                                   .ToList();
        var listedNames = lowerNames.Concat(["19.0-trixie", "19.1-trixie"])
                                    .ToList();
        var tagListJson = $$"""{ "name": "library/postgres", "tags": [ {{string.Join(", ", listedNames.Select(name => $"\"{name}\""))}} ] }""";
        var manifestRequests = new List<string>();
        using var handler = new DelegateHttpMessageHandler(request =>
                                                           {
                                                               var path = request.RequestUri!.AbsolutePath;

                                                               if (path.EndsWith("/tags/list", StringComparison.Ordinal))
                                                               {
                                                                   return CreateTagListResponse(tagListJson, null);
                                                               }

                                                               var tag = path[(path.LastIndexOf('/') + 1)..];

                                                               manifestRequests.Add(tag);

                                                               return CreateManifestResponse($"sha256:{tag}", """{ "schemaVersion": 2, "config": { "digest": "sha256:config" } }""");
                                                           });
        using var httpClient = new HttpClient(handler);

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());
        var result = await client.GetTagsAsync("registry.example.com",
                                               "library/postgres",
                                               queryOptions: new RegistryTagQueryOptions
                                                             {
                                                                 CurrentTag = "19.0-trixie",
                                                                 MinimumVersionTag = "19.0-trixie",
                                                             },
                                               cancellationToken: CancellationToken.None)
                                 .ConfigureAwait(false);

        Assert.AreEqual(ExternalOperationStatus.Succeeded,
                        result.Status,
                        "The bounded listing must succeed");
        Assert.IsNotNull(result.Data, "The bounded listing must return tag data");
        Assert.AreSequenceEqual(["19.0-trixie", "19.1-trixie"],
                                [.. result.Data.Select(entity => entity.Tag)],
                                "The newer line behind 300 lower names must be read and the lower lines must not be kept");
        Assert.DoesNotContain(tag => tag.StartsWith("10.", StringComparison.Ordinal),
                              manifestRequests,
                              "No manifest of a lower version line of the family may be requested");
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Media types of a manifest or an index that the tag lookup reads, each with the bodies that are not a JSON object
    /// </summary>
    /// <returns>Rows of media type and body</returns>
    public static IEnumerable<object[]> GetNoObjectManifestAnswers()
    {
        string[] mediaTypes = [
                                  "application/vnd.oci.image.manifest.v1+json",
                                  "application/vnd.docker.distribution.manifest.v2+json",
                                  "application/vnd.oci.image.index.v1+json",
                                  "application/vnd.docker.distribution.manifest.list.v2+json",
                              ];
        string[] bodies = ["[]", "\"x\"", "7", "null"];

        foreach (var mediaType in mediaTypes)
        {
            foreach (var body in bodies)
            {
                yield return [mediaType, body];
            }
        }
    }

    /// <summary>
    /// Create a manifest response of a given media type with a digest header
    /// </summary>
    /// <param name="digest">Manifest digest</param>
    /// <param name="jsonContent">Manifest JSON</param>
    /// <param name="mediaType">Media type of the content</param>
    /// <returns>Manifest response</returns>
    private static HttpResponseMessage CreateTypedManifestResponse(string digest, string jsonContent, string mediaType)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
                       {
                           Content = new StringContent(jsonContent,
                                                       Encoding.UTF8,
                                                       mediaType),
                       };

        response.Headers.TryAddWithoutValidation("Docker-Content-Digest", digest);

        return response;
    }

    /// <summary>
    /// Assert the one warning 2100 carries the refusal of an answer whose root is not a JSON object: a JSON exception with the fixed message and no inner exception
    /// </summary>
    /// <param name="logger">Captured logger</param>
    private static void AssertNotAnObjectRefusal(TestLogger<OciRegistryClient> logger)
    {
        var exception = AssertSingleFailureWarning(logger).Exception;

        Assert.IsInstanceOfType<JsonException>(exception, "The warning must carry the refusal of an answer that is not a JSON object");
        Assert.AreEqual("The remote response is not a JSON object", exception.Message, "The refusal must carry the fixed message");
        Assert.IsNull(exception.InnerException, "The refusal must carry no inner exception");
    }

    /// <summary>
    /// Assert a lookup was refused for a registry that is not a host with an optional port: not found with the fixed message, no request and no log entry
    /// </summary>
    /// <param name="status">Result status</param>
    /// <param name="message">Result message</param>
    /// <param name="handler">Handler that observed the requests</param>
    /// <param name="logger">Logger that captured the entries</param>
    private static void AssertInvalidRegistryRefusal(ExternalOperationStatus status,
                                                     string? message,
                                                     SequenceHttpMessageHandler handler,
                                                     TestLogger<OciRegistryClient> logger)
    {
        Assert.AreEqual(ExternalOperationStatus.NotFound, status, "A registry that is not a host must be answered as not found");
        Assert.AreEqual(RegistryReferenceValidator.InvalidRegistryMessage, message, "The message must be the fixed invalid-registry text");
        Assert.IsEmpty(handler.Requests, "No request may be sent for a registry that is not a host");
        Assert.IsEmpty(logger.Entries, "Nothing may be logged for a registry that is not a host");
    }

    /// <summary>
    /// Assert a lookup was refused for a dot segment: not found with the fixed message, no request and no log entry
    /// </summary>
    /// <param name="status">Result status</param>
    /// <param name="message">Result message</param>
    /// <param name="handler">Handler that observed the requests</param>
    /// <param name="logger">Logger that captured the entries</param>
    private static void AssertDotSegmentRefusal(ExternalOperationStatus status,
                                                string? message,
                                                SequenceHttpMessageHandler handler,
                                                TestLogger<OciRegistryClient> logger)
    {
        Assert.AreEqual(ExternalOperationStatus.NotFound, status, "A path with a dot segment must be answered as not found");
        Assert.AreEqual(RegistryReferenceValidator.DotSegmentMessage, message, "The message must be the fixed dot-segment text");
        Assert.IsEmpty(handler.Requests, "No request may be sent for a path with a dot segment");
        Assert.IsEmpty(logger.Entries, "Nothing may be logged for a path with a dot segment");
    }

    /// <summary>
    /// Look up the tag <c>latest</c> of a registry whose manifest answer carries the given digest header
    /// </summary>
    /// <param name="digestHeader">Value of the Docker-Content-Digest header</param>
    /// <returns>Lookup result</returns>
    private static async Task<ExternalOperationResult<DockerHubTagData>> LookUpTagWithDigestHeaderAsync(string digestHeader)
    {
        using var handler = new SequenceHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        handler.AddResponse("https://mcr.microsoft.com/v2/mssql/server/manifests/latest",
                            CreateManifestResponse(digestHeader, """{ "schemaVersion": 2, "config": { "digest": "sha256:config" } }"""));

        var client = new OciRegistryClient(httpClient, new TestLogger<OciRegistryClient>());

        return await client.GetTagAsync(new ImageReference
                                        {
                                            Registry = "mcr.microsoft.com",
                                            Repository = "mssql/server",
                                            Tag = "latest",
                                        },
                                        "linux",
                                        "arm64",
                                        CancellationToken.None)
                           .ConfigureAwait(false);
    }

    /// <summary>
    /// Create the response of a registry request: the tag list page the request asks for, a manifest, or not found
    /// </summary>
    /// <param name="request">Request</param>
    /// <param name="lastPage">Number of the last tag list page</param>
    /// <param name="onTagListRequest">Action run for every tag list request</param>
    /// <returns>Response</returns>
    private static HttpResponseMessage CreateTagListingResponse(HttpRequestMessage request, int lastPage, Action onTagListRequest)
    {
        var uri = request.RequestUri!;

        if (uri.AbsolutePath.Contains("/manifests/", StringComparison.Ordinal))
        {
            return CreateManifestResponse("sha256:manifest", """{ "schemaVersion": 2, "config": { "digest": "sha256:config" } }""");
        }

        if (uri.AbsolutePath.EndsWith("/tags/list", StringComparison.Ordinal) == false)
        {
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        onTagListRequest();

        var lastEntry = uri.Query.TrimStart('?')
                                 .Split('&')
                                 .FirstOrDefault(entry => entry.StartsWith("last=p", StringComparison.Ordinal));
        var page = lastEntry is null
                       ? 1
                       : int.Parse(lastEntry["last=p".Length..], System.Globalization.CultureInfo.InvariantCulture);
        var linkHeader = page >= lastPage
                             ? null
                             : $"</v2/mssql/server/tags/list?last=p{page + 1}&n=100>; rel=\"next\"";

        // The endless fixture ends far beyond the cap, so a missing cap cannot loop forever; its tags are below the minimum version tag and skipped, those of the completed fixture are inspected
        var tag = lastPage > PaginationLinkGuard.MaxListingPages
                      ? $"1.0.{page}"
                      : $"2.0.{page}";

        return CreateTagListResponse($$"""{ "name": "mssql/server", "tags": [ "{{tag}}" ] }""", linkHeader);
    }

    /// <summary>
    /// Create a tag list response with an optional Link header
    /// </summary>
    /// <param name="jsonContent">Tag list JSON</param>
    /// <param name="linkHeader">Link header value or null</param>
    /// <returns>Tag list response</returns>
    private static HttpResponseMessage CreateTagListResponse(string jsonContent, string? linkHeader)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
                       {
                           Content = new StringContent(jsonContent,
                                                       Encoding.UTF8,
                                                       "application/json"),
                       };

        if (linkHeader is not null)
        {
            response.Headers.TryAddWithoutValidation("Link", linkHeader);
        }

        return response;
    }

    /// <summary>
    /// Create an unauthorized response with a bearer challenge
    /// </summary>
    /// <param name="realm">Token realm</param>
    /// <param name="service">Registry service</param>
    /// <param name="scope">Repository scope</param>
    /// <returns>Unauthorized response</returns>
    private static HttpResponseMessage CreateUnauthorizedResponse(string realm, string service, string scope)
    {
        var response = new HttpResponseMessage(HttpStatusCode.Unauthorized);

        response.Headers.WwwAuthenticate.Add(new AuthenticationHeaderValue("Bearer",
                                                                           $"realm=\"{realm}\",service=\"{service}\",scope=\"{scope}\""));

        return response;
    }

    /// <summary>
    /// Create a manifest response with a digest header
    /// </summary>
    /// <param name="digest">Manifest digest</param>
    /// <param name="jsonContent">Manifest JSON</param>
    /// <returns>Manifest response</returns>
    private static HttpResponseMessage CreateManifestResponse(string digest, string jsonContent)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
                       {
                           Content = new StringContent(jsonContent,
                                                       Encoding.UTF8,
                                                       "application/vnd.oci.image.manifest.v1+json"),
                       };

        response.Headers.TryAddWithoutValidation("Docker-Content-Digest", digest);

        return response;
    }

    /// <summary>
    /// Create a manifest-list response with a digest header
    /// </summary>
    /// <param name="digest">Manifest-list digest</param>
    /// <param name="jsonContent">Manifest-list JSON</param>
    /// <returns>Manifest-list response</returns>
    private static HttpResponseMessage CreateManifestListResponse(string digest, string jsonContent)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
                       {
                           Content = new StringContent(jsonContent,
                                                       Encoding.UTF8,
                                                       "application/vnd.oci.image.index.v1+json"),
                       };

        response.Headers.TryAddWithoutValidation("Docker-Content-Digest", digest);

        return response;
    }

    /// <summary>
    /// Create a Bad Request response with an oversized body
    /// </summary>
    /// <param name="reasonPhrase">Reason phrase, null for the default one</param>
    /// <returns>Response</returns>
    private static HttpResponseMessage CreateLongErrorResponse(string? reasonPhrase)
    {
        return new HttpResponseMessage(HttpStatusCode.BadRequest)
               {
                   ReasonPhrase = reasonPhrase,
                   Content = new StringContent(new string('x', OversizedRemoteText.BodyLength)),
               };
    }

    /// <summary>
    /// Assert a call answered an unreadable body as failed with the fixed text and logged one warning 2100 with its exception
    /// </summary>
    /// <typeparam name="T">Result data type</typeparam>
    /// <param name="result">Result of the call</param>
    /// <param name="expectedMessage">Expected failure message</param>
    /// <param name="targetName">Target the warning names</param>
    /// <param name="logger">Captured logger</param>
    private static void AssertInvalidResponse<T>(ExternalOperationResult<T> result,
                                                 string expectedMessage,
                                                 string targetName,
                                                 TestLogger<OciRegistryClient> logger)
    {
        Assert.AreEqual(ExternalOperationStatus.Failed, result.Status, "An unreadable body must be answered as failed");
        Assert.AreEqual(expectedMessage, result.Message, "An unreadable body must be reported as an invalid response");

        var warning = Assert.ContainsSingle(entry => entry.EventId.Id == 2100 && entry.LogLevel == LogLevel.Warning,
                                            logger.Entries,
                                            "An unreadable body must be logged once as warning 2100");

        Assert.IsNotNull(warning.Exception, "The warning must carry the exception");
        Assert.StartsWith("Registry ", warning.Message, "The warning must name the registry");
        Assert.EndsWith($" request for {targetName} failed", warning.Message, "The warning must name the target of the call");
    }

    /// <summary>
    /// Create the reference of an image on the GitHub registry
    /// </summary>
    /// <returns>Image reference</returns>
    private static ImageReference CreateGhcrReference()
    {
        return new ImageReference
               {
                   Registry = "ghcr.io",
                   Repository = "acme/api",
                   Tag = "1.0",
               };
    }

    /// <summary>
    /// Create the reference of the ASP.NET image on the Microsoft registry
    /// </summary>
    /// <returns>Image reference</returns>
    private static ImageReference CreateAspNetReference()
    {
        return new ImageReference
               {
                   Registry = "mcr.microsoft.com",
                   Repository = "dotnet/aspnet",
                   Tag = "8.0",
               };
    }

    /// <summary>
    /// Create the reference of the SQL Server image on the Microsoft registry
    /// </summary>
    /// <returns>Image reference</returns>
    private static ImageReference CreateSqlServerReference()
    {
        return new ImageReference
               {
                   Registry = "mcr.microsoft.com",
                   Repository = "mssql/server",
                   Tag = "latest",
               };
    }

    /// <summary>
    /// Run one OCI call by name against the SQL Server image of the Microsoft registry
    /// </summary>
    /// <param name="client">Client under test</param>
    /// <param name="operation">Name of the call: Tag, Tags or Configuration</param>
    /// <param name="cancellationToken">Cancellation token of the caller</param>
    /// <returns>Status and message of the result</returns>
    private static async Task<(ExternalOperationStatus Status, string Message)> RunCallAsync(OciRegistryClient client,
                                                                                             string operation,
                                                                                             CancellationToken cancellationToken)
    {
        var imageReference = CreateSqlServerReference();

        switch (operation)
        {
            case "Tag":
                {
                    var result = await client.GetTagAsync(imageReference, "linux", "amd64", cancellationToken).ConfigureAwait(false);

                    return (result.Status, result.Message ?? string.Empty);
                }

            case "Tags":
                {
                    var result = await client.GetTagsAsync(imageReference.Registry, imageReference.Repository, cancellationToken: cancellationToken).ConfigureAwait(false);

                    return (result.Status, result.Message ?? string.Empty);
                }

            default:
                {
                    var result = await client.GetImageConfigurationAsync(imageReference, cancellationToken).ConfigureAwait(false);

                    return (result.Status, result.Message ?? string.Empty);
                }
        }
    }

    /// <summary>
    /// Create an HTTP client with the request timeout of the options
    /// </summary>
    /// <param name="handler">Handler that answers the requests</param>
    /// <returns>HTTP client</returns>
    private static HttpClient CreateRegistryHttpClient(HttpMessageHandler handler)
    {
        return new HttpClient(handler)
               {
                   Timeout = TimeSpan.FromSeconds(30),
               };
    }

    /// <summary>
    /// Cancel the caller's token and raise the cancellation the way a cancelled request does
    /// </summary>
    /// <param name="callerCancellation">Cancellation source of the caller</param>
    /// <returns>Never returns</returns>
    private static HttpResponseMessage CancelCaller(CancellationTokenSource callerCancellation)
    {
        callerCancellation.Cancel();

        throw new OperationCanceledException(callerCancellation.Token);
    }

    /// <summary>
    /// Create a response whose body fails with an I/O error as soon as it is read
    /// </summary>
    /// <returns>Response</returns>
    private static HttpResponseMessage CreateFailingBodyResponse()
    {
        var body = new Pipe();

        body.Writer.Complete(new IOException("Connection reset by peer"));

        return new HttpResponseMessage(HttpStatusCode.OK)
               {
                   Content = new StreamContent(body.Reader.AsStream()),
               };
    }

    /// <summary>
    /// Create the answer function of a registry whose tag listing is the given body and whose tags all have a manifest and a configuration
    /// </summary>
    /// <param name="tagListJson">Body of the tag listing</param>
    /// <returns>Answer function</returns>
    private static Func<HttpRequestMessage, HttpResponseMessage> CreateTagInspectionResponse(string tagListJson)
    {
        return request =>
               {
                   var path = request.RequestUri!.AbsolutePath;

                   if (path.EndsWith("/tags/list", StringComparison.Ordinal))
                   {
                       return new HttpResponseMessage(HttpStatusCode.OK)
                              {
                                  Content = new StringContent(tagListJson, Encoding.UTF8, "application/json"),
                              };
                   }

                   if (path.Contains("/manifests/", StringComparison.Ordinal))
                   {
                       return CreateManifestResponse("sha256:tag", """{ "schemaVersion": 2, "config": { "digest": "sha256:tag-config" } }""");
                   }

                   return new HttpResponseMessage(HttpStatusCode.OK)
                          {
                              Content = new StringContent("""{ "created": "2025-01-01T00:00:00Z", "os": "linux", "architecture": "amd64" }""", Encoding.UTF8, "application/json"),
                          };
               };
    }

    /// <summary>
    /// Assert exactly one warning 2100 was logged and return it
    /// </summary>
    /// <param name="logger">Captured logger</param>
    /// <returns>Logged warning</returns>
    private static TestLogEntry AssertSingleFailureWarning(TestLogger<OciRegistryClient> logger)
    {
        return Assert.ContainsSingle(entry => entry.EventId.Id == 2100 && entry.LogLevel == LogLevel.Warning,
                                     logger.Entries,
                                     "A failed call must be logged once as warning 2100");
    }

    #endregion // Static methods
}