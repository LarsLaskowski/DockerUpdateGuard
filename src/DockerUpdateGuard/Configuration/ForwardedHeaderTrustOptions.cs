namespace DockerUpdateGuard.Configuration;

/// <summary>
/// Settings that decide whose forwarded headers are believed
/// </summary>
public class ForwardedHeaderTrustOptions
{
    #region Properties

    /// <summary>
    /// Indicates whether forwarded headers are processed
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Addresses of the proxies that are trusted
    /// </summary>
    public IList<string> KnownProxies { get; set; } = [];

    /// <summary>
    /// Networks, in CIDR notation, whose senders are trusted
    /// </summary>
    public IList<string> KnownNetworks { get; set; } = [];

    /// <summary>
    /// Maximum number of forwarded header entries that are processed
    /// </summary>
    public int ForwardLimit { get; set; } = 1;

    /// <summary>
    /// Host names that a forwarded host may name
    /// </summary>
    public IList<string> AllowedHosts { get; set; } = [];

    #endregion // Properties
}