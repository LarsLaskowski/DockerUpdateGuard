using DockerUpdateGuard.Configuration;

using Microsoft.Extensions.Options;

namespace DockerUpdateGuard;

/// <summary>
/// Request pipeline of the application
/// </summary>
public static class ApplicationPipelineExtensions
{
    #region Methods

    /// <summary>
    /// Add the first part of the request pipeline: forwarded headers, error handling, HSTS and HTTPS redirect
    /// </summary>
    /// <param name="application">Web application</param>
    /// <returns>The web application</returns>
    public static WebApplication UseDockerUpdateGuardRequestPipeline(this WebApplication application)
    {
        ArgumentNullException.ThrowIfNull(application);

        // The values of the start, validated; a change needs a restart
        var trust = application.Services.GetRequiredService<IOptions<DockerUpdateGuardOptions>>()
                                        .Value
                                        .ForwardedHeaders;

        // First, so that everything after it sees the original scheme, host and client address
        if (trust.Enabled)
        {
            application.UseForwardedHeaders(ForwardedHeadersConfiguration.CreateOptions(trust));
        }

        if (application.Environment.IsDevelopment() == false)
        {
            application.UseExceptionHandler("/error", createScopeForErrors: true);
            application.UseHsts();
            application.UseHttpsRedirection();
        }

        return application;
    }

    #endregion // Methods
}