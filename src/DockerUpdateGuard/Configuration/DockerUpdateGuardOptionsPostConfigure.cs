using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.Configuration;

/// <summary>
/// Normalizes the host configuration after binding and before validation: trims every Docker instance name, the Docker Hub registry host and every Trivy credential registry, and fills empty sign-in scopes with the default ones
/// </summary>
public sealed class DockerUpdateGuardOptionsPostConfigure : IPostConfigureOptions<DockerUpdateGuardOptions>
{
    #region IPostConfigureOptions

    /// <inheritdoc/>
    public void PostConfigure(string? name, DockerUpdateGuardOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        foreach (var instance in options.DockerInstances.Where(entry => string.IsNullOrEmpty(entry.Name) == false))
        {
            instance.Name = instance.Name.Trim();
        }

        if (string.IsNullOrEmpty(options.DockerHub.Registry) == false)
        {
            options.DockerHub.Registry = options.DockerHub.Registry.Trim();
        }

        foreach (var credential in options.Vulnerabilities.TrivyRegistryCredentials.Where(entry => string.IsNullOrEmpty(entry.Registry) == false))
        {
            credential.Registry = credential.Registry.Trim();
        }

        // Filled here and not in the class, so that a configured list replaces the default instead of extending it
        if (options.Authentication.Scopes.Count == 0)
        {
            options.Authentication.Scopes = ["openid", "profile"];
        }
    }

    #endregion // IPostConfigureOptions
}