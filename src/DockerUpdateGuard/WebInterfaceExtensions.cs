using DockerUpdateGuard.Components;
using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.SignIn;

using Microsoft.Extensions.Options;

using MudBlazor.Services;

namespace DockerUpdateGuard;

/// <summary>
/// Services and request pipeline of the web interface
/// </summary>
public static class WebInterfaceExtensions
{
    #region Methods

    /// <summary>
    /// Register the services of the web interface
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <returns>Returns the service collection</returns>
    public static IServiceCollection AddDockerUpdateGuardWebInterface(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddMudServices();
        services.AddRazorComponents()
                .AddInteractiveServerComponents();

        return services;
    }

    /// <summary>
    /// Add the request pipeline and the endpoints of the web interface
    /// </summary>
    /// <param name="application">Web application</param>
    /// <returns>The web application</returns>
    public static WebApplication UseDockerUpdateGuardWebInterface(this WebApplication application)
    {
        ArgumentNullException.ThrowIfNull(application);

        // The values of the start, validated; a change needs a restart
        var signIn = application.Services.GetRequiredService<IOptions<DockerUpdateGuardOptions>>()
                                         .Value
                                         .Authentication;

        if (signIn.Enabled && signIn.Authority.StartsWith($"{Uri.UriSchemeHttp}{Uri.SchemeDelimiter}", StringComparison.OrdinalIgnoreCase))
        {
            application.Logger.SignInProviderUsesPlainHttp();
        }

        application.UseDockerUpdateGuardRequestPipeline();
        application.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

        if (signIn.Enabled)
        {
            application.UseAuthentication();
            application.UseAuthorization();
        }

        application.UseAntiforgery();
        application.MapStaticAssets()
                   .AllowAnonymous();
        application.MapRazorComponents<App>()
                   .AddInteractiveServerRenderMode();

        if (signIn.Enabled)
        {
            // The endpoint checks the anti-forgery token itself, and only when there is a session
            application.MapPost(SignInDefaults.SignOutPath, SignOutEndpoint.HandleAsync)
                       .AllowAnonymous()
                       .DisableAntiforgery();
        }

        return application;
    }

    #endregion // Methods
}