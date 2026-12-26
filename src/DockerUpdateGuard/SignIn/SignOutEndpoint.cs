using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace DockerUpdateGuard.SignIn;

/// <summary>
/// Ends the session on request of the user
/// </summary>
public static class SignOutEndpoint
{
    #region Methods

    /// <summary>
    /// Handle a sign-out request
    /// </summary>
    /// <param name="context">Request</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public static async Task HandleAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // "Signed out" would be wrong: the session is valid again once it can be read
        if (SignInSessionStore.IsUnreadable(context))
        {
            context.Response.Redirect("/error");

            return;
        }

        var session = await context.AuthenticateAsync(SignInDefaults.SessionScheme)
                                   .ConfigureAwait(false);

        if (session.Succeeded == false)
        {
            context.Response.Redirect(SignInDefaults.SignedOutPath);

            return;
        }

        var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();

        if (await antiforgery.IsRequestValidAsync(context).ConfigureAwait(false) == false)
        {
            var statusCodePages = context.Features.Get<IStatusCodePagesFeature>();

            statusCodePages?.Enabled = false;

            context.Response.StatusCode = StatusCodes.Status400BadRequest;

            return;
        }

        await EndSessionAsync(context, session.Properties?.GetTokenValue(OpenIdConnectParameterNames.IdToken)).ConfigureAwait(false);
    }

    /// <summary>
    /// End the local session and then the provider's one
    /// </summary>
    /// <param name="context">Request</param>
    /// <param name="idToken">ID token of the session</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    private static async Task EndSessionAsync(HttpContext context, string? idToken)
    {
        try
        {
            await context.SignOutAsync(SignInDefaults.SessionScheme)
                         .ConfigureAwait(false);
        }
        catch (Exception)
        {
            // The store has logged the failure
            context.Response.Redirect("/error");

            return;
        }

        var properties = new AuthenticationProperties
                         {
                             RedirectUri = SignInDefaults.SignedOutPath,
                         };

        // A parameter reaches the handler without becoming part of the state in the address
        properties.SetParameter(OpenIdConnectParameterNames.IdToken, idToken);

        try
        {
            await context.SignOutAsync(SignInDefaults.ProviderScheme, properties)
                         .ConfigureAwait(false);
        }
        catch (Exception exception) when (context.RequestAborted.IsCancellationRequested == false)
        {
            context.RequestServices.GetRequiredService<ILogger<SignInHandler>>()
                                   .SignInProviderNotUsable(exception);
            context.Response.Redirect(SignInDefaults.SignedOutPath);
        }
    }

    #endregion // Methods
}