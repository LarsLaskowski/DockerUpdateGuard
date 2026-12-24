using System.Net;

using DockerUpdateGuard.Docker;
using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="DockerEngineConnection"/>
/// </summary>
[TestClass]
public class DockerEngineConnectionTests
{
    #region Properties

    /// <summary>
    /// Test context
    /// </summary>
    public TestContext TestContext { get; set; } = null!;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Verify a refused default version is replaced by the version the engine's range selects
    /// </summary>
    /// <param name="apiVersionJson">Raw JSON of the newest version of the engine</param>
    /// <param name="minimumJson">Raw JSON of the minimum version of the engine, or an empty text for an absent member</param>
    /// <param name="expectedVersion">Version the request must be repeated under</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("\"1.57\"", "\"1.44\"", "1.44")]
    [DataRow("\"1.57\"", "\"1.57\"", "1.57")]
    [DataRow("\"1.40\"", "\"1.12\"", "1.40")]
    [DataRow("\"1.24\"", "", "1.24")]
    [DataRow("\"1.40\"", "\"x\"", "1.40")]
    [DataRow("\"1.40\"", "7", "1.40")]
    [DataRow("\"1.44\"", "\"1.50\"", "1.44")]
    public async Task DockerEngineConnectionGetAsyncWhenDefaultVersionIsRefusedUsesExpectedVersionAsync(string apiVersionJson, string minimumJson, string expectedVersion)
    {
        var paths = new List<string>();
        var versionBody = DockerEngineVersionAnswers.CreateVersionBody(apiVersionJson, minimumJson);
        using var httpClient = CreateRefusingClient(paths, HttpStatusCode.OK, versionBody);
        var connection = new DockerEngineConnection(httpClient);

        using var response = await connection.GetAsync("info", TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "The repeated request's answer must be the operation's answer");
        Assert.AreSequenceEqual(["/v1.41/info", "/version", $"/v{expectedVersion}/info"],
                                [.. paths],
                                $"The refused request must be repeated once under {expectedVersion}");
    }

    /// <summary>
    /// Verify the refusal stands when the default version lies within the engine's range
    /// </summary>
    /// <param name="apiVersionJson">Raw JSON of the newest version of the engine</param>
    /// <param name="minimumJson">Raw JSON of the minimum version of the engine, or an empty text for an absent member</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("\"1.57\"", "\"1.40\"")]
    [DataRow("\"1.57\"", "")]
    [DataRow("\"1.100\"", "\"1.9\"")]
    public async Task DockerEngineConnectionGetAsyncWhenDefaultVersionIsInRangeReturnsRefusalAsync(string apiVersionJson, string minimumJson)
    {
        var versionBody = DockerEngineVersionAnswers.CreateVersionBody(apiVersionJson, minimumJson);

        await AssertRefusalStandsAsync(HttpStatusCode.OK, versionBody).ConfigureAwait(false);
    }

    /// <summary>
    /// Verify the refusal stands when the version answer is no success, no JSON object or names no readable newest version
    /// </summary>
    /// <param name="statusCode">Status of the version answer</param>
    /// <param name="versionBody">Body of the version answer, or an empty text for a readable body naming the range 1.44 to 1.57</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow(HttpStatusCode.Forbidden, "")]
    [DataRow(HttpStatusCode.NotFound, "")]
    [DataRow(HttpStatusCode.InternalServerError, "")]
    [DataRow(HttpStatusCode.OK, "{ \"ApiVersion\": ")]
    [DataRow(HttpStatusCode.OK, "[]")]
    [DataRow(HttpStatusCode.OK, "{}")]
    [DataRow(HttpStatusCode.OK, "{ \"ApiVersion\": 1.57, \"MinAPIVersion\": \"1.44\" }")]
    [DataRow(HttpStatusCode.OK, "{ \"ApiVersion\": null, \"MinAPIVersion\": \"1.44\" }")]
    [DataRow(HttpStatusCode.OK, "{ \"ApiVersion\": \"\", \"MinAPIVersion\": \"1.44\" }")]
    [DataRow(HttpStatusCode.OK, "{ \"ApiVersion\": \"1\", \"MinAPIVersion\": \"1.44\" }")]
    [DataRow(HttpStatusCode.OK, "{ \"ApiVersion\": \"1.44.1\", \"MinAPIVersion\": \"1.44\" }")]
    [DataRow(HttpStatusCode.OK, "{ \"ApiVersion\": \"v1.44\", \"MinAPIVersion\": \"1.44\" }")]
    [DataRow(HttpStatusCode.OK, "{ \"ApiVersion\": \"1.-44\", \"MinAPIVersion\": \"1.44\" }")]
    [DataRow(HttpStatusCode.OK, "{ \"ApiVersion\": \"1.44/../x\", \"MinAPIVersion\": \"1.44\" }")]
    [DataRow(HttpStatusCode.OK, "{ \"ApiVersion\": \"1.99999999999\", \"MinAPIVersion\": \"1.44\" }")]
    public async Task DockerEngineConnectionGetAsyncWhenVersionAnswerIsUnusableReturnsRefusalAsync(HttpStatusCode statusCode, string versionBody)
    {
        var body = versionBody.Length == 0 ? DockerEngineVersionAnswers.Sample : versionBody;

        await AssertRefusalStandsAsync(statusCode, body).ConfigureAwait(false);
    }

    /// <summary>
    /// Verify only a refused first request reads the engine's version, so a refused later request is returned as it is
    /// </summary>
    /// <param name="firstStatus">Status of the first request</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow(HttpStatusCode.OK)]
    [DataRow(HttpStatusCode.NotFound)]
    [DataRow(HttpStatusCode.InternalServerError)]
    public async Task DockerEngineConnectionGetAsyncWhenFirstAnswerIsNoBadRequestSendsNoVersionRequestAsync(HttpStatusCode firstStatus)
    {
        var paths = new List<string>();
        using var httpClient = DockerEngineVersionAnswers.CreateRecordingClient(paths,
                                                                                (path, _) => Task.FromResult(DockerEngineVersionAnswers.CreateResponse(path == "/v1.41/first" ? firstStatus : HttpStatusCode.BadRequest,
                                                                                                                                                       DockerEngineVersionAnswers.Refusal)));
        var connection = new DockerEngineConnection(httpClient);

        using var firstResponse = await connection.GetAsync("first", TestContext.CancellationToken).ConfigureAwait(false);
        using var secondResponse = await connection.GetAsync("second", TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(firstStatus, firstResponse.StatusCode, "The first answer must be returned as it is");
        Assert.AreEqual(HttpStatusCode.BadRequest, secondResponse.StatusCode, "A refused later request must be returned as it is");
        Assert.AreSequenceEqual(["/v1.41/first", "/v1.41/second"],
                                [.. paths],
                                "The settled version must be kept and the engine's version must not be read");
    }

    /// <summary>
    /// Create an HTTP client of an engine that refuses the default version and answers every other version
    /// </summary>
    /// <param name="paths">Receives the path and query of every request</param>
    /// <param name="versionStatus">Status of the version answer</param>
    /// <param name="versionBody">Body of the version answer</param>
    /// <returns>HTTP client</returns>
    private static HttpClient CreateRefusingClient(List<string> paths, HttpStatusCode versionStatus, string versionBody)
    {
        return DockerEngineVersionAnswers.CreateRecordingClient(paths,
                                                                (path, _) =>
                                                                {
                                                                    var response = path switch
                                                                                   {
                                                                                       "/version" => DockerEngineVersionAnswers.CreateResponse(versionStatus, versionBody),
                                                                                       "/v1.41/info" => DockerEngineVersionAnswers.CreateResponse(HttpStatusCode.BadRequest, DockerEngineVersionAnswers.Refusal),
                                                                                       _ => DockerEngineVersionAnswers.CreateResponse(HttpStatusCode.OK, "{}"),
                                                                                   };

                                                                    return Task.FromResult(response);
                                                                });
    }

    /// <summary>
    /// Assert the refusal is returned with its readable body and the request is not repeated
    /// </summary>
    /// <param name="versionStatus">Status of the version answer</param>
    /// <param name="versionBody">Body of the version answer</param>
    /// <returns>Task</returns>
    private async Task AssertRefusalStandsAsync(HttpStatusCode versionStatus, string versionBody)
    {
        var paths = new List<string>();
        using var httpClient = CreateRefusingClient(paths, versionStatus, versionBody);
        var connection = new DockerEngineConnection(httpClient);

        using var response = await connection.GetAsync("info", TestContext.CancellationToken).ConfigureAwait(false);

        var body = await response.Content.ReadAsStringAsync(TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, "The refusal must be the operation's answer");
        Assert.AreEqual(DockerEngineVersionAnswers.Refusal, body, "The refusal's body must still be readable");
        Assert.AreSequenceEqual(["/v1.41/info", "/version"], [.. paths], "The refused request must not be repeated");
    }

    #endregion // Methods
}