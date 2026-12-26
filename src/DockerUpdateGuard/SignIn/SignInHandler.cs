using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Encodings.Web;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace DockerUpdateGuard.SignIn;

/// <summary>
/// OpenID Connect handler with deadlines and error handling of the application
/// </summary>
public class SignInHandler : OpenIdConnectHandler
{
    #region Fields

    /// <summary>
    /// Time the provider may take for a request of a user
    /// </summary>
    private static readonly TimeSpan _providerDeadline = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Cancellation of the browser's request, without the deadline
    /// </summary>
    private CancellationToken _requestAborted;

    #endregion // Fields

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

    #region Methods

    /// <summary>
    /// Load the provider's metadata and run a step of the handler, both within the deadline
    /// </summary>
    /// <typeparam name="TResult">Result type of the step</typeparam>
    /// <param name="step">Step, which sees the deadline as the cancellation of the request</param>
    /// <returns>Result of the step</returns>
    private async Task<TResult> RunWithinDeadlineAsync<TResult>(Func<Task<TResult>> step)
    {
        _requestAborted = Context.RequestAborted;

        using (var deadline = new CancellationTokenSource(_providerDeadline, TimeProvider))
        {
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, _requestAborted))
            {
                // The first request for the metadata ignores the token it gets
                await Options.ConfigurationManager!.GetConfigurationAsync(linked.Token)
                                                  .WaitAsync(linked.Token)
                                                  .ConfigureAwait(false);

                Context.RequestAborted = linked.Token;

                try
                {
                    return await step().ConfigureAwait(false);
                }
                finally
                {
                    Context.RequestAborted = _requestAborted;
                }
            }
        }
    }

    #endregion // Methods

    #region AuthenticationHandler

    /// <inheritdoc/>
    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        ArgumentNullException.ThrowIfNull(properties);

        // A script cannot follow a redirect to the provider
        if (Request.Path.StartsWithSegments("/_blazor"))
        {
            var statusCodePages = Context.Features.Get<IStatusCodePagesFeature>();

            statusCodePages?.Enabled = false;

            Response.StatusCode = StatusCodes.Status401Unauthorized;

            return;
        }

        // A new session could not be stored either
        if (SignInSessionStore.IsUnreadable(Context))
        {
            Response.Redirect("/error");

            return;
        }

        if (string.IsNullOrEmpty(properties.RedirectUri))
        {
            properties.RedirectUri = ReturnAddress.Normalize((OriginalPathBase + OriginalPath).ToUriComponent() + Request.QueryString.ToUriComponent());
        }

        try
        {
            await RunWithinDeadlineAsync(async () =>
                                         {
                                             await base.HandleChallengeAsync(properties)
                                                       .ConfigureAwait(false);

                                             return true;
                                         }).ConfigureAwait(false);
        }
        catch (Exception exception) when (Context.RequestAborted.IsCancellationRequested == false)
        {
            Logger.SignInProviderNotUsable(exception);
            Response.Redirect("/error");
        }
    }

    #endregion // AuthenticationHandler

    #region RemoteAuthenticationHandler

    /// <inheritdoc/>
    protected override async Task<HandleRequestResult> HandleRemoteAuthenticateAsync()
    {
        try
        {
            return await RunWithinDeadlineAsync(base.HandleRemoteAuthenticateAsync).ConfigureAwait(false);
        }
        catch (Exception exception) when (Context.RequestAborted.IsCancellationRequested == false)
        {
            return HandleRequestResult.Fail(exception);
        }
    }

    #endregion // RemoteAuthenticationHandler

    #region OpenIdConnectHandler

    /// <inheritdoc/>
    public override Task SignOutAsync(AuthenticationProperties? properties)
    {
        return RunWithinDeadlineAsync(async () =>
                                      {
                                          await base.SignOutAsync(properties)
                                                    .ConfigureAwait(false);

                                          return true;
                                      });
    }

    /// <inheritdoc/>
    protected override async Task<HandleRequestResult> GetUserInformationAsync(OpenIdConnectMessage message,
                                                                               JwtSecurityToken jwt,
                                                                               ClaimsPrincipal principal,
                                                                               AuthenticationProperties properties)
    {
        Exception? failure;

        try
        {
            var result = await base.GetUserInformationAsync(message, jwt, principal, properties)
                                   .ConfigureAwait(false);

            // An answer of an unknown content type is reported as a result instead of an exception
            if (result.Failure is null)
            {
                return result;
            }

            failure = result.Failure;
        }
        catch (Exception exception) when (_requestAborted.IsCancellationRequested == false)
        {
            failure = exception;
        }

        // The name of the ID token is enough to sign in
        Logger.SignInUserInfoNotUsable(failure);

        return HandleRequestResult.Success(new AuthenticationTicket(principal, properties, Scheme.Name));
    }

    #endregion // OpenIdConnectHandler
}