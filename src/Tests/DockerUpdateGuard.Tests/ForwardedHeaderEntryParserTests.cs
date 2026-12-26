using System.Net;

using DockerUpdateGuard.Configuration;

using Microsoft.AspNetCore.Http;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the strict parser of the forwarded headers settings
/// </summary>
[TestClass]
public class ForwardedHeaderEntryParserTests
{
    #region Methods

    /// <summary>
    /// Verify complete addresses are accepted and yield the address they name
    /// </summary>
    /// <param name="value">Configured entry</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow("172.18.0.2")]
    [DataRow("127.0.0.1")]
    [DataRow("2001:db8::1")]
    [DataRow("2001:DB8:0:0:0:0:0:1")]
    [DataRow("::ffff:172.18.0.2")]
    [DataRow("fe80::1%1")]
    public void ForwardedHeaderEntryParserCompleteAddressIsParsed(string value)
    {
        var isValid = ForwardedHeaderEntryParser.TryParseAddress(value, out var address);

        Assert.IsTrue(isValid, $"The complete address '{value}' must be accepted");
        Assert.AreEqual(IPAddress.Parse(value), address, $"'{value}' must be trusted as exactly the address it names");
    }

    /// <summary>
    /// Verify entries that are no complete address, or that the platform would read as another one, are rejected
    /// </summary>
    /// <param name="value">Configured entry</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow(null)]
    [DataRow("")]
    [DataRow(" ")]
    [DataRow("172.18")]
    [DataRow("1")]
    [DataRow("010.0.0.1")]
    [DataRow("0xac.18.0.2")]
    [DataRow(" 172.18.0.2")]
    [DataRow("172.18.0.2:80")]
    [DataRow("172.18.0.0/16")]
    [DataRow("[::1]")]
    [DataRow("::1]")]
    [DataRow("[::1]:80")]
    [DataRow("2001:db8::1%typo")]
    [DataRow("proxy.example.lan")]
    public void ForwardedHeaderEntryParserIncompleteAddressIsRejected(string? value)
    {
        var isValid = ForwardedHeaderEntryParser.TryParseAddress(value, out var address);

        Assert.IsFalse(isValid, $"The entry '{value}' must not be taken for an address");
        Assert.IsNull(address, "A rejected entry must not yield an address to trust");
    }

    /// <summary>
    /// Verify networks in CIDR notation are accepted and yield the network they name
    /// </summary>
    /// <param name="value">Configured entry</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow("172.18.0.0/16")]
    [DataRow("172.18.0.5/32")]
    [DataRow("0.0.0.0/0")]
    [DataRow("2001:db8::/32")]
    [DataRow("2001:DB8:0::/48")]
    [DataRow("::1/128")]
    public void ForwardedHeaderEntryParserNetworkInCidrNotationIsParsed(string value)
    {
        var isValid = ForwardedHeaderEntryParser.TryParseNetwork(value, out var network);

        Assert.IsTrue(isValid, $"The network '{value}' must be accepted");
        Assert.AreEqual(IPNetwork.Parse(value), network, $"'{value}' must be trusted as exactly the network it names");
    }

    /// <summary>
    /// Verify entries that are no network in CIDR notation, or that may mean another one, are rejected
    /// </summary>
    /// <param name="value">Configured entry</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("172.18.0.0")]
    [DataRow("172.18.0.0/")]
    [DataRow("/16")]
    [DataRow("172.18/16")]
    [DataRow("010.0.0.0/8")]
    [DataRow("172.18.0.5/16")]
    [DataRow("2001:db8::1/32")]
    [DataRow("172.18.0.0/016")]
    [DataRow("172.18.0.0/33")]
    [DataRow("172.18.0.0/255.255.0.0")]
    [DataRow("[2001:db8::]/32")]
    [DataRow("fd00::%eth9/8")]
    public void ForwardedHeaderEntryParserAmbiguousNetworkIsRejected(string? value)
    {
        var isValid = ForwardedHeaderEntryParser.TryParseNetwork(value, out _);

        Assert.IsFalse(isValid, $"The entry '{value}' must not be taken for a network");
    }

    /// <summary>
    /// Verify host names, addresses and subdomain wildcards are accepted as allowed hosts
    /// </summary>
    /// <param name="value">Configured entry</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow("updates.example.lan")]
    [DataRow("dug")]
    [DataRow("my_host.example.lan")]
    [DataRow("bücher.example")]
    [DataRow("*.example.lan")]
    [DataRow("192.0.2.10")]
    [DataRow("[2001:db8::1]")]
    public void ForwardedHeaderEntryParserSingleHostIsAccepted(string value)
    {
        var isValid = ForwardedHeaderEntryParser.IsSingleHost(value);

        Assert.IsTrue(isValid, $"'{value}' names a host or its subdomains and must be accepted");
    }

    /// <summary>
    /// Verify blank entries, entries with more than a host and entries for every host are rejected
    /// </summary>
    /// <param name="value">Configured entry</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow(null)]
    [DataRow("")]
    [DataRow(" ")]
    [DataRow("https://updates.example.lan")]
    [DataRow("updates.example.lan:8443")]
    [DataRow("[2001:db8::1]:8443")]
    [DataRow("updates.example.lan/ui")]
    [DataRow("2001:db8::1")]
    [DataRow("*")]
    [DataRow("*.")]
    [DataRow("0.0.0.0")]
    [DataRow("[::]")]
    public void ForwardedHeaderEntryParserEntryThatIsNoSingleHostIsRejected(string? value)
    {
        var isValid = ForwardedHeaderEntryParser.IsSingleHost(value);

        Assert.IsFalse(isValid, $"The entry '{value}' must not be accepted as an allowed host");
    }

    /// <summary>
    /// Verify entries that look like a host name but make the platform's normalization throw are rejected
    /// </summary>
    /// <param name="template">Entry with <c>#</c> in place of the character</param>
    /// <param name="codePoint">Code point of the character the platform cannot normalize there</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow("xn--#.example", 0x00FC)]
    [DataRow("updates#.example", 0x202E)]
    public void ForwardedHeaderEntryParserHostThatCannotBeNormalizedIsRejected(string template, int codePoint)
    {
        var entry = template.Replace("#", char.ConvertFromUtf32(codePoint), StringComparison.Ordinal);

        var isValid = ForwardedHeaderEntryParser.IsSingleHost(entry);

        Assert.AreEqual(UriHostNameType.Dns, Uri.CheckHostName(entry), $"'{template}' with U+{codePoint:X4} must look like a host name, so that only the normalization rejects it");
        Assert.ThrowsExactly<ArgumentException>(() => new HostString(entry).ToUriComponent(), $"The platform must be unable to normalize '{template}' with U+{codePoint:X4}");
        Assert.IsFalse(isValid, $"'{template}' with U+{codePoint:X4} must be reported as invalid instead of aborting the validation");
    }

    /// <summary>
    /// Verify entries that open the list, or gain a port or path, only through the platform's normalization are rejected
    /// </summary>
    /// <param name="template">Entry with <c>#</c> in place of the character</param>
    /// <param name="codePoint">Code point of the character the platform rewrites</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow("#.0.0.0", 0xFF10)]
    [DataRow("0#0#0#0", 0x3002)]
    [DataRow("0.0.0.0#", 0x00AD)]
    [DataRow("#", 0xFF0A)]
    [DataRow("updates.example.lan#8443", 0xFF1A)]
    [DataRow("updates.example.lan#ui", 0xFF0F)]
    public void ForwardedHeaderEntryParserHostChangedByNormalizationIsRejected(string template, int codePoint)
    {
        var character = char.ConvertFromUtf32(codePoint);
        var entry = template.Replace("#", character, StringComparison.Ordinal);

        var isValid = ForwardedHeaderEntryParser.IsSingleHost(entry);

        Assert.Contains(character, entry, StringComparison.Ordinal, $"The entry must hold the character U+{codePoint:X4} the case is about");
        Assert.IsFalse(isValid, $"'{template}' with U+{codePoint:X4} is no single host once the platform has normalized it");
    }

    #endregion // Methods
}