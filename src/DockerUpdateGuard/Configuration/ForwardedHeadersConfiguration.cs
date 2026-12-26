using Microsoft.AspNetCore.HttpOverrides;

namespace DockerUpdateGuard.Configuration;

/// <summary>
/// Maps the forwarded headers settings to the options of the platform
/// </summary>
public static class ForwardedHeadersConfiguration
{
    #region Methods

    /// <summary>
    /// Create the platform options for the configured trust
    /// </summary>
    /// <param name="trust">Forwarded headers settings</param>
    /// <returns>Options of the forwarded headers middleware</returns>
    public static ForwardedHeadersOptions CreateOptions(ForwardedHeaderTrustOptions trust)
    {
        ArgumentNullException.ThrowIfNull(trust);

        var options = new ForwardedHeadersOptions
                      {
                          ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
                          ForwardLimit = trust.ForwardLimit,
                      };

        // Without a list the platform would accept every forwarded host
        if (trust.AllowedHosts.Count > 0)
        {
            options.ForwardedHeaders |= ForwardedHeaders.XForwardedHost;

            foreach (var host in trust.AllowedHosts)
            {
                options.AllowedHosts.Add(host);
            }
        }

        // The loopback defaults of the platform stay
        foreach (var entry in trust.KnownProxies)
        {
            if (ForwardedHeaderEntryParser.TryParseAddress(entry, out var address))
            {
                options.KnownProxies.Add(address);
            }
        }

        foreach (var entry in trust.KnownNetworks)
        {
            if (ForwardedHeaderEntryParser.TryParseNetwork(entry, out var network))
            {
                options.KnownIPNetworks.Add(network);
            }
        }

        return options;
    }

    #endregion // Methods
}