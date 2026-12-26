using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace DockerUpdateGuard.SignIn;

/// <summary>
/// Refuses provider metadata whose endpoints would carry secrets or tokens unencrypted
/// </summary>
public class ProviderMetadataValidator : IConfigurationValidator<OpenIdConnectConfiguration>
{
    #region Fields

#pragma warning disable S4487 // Skeleton: removed with the implementation
    /// <summary>
    /// Indicates whether the endpoints must use HTTPS
    /// </summary>
    private readonly bool _requireHttps;
#pragma warning restore S4487 // Skeleton: removed with the implementation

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
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // IConfigurationValidator
}