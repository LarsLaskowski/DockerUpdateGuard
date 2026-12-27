using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.WebUtilities;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// OpenID Connect provider: the HTTP endpoints the application calls, and the pages the browser visits
/// </summary>
internal sealed class OpenIdProviderStub : HttpMessageHandler
{
    #region Constants

    /// <summary>
    /// Client id registered at the provider
    /// </summary>
    public const string ClientId = "dug-client";

    /// <summary>
    /// Client secret registered at the provider
    /// </summary>
    public const string ClientSecret = "client-secret-5b1f0c9d7e";

    /// <summary>
    /// Id of the signing key
    /// </summary>
    private const string KeyId = "stub-key";

    /// <summary>
    /// Claim with the immutable id of the user
    /// </summary>
    private const string SubjectClaim = "sub";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Signing key, generated per run
    /// </summary>
    private readonly RSA _key = RSA.Create(2048);

    /// <summary>
    /// Codes that are not redeemed yet
    /// </summary>
    private readonly ConcurrentDictionary<string, IssuedCode> _codes = new();

    /// <summary>
    /// Addresses the application requested
    /// </summary>
    private readonly ConcurrentQueue<Uri> _requestedAddresses = new();

    /// <summary>
    /// Codes and tokens issued so far
    /// </summary>
    private readonly ConcurrentQueue<string> _issuedSecrets = new();

    /// <summary>
    /// Signal that a request gets no answer
    /// </summary>
    private readonly TaskCompletionSource _stalled = new(TaskCreationOptions.RunContinuationsAsynchronously);

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor of a provider that uses HTTPS
    /// </summary>
    public OpenIdProviderStub()
        : this("https://provider.example/realm")
    {
    }

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="authority">Address of the provider</param>
    public OpenIdProviderStub(string authority)
    {
        Authority = authority;
        JwksUri = $"{authority}/keys";
        EndSessionEndpoint = $"{authority}/logout";
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Address of the provider, which is also the issuer of its tokens
    /// </summary>
    public string Authority { get; }

    /// <summary>
    /// Address of the sign-in page
    /// </summary>
    public string AuthorizationEndpoint => $"{Authority}/authorize";

    /// <summary>
    /// Address of the signing keys
    /// </summary>
    public string JwksUri { get; set; }

    /// <summary>
    /// Address of the end-session page, or null when the provider has none
    /// </summary>
    public string? EndSessionEndpoint { get; set; }

    /// <summary>
    /// How requests of the application are treated
    /// </summary>
    public ProviderAvailability Availability { get; set; }

    /// <summary>
    /// What the UserInfo endpoint answers
    /// </summary>
    public UserInfoAnswer UserInfoAnswer { get; set; }

    /// <summary>
    /// Is the client secret of the application rejected?
    /// </summary>
    public bool RejectsClientSecret { get; set; }

    /// <summary>
    /// Claims about the user in the ID token
    /// </summary>
    public Dictionary<string, object> IdTokenClaims { get; set; } = new()
                                                                    {
                                                                        [SubjectClaim] = "alice-id",
                                                                        ["preferred_username"] = "alice",
                                                                    };

    /// <summary>
    /// Claims the UserInfo endpoint adds to the subject
    /// </summary>
    public Dictionary<string, object> UserInfoClaims { get; set; } = [];

    /// <summary>
    /// ID token issued last
    /// </summary>
    public string LastIdToken { get; private set; } = string.Empty;

    /// <summary>
    /// Addresses the application requested so far
    /// </summary>
    public IReadOnlyList<Uri> RequestedAddresses => [.. _requestedAddresses];

    /// <summary>
    /// Codes and tokens issued so far
    /// </summary>
    public IReadOnlyList<string> IssuedSecrets => [.. _issuedSecrets];

    /// <summary>
    /// Completes when the first request gets no answer
    /// </summary>
    public Task Stalled => _stalled.Task;

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Create a JSON answer
    /// </summary>
    /// <param name="statusCode">Status code</param>
    /// <param name="value">Value to serialize</param>
    /// <returns>Answer</returns>
    private static HttpResponseMessage CreateJson(HttpStatusCode statusCode, object value)
    {
        return new HttpResponseMessage(statusCode)
               {
                   Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json"),
               };
    }

    /// <summary>
    /// Create a random value for a code or a token
    /// </summary>
    /// <param name="prefix">Start of the value</param>
    /// <returns>Value</returns>
    private static string CreateSecret(string prefix)
    {
        return $"{prefix}-{Convert.ToHexString(RandomNumberGenerator.GetBytes(16))}";
    }

    /// <summary>
    /// Read the query of an address
    /// </summary>
    /// <param name="address">Address</param>
    /// <returns>Parameters</returns>
    private static Dictionary<string, string> ReadQuery(string address)
    {
        return QueryHelpers.ParseQuery(new Uri(address).Query)
                           .ToDictionary(parameter => parameter.Key, parameter => parameter.Value.ToString());
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Make the user a member of 100 groups, whose names the ID token lists
    /// </summary>
    public void AddManyGroups()
    {
        IdTokenClaims["groups"] = Enumerable.Range(0, 100)
                                            .Select(index => $"department-{index:D3}-administrators")
                                            .ToArray();
    }

    /// <summary>
    /// Sign the user in for an authorization request, as the provider's page does in the browser
    /// </summary>
    /// <param name="authorizationRequest">Address the application redirected the browser to</param>
    /// <returns>Address the browser is sent back to</returns>
    public string Authorize(string authorizationRequest)
    {
        Assert.StartsWith(AuthorizationEndpoint, authorizationRequest, "The browser must have been sent to the provider's sign-in page");

        var request = ReadQuery(authorizationRequest);
        var code = CreateSecret("code");

        _issuedSecrets.Enqueue(code);
        _codes[code] = new IssuedCode
                       {
                           Nonce = request["nonce"],
                           CodeChallenge = request["code_challenge"],
                           RedirectUri = request["redirect_uri"],
                       };

        return QueryHelpers.AddQueryString(request["redirect_uri"],
                                           new Dictionary<string, string?>
                                           {
                                               ["code"] = code,
                                               ["state"] = request["state"],
                                           });
    }

    /// <summary>
    /// Refuse an authorization request, as when the user cancels
    /// </summary>
    /// <param name="authorizationRequest">Address the application redirected the browser to</param>
    /// <returns>Address the browser is sent back to</returns>
    public string Deny(string authorizationRequest)
    {
        Assert.StartsWith(AuthorizationEndpoint, authorizationRequest, "The browser must have been sent to the provider's sign-in page");

        var request = ReadQuery(authorizationRequest);

        return QueryHelpers.AddQueryString(request["redirect_uri"],
                                           new Dictionary<string, string?>
                                           {
                                               ["error"] = "access_denied",
                                               ["error_description"] = "The user cancelled",
                                               ["state"] = request["state"],
                                           });
    }

    /// <summary>
    /// End the provider's session, as its end-session page does in the browser
    /// </summary>
    /// <param name="endSessionRequest">Address the application redirected the browser to</param>
    /// <returns>Address the browser is sent back to</returns>
    public string EndSession(string endSessionRequest)
    {
        Assert.StartsWith($"{EndSessionEndpoint}?", endSessionRequest, "The browser must have been sent to the provider's end-session page");

        var request = ReadQuery(endSessionRequest);

        return QueryHelpers.AddQueryString(request["post_logout_redirect_uri"], "state", request["state"]);
    }

    /// <summary>
    /// Create the metadata document
    /// </summary>
    /// <returns>Entries</returns>
    private Dictionary<string, object> CreateMetadata()
    {
        var metadata = new Dictionary<string, object>
                       {
                           ["issuer"] = Authority,
                           ["authorization_endpoint"] = AuthorizationEndpoint,
                           ["token_endpoint"] = $"{Authority}/token",
                           ["jwks_uri"] = JwksUri,
                           ["response_types_supported"] = new[] { "code" },
                           ["subject_types_supported"] = new[] { "public" },
                           ["id_token_signing_alg_values_supported"] = new[] { "RS256" },
                       };

        if (EndSessionEndpoint is not null)
        {
            metadata["end_session_endpoint"] = EndSessionEndpoint;
        }

        if (UserInfoAnswer != UserInfoAnswer.NoEndpoint)
        {
            metadata["userinfo_endpoint"] = $"{Authority}/userinfo";
        }

        return metadata;
    }

    /// <summary>
    /// Create the document of the signing keys
    /// </summary>
    /// <returns>Answer</returns>
    private HttpResponseMessage CreateKeys()
    {
        var parameters = _key.ExportParameters(false);

        return CreateJson(HttpStatusCode.OK,
                          new
                          {
                              keys = new[]
                                     {
                                         new
                                         {
                                             kty = "RSA",
                                             use = "sig",
                                             alg = "RS256",
                                             kid = KeyId,
                                             n = WebEncoders.Base64UrlEncode(parameters.Modulus!),
                                             e = WebEncoders.Base64UrlEncode(parameters.Exponent!),
                                         }
                                     },
                          });
    }

    /// <summary>
    /// Redeem a code: only once, with the client's secret, the same redirect address and the verifier of the PKCE challenge
    /// </summary>
    /// <param name="request">Request of the application</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Answer</returns>
    private async Task<HttpResponseMessage> RedeemCodeAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken));

        if (RejectsClientSecret || form["client_id"] != ClientId || form["client_secret"] != ClientSecret)
        {
            return CreateJson(HttpStatusCode.Unauthorized,
                              new
                              {
                                  error = "invalid_client"
                              });
        }

        var challenge = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"].ToString())));

        if (form["grant_type"] != "authorization_code"
            || _codes.TryRemove(form["code"].ToString(), out var code) == false
            || code.CodeChallenge != challenge
            || code.RedirectUri != form["redirect_uri"])
        {
            return CreateJson(HttpStatusCode.BadRequest,
                              new
                              {
                                  error = "invalid_grant"
                              });
        }

        var accessToken = CreateSecret("access");
        var refreshToken = CreateSecret("refresh");

        LastIdToken = CreateIdToken(code.Nonce);
        _issuedSecrets.Enqueue(accessToken);
        _issuedSecrets.Enqueue(refreshToken);
        _issuedSecrets.Enqueue(LastIdToken);

        return CreateJson(HttpStatusCode.OK,
                          new
                          {
                              token_type = "Bearer",
                              expires_in = 300,
                              access_token = accessToken,
                              refresh_token = refreshToken,
                              id_token = LastIdToken,
                          });
    }

    /// <summary>
    /// Create a signed ID token
    /// </summary>
    /// <param name="nonce">Nonce of the authorization request</param>
    /// <returns>Token</returns>
    private string CreateIdToken(string nonce)
    {
        // The token library reads the real clock, so the token is valid for any time a test may run at
        var claims = new Dictionary<string, object>(IdTokenClaims)
                     {
                         ["iss"] = Authority,
                         ["aud"] = ClientId,
                         ["nonce"] = nonce,
                         ["iat"] = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds(),
                         ["exp"] = new DateTimeOffset(2100, 1, 1, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds(),
                     };
        var header = WebEncoders.Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(new
                                                                                     {
                                                                                         alg = "RS256",
                                                                                         typ = "JWT",
                                                                                         kid = KeyId
                                                                                     }));
        var payload = WebEncoders.Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(claims));
        var signature = _key.SignData(Encoding.ASCII.GetBytes($"{header}.{payload}"), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        return $"{header}.{payload}.{WebEncoders.Base64UrlEncode(signature)}";
    }

    /// <summary>
    /// Answer a UserInfo request
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Answer</returns>
    private Task<HttpResponseMessage> CreateUserInfoAsync(CancellationToken cancellationToken)
    {
        var claims = new Dictionary<string, object>(UserInfoClaims)
                     {
                         [SubjectClaim] = UserInfoAnswer == UserInfoAnswer.OtherSubject ? "mallory-id" : IdTokenClaims[SubjectClaim],
                     };

        return UserInfoAnswer switch
               {
                   UserInfoAnswer.ServerError => Task.FromResult(CreateJson(HttpStatusCode.InternalServerError,
                                                                            new
                                                                            {
                                                                                error = "server_error"
                                                                            })),
                   UserInfoAnswer.WebPage => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                                                             {
                                                                 Content = new StringContent("<html>Maintenance</html>", new MediaTypeHeaderValue("text/html")),
                                                             }),
                   UserInfoAnswer.JsonArray => Task.FromResult(CreateJson(HttpStatusCode.OK, new[] { claims })),
                   UserInfoAnswer.Silent => StallAsync(cancellationToken),
                   _ => Task.FromResult(CreateJson(HttpStatusCode.OK, claims)),
               };
    }

    /// <summary>
    /// Give no answer until the application gives up
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Never an answer</returns>
    private async Task<HttpResponseMessage> StallAsync(CancellationToken cancellationToken)
    {
        _stalled.TrySetResult();

        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);

        throw new InvalidOperationException("A silent provider must be given up");
    }

    #endregion // Methods

    #region HttpMessageHandler

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var address = request.RequestUri!;

        _requestedAddresses.Enqueue(address);

        if (Availability == ProviderAvailability.Down)
        {
            throw new HttpRequestException("Connection refused");
        }

        if (Availability == ProviderAvailability.Silent)
        {
            return await StallAsync(cancellationToken);
        }

        return address.Segments[^1] switch
               {
                   "openid-configuration" => CreateJson(HttpStatusCode.OK, CreateMetadata()),
                   "keys" => CreateKeys(),
                   "token" => await RedeemCodeAsync(request, cancellationToken),
                   "userinfo" => await CreateUserInfoAsync(cancellationToken),
                   _ => new HttpResponseMessage(HttpStatusCode.NotFound),
               };
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _key.Dispose();
        }

        base.Dispose(disposing);
    }

    #endregion // HttpMessageHandler
}