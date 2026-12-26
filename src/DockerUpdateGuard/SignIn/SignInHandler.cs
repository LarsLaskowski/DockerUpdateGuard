using System.Text.Encodings.Web;

using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.SignIn;

/// <summary>
/// OpenID Connect handler with deadlines and error handling of the application
/// </summary>
public class SignInHandler : OpenIdConnectHandler
{
    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="options">Options of the provider scheme</param>
    /// <param name="logger">Logger factory</param>
    /// <param name="htmlEncoder">HTML encoder</param>
    /// <param name="encoder">URL encoder</param>
    public SignInHandler(IOptionsMonitor<OpenIdConnectOptions> options,
                         ILoggerFactory logger,
                         HtmlEncoder htmlEncoder,
                         UrlEncoder encoder)
        : base(options, logger, htmlEncoder, encoder)
    {
    }

    #endregion // Constructors
}