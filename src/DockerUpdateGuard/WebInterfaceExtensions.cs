using DockerUpdateGuard.Components;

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

        application.UseDockerUpdateGuardRequestPipeline();
        application.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
        application.UseAntiforgery();
        application.MapStaticAssets();
        application.MapRazorComponents<App>()
                   .AddInteractiveServerRenderMode();

        return application;
    }

    #endregion // Methods
}