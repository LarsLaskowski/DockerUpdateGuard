using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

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
        address = null;

        if (value is null
            || value.Contains('[')
            || value.Contains(']')
            || IPAddress.TryParse(value, out var parsed) == false)
        {
            return false;
        }

        // Short, octal and hexadecimal forms read as another address than they seem to name
        if (parsed.AddressFamily == AddressFamily.InterNetwork
            && parsed.ToString() != value)
        {
            return false;
        }

        // The platform drops a zone it does not know and keeps the address
        if (value.Contains('%')
            && parsed.ScopeId == 0)
        {
            return false;
        }

        address = parsed;

        return true;
    }

    /// <summary>
    /// Parse a trusted network in CIDR notation
    /// </summary>
    /// <param name="value">Configured entry</param>
    /// <param name="network">Parsed network</param>
    /// <returns><see langword="true"/> if the entry is a valid network</returns>
    public static bool TryParseNetwork(string? value, out IPNetwork network)
    {
        network = default;

        if (IPNetwork.TryParse(value, out var parsed) == false)
        {
            return false;
        }

        var parts = value!.Split('/');

        if (TryParseAddress(parts[0], out var address) == false
            || address.Equals(parsed.BaseAddress) == false
            || parts[1] != parsed.PrefixLength.ToString(CultureInfo.InvariantCulture))
        {
            return false;
        }

        network = parsed;

        return true;
    }

    /// <summary>
    /// Check an allowed forwarded host entry
    /// </summary>
    /// <param name="value">Configured entry</param>
    /// <returns><see langword="true"/> if the entry is a valid host that does not match every host</returns>
    public static bool IsSingleHost(string? value)
    {
        if (value is null
            || IsSingleHostForm(value) == false)
        {
            return false;
        }

        try
        {
            // The platform compares the normalized entry, which may name more than the entry seems to
            return IsSingleHostForm(new HostString(value).ToUriComponent());
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>
    /// Check that a value names one host, or the subdomains of one, and nothing else
    /// </summary>
    /// <param name="value">Entry as configured or as the platform normalizes it</param>
    /// <returns><see langword="true"/> if the value is a host that does not match every host</returns>
    private static bool IsSingleHostForm(string value)
    {
        if (value is "*" or "0.0.0.0" or "[::]")
        {
            return false;
        }

        var host = value.StartsWith("*.", StringComparison.Ordinal) ? value[2..] : value;

        return Uri.CheckHostName(host) switch
               {
                   UriHostNameType.Dns or UriHostNameType.IPv4 => true,
                   UriHostNameType.IPv6 => host.StartsWith('['),
                   _ => false
               };
    }

    #endregion // Methods
}