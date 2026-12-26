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
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Methods
}