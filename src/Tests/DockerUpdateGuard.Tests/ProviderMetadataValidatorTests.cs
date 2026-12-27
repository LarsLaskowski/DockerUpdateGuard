using DockerUpdateGuard.SignIn;

using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="ProviderMetadataValidator"/>
/// </summary>
[TestClass]
public class ProviderMetadataValidatorTests
{
    #region Static methods

    /// <summary>
    /// Create metadata
    /// </summary>
    /// <param name="tokenScheme">Scheme of the token endpoint</param>
    /// <param name="userInfoScheme">Scheme of the UserInfo endpoint</param>
    /// <param name="pushedAuthorizationScheme">Scheme of the pushed-authorization endpoint</param>
    /// <returns>Metadata</returns>
    private static OpenIdConnectConfiguration CreateMetadata(string tokenScheme, string userInfoScheme, string pushedAuthorizationScheme)
    {
        return new OpenIdConnectConfiguration
               {
                   TokenEndpoint = $"{tokenScheme}://provider.example/token",
                   UserInfoEndpoint = $"{userInfoScheme}://provider.example/userinfo",
                   PushedAuthorizationRequestEndpoint = $"{pushedAuthorizationScheme}://provider.example/par",
               };
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify metadata is refused when an endpoint that receives the client secret or a token uses plain HTTP under an HTTPS authority
    /// </summary>
    /// <param name="tokenScheme">Scheme of the token endpoint</param>
    /// <param name="userInfoScheme">Scheme of the UserInfo endpoint</param>
    /// <param name="pushedAuthorizationScheme">Scheme of the pushed-authorization endpoint</param>
    [TestMethod]
    [TestCategory("AC11")]
    [DataRow("http", "https", "https")]
    [DataRow("https", "http", "https")]
    [DataRow("https", "https", "http")]
    public void ProviderMetadataValidatorPlainHttpEndpointIsRejected(string tokenScheme, string userInfoScheme, string pushedAuthorizationScheme)
    {
        var result = new ProviderMetadataValidator(true).Validate(CreateMetadata(tokenScheme, userInfoScheme, pushedAuthorizationScheme));

        Assert.IsFalse(result.Succeeded, "The client secret or a token would travel unencrypted, so the metadata must not be used");
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.ErrorMessage), "The refusal must tell the operator its reason");
    }

    /// <summary>
    /// Verify metadata is accepted with HTTPS endpoints, and with plain HTTP ones when the authority itself uses plain HTTP
    /// </summary>
    /// <param name="requireHttps">Does the authority use HTTPS?</param>
    /// <param name="scheme">Scheme of the endpoints</param>
    [TestMethod]
    [TestCategory("AC11")]
    [DataRow(true, "https")]
    [DataRow(false, "http")]
    public void ProviderMetadataValidatorMatchingEndpointsAreAccepted(bool requireHttps, string scheme)
    {
        var result = new ProviderMetadataValidator(requireHttps).Validate(CreateMetadata(scheme, scheme, scheme));

        Assert.IsTrue(result.Succeeded, "Endpoints as secure as the authority must be usable");
    }

    /// <summary>
    /// Verify a provider without the optional endpoints is accepted
    /// </summary>
    [TestMethod]
    [TestCategory("AC11")]
    public void ProviderMetadataValidatorMissingOptionalEndpointsAreAccepted()
    {
        var metadata = new OpenIdConnectConfiguration
                       {
                           TokenEndpoint = "https://provider.example/token",
                       };

        var result = new ProviderMetadataValidator(true).Validate(metadata);

        Assert.IsTrue(result.Succeeded, "UserInfo and pushed authorization are optional for a provider");
    }

    #endregion // Methods
}