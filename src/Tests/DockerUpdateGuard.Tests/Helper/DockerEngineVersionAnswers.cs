using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Docker Engine answers of the API version negotiation and an HTTP client that records the requested paths
/// </summary>
internal static class DockerEngineVersionAnswers
{
    #region Constants

    /// <summary>
    /// Answer of <c>/version</c> of Docker Engine 29.10.2 with a minimum of 1.44 (kernel version replaced)
    /// </summary>
    public const string Sample = """
                                 {"Platform":{"Name":"Docker Engine - Community"},"Version":"29.10.2","ApiVersion":"1.57","MinAPIVersion":"1.44","Os":"linux","Arch":"amd64","Components":[{"Name":"Engine","Version":"29.10.2","Details":{"ApiVersion":"1.57","Arch":"amd64","BuildTime":"2026-12-10T20:26:36.000000000+00:00","Experimental":"false","GitCommit":"d47b472","GoVersion":"go1.27.5","KernelVersion":"5.15.0-generic","MinAPIVersion":"1.44","Module":"github.com/moby/moby/v2","ModuleVersion":"v2.0.0-beta.31+d47b47223495","Os":"linux"}},{"Name":"containerd","Version":"v2.4.3","Details":{"GitCommit":"4c315d1b6e22360ebab31214e9e4302f503988df"}},{"Name":"runc","Version":"1.5.3","Details":{"GitCommit":"v1.5.3-0-g46365c62"}},{"Name":"docker-init","Version":"0.19.0","Details":{"GitCommit":"de40ad0"}}],"GitCommit":"d47b472","GoVersion":"go1.27.5","KernelVersion":"5.15.0-generic","BuildTime":"2026-12-10T20:26:36.000000000+00:00"}
                                 """;

    /// <summary>
    /// Body of the refusal of an API version
    /// </summary>
    public const string Refusal = """{"message":"client version 1.41 is too old. Minimum supported API version is 1.44"}""";

    #endregion // Constants

    #region Static methods

    /// <summary>
    /// Derive a <c>/version</c> body from the sample with other version members
    /// </summary>
    /// <param name="apiVersionJson">Raw JSON of <c>ApiVersion</c></param>
    /// <param name="minimumJson">Raw JSON of <c>MinAPIVersion</c>, or an empty text to remove the member</param>
    /// <returns>Body</returns>
    public static string CreateVersionBody(string apiVersionJson, string minimumJson)
    {
        var version = JsonNode.Parse(Sample)!.AsObject();

        version["ApiVersion"] = JsonNode.Parse(apiVersionJson);

        if (minimumJson.Length == 0)
        {
            version.Remove("MinAPIVersion");
        }
        else
        {
            version["MinAPIVersion"] = JsonNode.Parse(minimumJson);
        }

        return version.ToJsonString();
    }

    /// <summary>
    /// Create a JSON response
    /// </summary>
    /// <param name="statusCode">Status code</param>
    /// <param name="body">Body</param>
    /// <returns>Response</returns>
    public static HttpResponseMessage CreateResponse(HttpStatusCode statusCode, string body)
    {
        return new HttpResponseMessage(statusCode)
               {
                   Content = new StringContent(body, Encoding.UTF8, "application/json"),
               };
    }

    /// <summary>
    /// Create an HTTP client whose requests are recorded and answered by a delegate
    /// </summary>
    /// <param name="paths">Receives the path and query of every request</param>
    /// <param name="answer">Answer of a path and query</param>
    /// <returns>HTTP client</returns>
    public static HttpClient CreateRecordingClient(List<string> paths, Func<string, CancellationToken, Task<HttpResponseMessage>> answer)
    {
        var handler = new DelegateHttpMessageHandler((request, cancellationToken) =>
                                                     {
                                                         var path = request.RequestUri!.PathAndQuery;

                                                         paths.Add(path);

                                                         return answer(path, cancellationToken);
                                                     });

        return new HttpClient(handler)
               {
                   BaseAddress = new Uri("https://docker.example.test/"),
               };
    }

    #endregion // Static methods
}