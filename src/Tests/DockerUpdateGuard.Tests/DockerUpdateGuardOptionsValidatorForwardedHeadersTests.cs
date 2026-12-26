using System.Text.Json.Nodes;

using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the validation of the forwarded headers settings
/// </summary>
[TestClass]
public class DockerUpdateGuardOptionsValidatorForwardedHeadersTests
{
    #region Constants

    /// <summary>
    /// Requirement reported for an invalid proxy address
    /// </summary>
    private const string AddressRequirement = "must be an IP address";

    /// <summary>
    /// Requirement reported for an invalid network
    /// </summary>
    private const string NetworkRequirement = "must be a network in CIDR notation without host bits";

    /// <summary>
    /// Requirement reported for a hop limit out of range
    /// </summary>
    private const string LimitRequirement = "must be between 1 and 10";

    /// <summary>
    /// Requirement reported for an invalid allowed host
    /// </summary>
    private const string HostRequirement = "must name a host without scheme, port or path";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify enabled forwarded headers need at least one trusted sender
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void DockerUpdateGuardOptionsValidatorForwardedHeadersEnabledWithoutProxiesFails()
    {
        var failures = Validate(("Enabled", "true"));

        Assert.AreSequenceEqual(["'DockerUpdateGuard:ForwardedHeaders:KnownProxies' or 'DockerUpdateGuard:ForwardedHeaders:KnownNetworks' must be configured when forwarded headers are enabled"],
                                failures,
                                "Enabling the feature without naming a sender to trust must fail with both keys");
    }

    /// <summary>
    /// Verify an invalid value is reported with its key and without the value, whether the feature is enabled or not
    /// </summary>
    /// <param name="key">Key of the value in the section</param>
    /// <param name="value">Invalid value</param>
    /// <param name="requirement">Requirement the message states</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow("KnownProxies:0", "172.18", AddressRequirement)]
    [DataRow("KnownProxies:0", "1", AddressRequirement)]
    [DataRow("KnownProxies:0", "010.0.0.1", AddressRequirement)]
    [DataRow("KnownProxies:0", "[::1]:80", AddressRequirement)]
    [DataRow("KnownProxies:0", "2001:db8::1%typo", AddressRequirement)]
    [DataRow("KnownNetworks:0", "172.18.0.0", NetworkRequirement)]
    [DataRow("KnownNetworks:0", "172.18/16", NetworkRequirement)]
    [DataRow("KnownNetworks:0", "172.18.0.5/16", NetworkRequirement)]
    [DataRow("ForwardLimit", "0", LimitRequirement)]
    [DataRow("ForwardLimit", "11", LimitRequirement)]
    [DataRow("AllowedHosts:0", "", HostRequirement)]
    [DataRow("AllowedHosts:0", "https://updates.example.lan", HostRequirement)]
    [DataRow("AllowedHosts:0", "updates.example.lan:8443", HostRequirement)]
    [DataRow("AllowedHosts:0", "updates.example.lan/ui", HostRequirement)]
    [DataRow("AllowedHosts:0", "*", HostRequirement)]
    [DataRow("AllowedHosts:0", "0.0.0.0", HostRequirement)]
    [DataRow("AllowedHosts:0", "[::]", HostRequirement)]
    public void DockerUpdateGuardOptionsValidatorForwardedHeadersInvalidEntryFailsWithKey(string key, string value, string requirement)
    {
        var expectedFailure = $"'DockerUpdateGuard:ForwardedHeaders:{key}' {requirement}";

        // The second proxy keeps the rule for an empty configuration out of the result
        var enabledFailures = Validate(("Enabled", "true"), (key, value), ("KnownProxies:1", "10.0.0.1"));
        var disabledFailures = Validate(("Enabled", "false"), (key, value));

        Assert.AreSequenceEqual([expectedFailure], enabledFailures, $"'{value}' must be reported with its key only");
        Assert.AreSequenceEqual([expectedFailure], disabledFailures, $"'{value}' must also be reported while the feature is disabled");
    }

    /// <summary>
    /// Verify all violations are reported in one run, each with the position of its entry
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void DockerUpdateGuardOptionsValidatorForwardedHeadersReportsAllViolations()
    {
        var failures = Validate(("Enabled", "true"),
                                ("KnownProxies:0", "10.0.0.1"),
                                ("KnownProxies:1", "172.18"),
                                ("KnownNetworks:0", "172.18.0.5/16"),
                                ("ForwardLimit", "11"),
                                ("AllowedHosts:0", "updates.example.lan"),
                                ("AllowedHosts:1", "*"),
                                ("AllowedHosts:2", "0.0.0.0"));

        Assert.AreSequenceEqual([
                                    $"'DockerUpdateGuard:ForwardedHeaders:KnownProxies:1' {AddressRequirement}",
                                    $"'DockerUpdateGuard:ForwardedHeaders:KnownNetworks:0' {NetworkRequirement}",
                                    $"'DockerUpdateGuard:ForwardedHeaders:ForwardLimit' {LimitRequirement}",
                                    $"'DockerUpdateGuard:ForwardedHeaders:AllowedHosts:1' {HostRequirement}",
                                    $"'DockerUpdateGuard:ForwardedHeaders:AllowedHosts:2' {HostRequirement}",
                                ],
                                failures,
                                SequenceOrder.InAnyOrder,
                                "Every violation must be reported at once with the position of its entry");
    }

    /// <summary>
    /// Verify every valid form of an entry passes with the lowest and the highest hop limit, whether the feature is enabled or not
    /// </summary>
    /// <param name="forwardLimit">Hop limit</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow("1")]
    [DataRow("10")]
    public void DockerUpdateGuardOptionsValidatorForwardedHeadersValidFormsPass(string forwardLimit)
    {
        (string Key, string Value)[] settings = [
                                                    ("KnownProxies:0", "172.18.0.2"),
                                                    ("KnownProxies:1", "2001:db8::2"),
                                                    ("KnownNetworks:0", "172.18.0.0/16"),
                                                    ("KnownNetworks:1", "2001:db8::/32"),
                                                    ("ForwardLimit", forwardLimit),
                                                    ("AllowedHosts:0", "updates.example.lan"),
                                                    ("AllowedHosts:1", "192.0.2.10"),
                                                    ("AllowedHosts:2", "[2001:db8::1]"),
                                                    ("AllowedHosts:3", "*.example.lan"),
                                                    ("AllowedHosts:4", "b\u00FCcher.example"),
                                                ];
        (string Key, string Value)[] enabledSettings = [("Enabled", "true"), .. settings];
        (string Key, string Value)[] disabledSettings = [("Enabled", "false"), .. settings];

        var enabledFailures = Validate(enabledSettings);
        var disabledFailures = Validate(disabledSettings);

        Assert.IsEmpty(enabledFailures, $"Every valid form must pass with the hop limit {forwardLimit}");
        Assert.IsEmpty(disabledFailures, $"Every valid form must also pass with the hop limit {forwardLimit} while the feature is disabled");
    }

    /// <summary>
    /// Verify the shipped settings hold the section with its defaults and pass validation
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    [TestCategory("AC13")]
    public void DockerUpdateGuardOptionsValidatorShippedForwardedHeadersDefaultsPass()
    {
        var shippedSettingsPath = Path.Combine(HostProjectDirectory.GetPath(), "appsettings.json");
        var shippedSection = JsonNode.Parse(File.ReadAllText(shippedSettingsPath))?["DockerUpdateGuard"]?["ForwardedHeaders"];
        var expectedSection = JsonNode.Parse("""{ "Enabled": false, "KnownProxies": [], "KnownNetworks": [], "ForwardLimit": 1, "AllowedHosts": [] }""");
        var configuration = new ConfigurationBuilder().AddJsonFile(shippedSettingsPath, optional: false)
                                                      .Build();

        var failures = Validate(configuration);

        Assert.IsTrue(JsonNode.DeepEquals(expectedSection, shippedSection), $"The shipped settings must hold every key with its default, found: {shippedSection?.ToJsonString() ?? "no section"}");
        Assert.IsEmpty(failures, "The shipped defaults must pass validation");
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Bind settings of the forwarded headers section and validate them within otherwise valid options
    /// </summary>
    /// <param name="settings">Keys in the section and their values</param>
    /// <returns>Reported failures</returns>
    private static string[] Validate(params (string Key, string Value)[] settings)
    {
        var values = settings.ToDictionary(setting => $"DockerUpdateGuard:ForwardedHeaders:{setting.Key}", setting => (string?)setting.Value);

        return Validate(new ConfigurationBuilder().AddInMemoryCollection(values)
                                                  .Build());
    }

    /// <summary>
    /// Bind and validate the host options of a configuration, with a connection string supplied
    /// </summary>
    /// <param name="configuration">Configuration</param>
    /// <returns>Reported failures</returns>
    private static string[] Validate(IConfiguration configuration)
    {
        var options = new DockerUpdateGuardOptions();

        configuration.GetSection(DockerUpdateGuardOptions.SectionName)
                     .Bind(options);
        options.ConnectionString = "Host=database;Database=dug;Username=test;Password=test";

        var validationResult = new DockerUpdateGuardOptionsValidator(configuration).Validate(Options.DefaultName, options);

        return validationResult.Failures?.ToArray() ?? [];
    }

    #endregion // Static methods
}