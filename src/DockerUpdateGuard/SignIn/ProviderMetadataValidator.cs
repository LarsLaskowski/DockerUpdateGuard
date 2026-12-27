using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace DockerUpdateGuard.SignIn;

/// <summary>
/// Refuses provider metadata whose endpoints would carry secrets or tokens unencrypted. In the code flow the ID token need not be signed, so the HTTPS token endpoint is what proves who the user is
/// </summary>
public class ProviderMetadataValidator : IConfigurationValidator<OpenIdConnectConfiguration>
{
    #region Fields

    /// <summary>
    /// Indicates whether the endpoints must use HTTPS
    /// </summary>
    private readonly bool _requireHttps;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="requireHttps">Indicates whether the endpoints must use HTTPS</param>
    public ProviderMetadataValidator(bool requireHttps)
    {
        _requireHttps = requireHttps;
    }

    #endregion // Constructors

    #region IConfigurationValidator

    /// <inheritdoc/>
    public ConfigurationValidationResult Validate(OpenIdConnectConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        string?[] endpoints = [configuration.TokenEndpoint, configuration.UserInfoEndpoint, configuration.PushedAuthorizationRequestEndpoint];

        if (_requireHttps
            && endpoints.Any(endpoint => string.IsNullOrEmpty(endpoint) == false
                                         && endpoint.StartsWith($"{Uri.UriSchemeHttps}{Uri.SchemeDelimiter}", StringComparison.OrdinalIgnoreCase) == false))
        {
            return new ConfigurationValidationResult
                   {
                       Succeeded = false,
                       ErrorMessage = "The token, UserInfo and pushed authorization endpoints of the provider must use https",
                   };
        }

        return new ConfigurationValidationResult
               {
                   Succeeded = true,
               };
    }

    #endregion // IConfigurationValidator
}