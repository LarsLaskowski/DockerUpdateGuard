namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Authorization code an <see cref="OpenIdProviderStub"/> has issued
/// </summary>
internal sealed class IssuedCode
{
    #region Properties

    /// <summary>
    /// Nonce of the authorization request
    /// </summary>
    public required string Nonce { get; init; }

    /// <summary>
    /// PKCE challenge of the authorization request
    /// </summary>
    public required string CodeChallenge { get; init; }

    /// <summary>
    /// Redirect address of the authorization request
    /// </summary>
    public required string RedirectUri { get; init; }

    #endregion // Properties
}