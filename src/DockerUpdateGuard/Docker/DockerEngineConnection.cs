using System.Globalization;
using System.Net;
using System.Text.Json;

using DockerUpdateGuard.Infrastructure;

namespace DockerUpdateGuard.Docker;

/// <summary>
/// Sends the Docker Engine requests of one operation under an API version the engine supports
/// </summary>
internal sealed class DockerEngineConnection
{
    #region Fields

    /// <summary>
    /// API version every operation starts with
    /// </summary>
    private static readonly Version _defaultVersion = new(1, 41);

    /// <summary>
    /// Oldest API version the client supports
    /// </summary>
    private static readonly Version _oldestSupportedVersion = new(1, 24);

    /// <summary>
    /// Newest API version the client supports
    /// </summary>
    private static readonly Version _newestSupportedVersion = new(1, 57);

    /// <summary>
    /// HTTP client of the Docker instance, not owned by this connection
    /// </summary>
    private readonly HttpClient _httpClient;

    /// <summary>
    /// API version of the operation, null until the first request is answered
    /// </summary>
    private Version? _version;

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

    #region Static methods

    /// <summary>
    /// Select the version closest to the default that both sides support
    /// </summary>
    /// <param name="newest">Newest version of the engine</param>
    /// <param name="minimum">Minimum version of the engine, or null when it names none</param>
    /// <returns>Selected version</returns>
    private static Version SelectVersion(Version newest, Version? minimum)
    {
        if (newest < _oldestSupportedVersion)
        {
            throw new ReportableException($"no common API version: the engine's newest is older than {_oldestSupportedVersion}");
        }

        if (minimum is not null
            && minimum > _newestSupportedVersion)
        {
            throw new ReportableException($"no common API version: the engine's oldest is newer than {_newestSupportedVersion}");
        }

        var version = minimum is not null && minimum > _defaultVersion ? minimum : _defaultVersion;

        return newest < version ? newest : version;
    }

    /// <summary>
    /// Read a version of the form major.minor from a string property
    /// </summary>
    /// <param name="element">JSON object</param>
    /// <param name="propertyName">Property name</param>
    /// <returns>Version, or null when the property is missing or not readable</returns>
    private static Version? TryGetVersion(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.String
            && Version.TryParse(property.GetString(), out var version)
            && version.Build == -1)
        {
            return version;
        }

        return null;
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Send a GET request under the API version of the operation, negotiating it when the engine refuses the first request
    /// </summary>
    /// <param name="path">Request path without the version prefix</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Engine response</returns>
    public async Task<HttpResponseMessage> GetAsync(string path, CancellationToken cancellationToken)
    {
        if (_version is not null)
        {
            return await SendAsync(_version, path, cancellationToken).ConfigureAwait(false);
        }

        var response = await SendAsync(_defaultVersion, path, cancellationToken).ConfigureAwait(false);

        if (response.StatusCode != HttpStatusCode.BadRequest)
        {
            _version = _defaultVersion;

            return response;
        }

        var isRefusalReturned = false;

        try
        {
            _version = await ReadVersionAsync(cancellationToken).ConfigureAwait(false) ?? _defaultVersion;
            isRefusalReturned = _version == _defaultVersion;
        }
        finally
        {
            if (isRefusalReturned == false)
            {
                response.Dispose();
            }
        }

        if (isRefusalReturned)
        {
            return response;
        }

        return await SendAsync(_version, path, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Send a GET request under an API version
    /// </summary>
    /// <param name="version">API version</param>
    /// <param name="path">Request path without the version prefix</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Engine response</returns>
    private Task<HttpResponseMessage> SendAsync(Version version, string path, CancellationToken cancellationToken)
    {
        return _httpClient.GetAsync(string.Create(CultureInfo.InvariantCulture, $"v{version.Major}.{version.Minor}/{path}"), cancellationToken);
    }

    /// <summary>
    /// Read the engine's version range and select the version to use
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Selected version, or null when the engine's answer is not usable</returns>
    private async Task<Version?> ReadVersionAsync(CancellationToken cancellationToken)
    {
        using var response = await _httpClient.GetAsync("version", cancellationToken).ConfigureAwait(false);

        if (response.IsSuccessStatusCode == false)
        {
            return null;
        }

        var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);

        await using (responseStream.ConfigureAwait(false))
        {
            try
            {
                using var jsonDocument = await RemoteJsonDocument.ParseObjectAsync(responseStream, cancellationToken).ConfigureAwait(false);
                var newest = TryGetVersion(jsonDocument.RootElement, "ApiVersion");

                return newest is null
                           ? null
                           : SelectVersion(newest, TryGetVersion(jsonDocument.RootElement, "MinAPIVersion"));
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }

    #endregion // Methods
}