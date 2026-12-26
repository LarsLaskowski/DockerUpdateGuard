using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace DockerUpdateGuard.Configuration;

/// <summary>
/// Strict parser for the entries of the forwarded headers settings
/// </summary>
public static class ForwardedHeaderEntryParser
{
    #region Methods

    /// <summary>
    /// Parse a proxy address
    /// </summary>
    /// <param name="value">Configured entry</param>
    /// <param name="address">Parsed address</param>
    /// <returns><see langword="true"/> if the entry is a valid address</returns>
    public static bool TryParseAddress(string? value, [NotNullWhen(true)] out IPAddress? address)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    /// <summary>
    /// Parse a trusted network in CIDR notation
    /// </summary>
    /// <param name="value">Configured entry</param>
    /// <param name="network">Parsed network</param>
    /// <returns><see langword="true"/> if the entry is a valid network</returns>
    public static bool TryParseNetwork(string? value, out IPNetwork network)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    /// <summary>
    /// Check an allowed forwarded host entry
    /// </summary>
    /// <param name="value">Configured entry</param>
    /// <returns><see langword="true"/> if the entry is a valid host that does not match every host</returns>
    public static bool IsSingleHost(string? value)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Methods
}