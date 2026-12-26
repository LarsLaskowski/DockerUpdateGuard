using System.Net;

using DockerUpdateGuard.Configuration;

using Microsoft.AspNetCore.HttpOverrides;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the mapping of the forwarded headers settings to the options of the platform
/// </summary>
[TestClass]
public class ForwardedHeadersConfigurationTests
{
    #region Methods

    /// <summary>
    /// Verify the forwarded host is not processed without allowed hosts, which the platform would read as every host
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void ForwardedHeadersConfigurationWithoutAllowedHostsDoesNotForwardHost()
    {
        var options = ForwardedHeadersConfiguration.CreateOptions(new ForwardedHeaderTrustOptions
                                                                  {
                                                                      Enabled = true,
                                                                  });

        Assert.AreEqual(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
                        options.ForwardedHeaders,
                        "Without allowed hosts only the client address and the scheme may be forwarded");
    }

    /// <summary>
    /// Verify allowed hosts are handed over and switch the forwarded host on
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void ForwardedHeadersConfigurationAllowedHostsForwardHost()
    {
        var options = ForwardedHeadersConfiguration.CreateOptions(new ForwardedHeaderTrustOptions
                                                                  {
                                                                      Enabled = true,
                                                                      AllowedHosts = ["updates.example.lan", "*.example.test"],
                                                                  });

        Assert.AreEqual(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost,
                        options.ForwardedHeaders,
                        "With allowed hosts the forwarded host must be processed as well");
        Assert.AreSequenceEqual(["updates.example.lan", "*.example.test"],
                                options.AllowedHosts,
                                "The platform must check a forwarded host against exactly the configured names");
    }

    /// <summary>
    /// Verify the known networks are added to the platform's loopback default
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void ForwardedHeadersConfigurationKnownNetworksMapToKnownIPNetworks()
    {
        var options = ForwardedHeadersConfiguration.CreateOptions(new ForwardedHeaderTrustOptions
                                                                  {
                                                                      Enabled = true,
                                                                      KnownNetworks = ["172.18.0.0/16", "2001:db8::/32"],
                                                                  });

        Assert.AreSequenceEqual(["127.0.0.0/8", "172.18.0.0/16", "2001:db8::/32"],
                                options.KnownIPNetworks.Select(network => network.ToString()),
                                SequenceOrder.InAnyOrder,
                                "The trusted networks must be loopback and the configured ones, nothing else");
    }

    /// <summary>
    /// Verify the known proxies are added to the platform's loopback default
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void ForwardedHeadersConfigurationKnownProxiesMapToKnownProxies()
    {
        var options = ForwardedHeadersConfiguration.CreateOptions(new ForwardedHeaderTrustOptions
                                                                  {
                                                                      Enabled = true,
                                                                      KnownProxies = ["172.18.0.2", "2001:db8::2"],
                                                                  });

        Assert.AreSequenceEqual([IPAddress.IPv6Loopback, IPAddress.Parse("172.18.0.2"), IPAddress.Parse("2001:db8::2")],
                                options.KnownProxies,
                                SequenceOrder.InAnyOrder,
                                "The trusted addresses must be loopback and the configured ones, nothing else");
    }

    #endregion // Methods
}