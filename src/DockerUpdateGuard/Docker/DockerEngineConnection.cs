namespace DockerUpdateGuard.Docker;

/// <summary>
/// Sends the Docker Engine requests of one operation under an API version the engine supports
/// </summary>
internal sealed class DockerEngineConnection
{
    #region Fields

#pragma warning disable S4487 // Skeleton: removed with the implementation
    /// <summary>
    /// HTTP client of the Docker instance, not owned by this connection
    /// </summary>
    private readonly HttpClient _httpClient;
#pragma warning restore S4487

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="httpClient">HTTP client of the Docker instance</param>
    public DockerEngineConnection(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    #endregion // Constructors

    #region Methods

#pragma warning disable CA1822, S2325 // Skeleton: removed with the implementation
    /// <summary>
    /// Send a GET request under the API version of the operation, negotiating it when the engine refuses the first request
    /// </summary>
    /// <param name="path">Request path without the version prefix</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Engine response</returns>
    public Task<HttpResponseMessage> GetAsync(string path, CancellationToken cancellationToken)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }
#pragma warning restore CA1822, S2325

    #endregion // Methods
}