using DockerUpdateGuard.Configuration;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the validation of the sign-in settings
/// </summary>
[TestClass]
public class DockerUpdateGuardOptionsValidatorSignInTests
{
    #region Constants

    /// <summary>
    /// Requirement reported for a missing value
    /// </summary>
    private const string ConfiguredRequirement = "must be configured when authentication is enabled";

    /// <summary>
    /// Requirement reported for a provider address of an unusable form
    /// </summary>
    private const string AbsoluteRequirement = "must be an absolute URL without user info, query or fragment";

    /// <summary>
    /// Requirement reported for a provider address with a scheme that is not allowed
    /// </summary>
    private const string SchemeRequirement = "must use https, or http when 'DockerUpdateGuard:Authentication:AllowInsecureHttp' is set";

    /// <summary>
    /// Requirement reported for scopes without the one OpenID Connect needs
    /// </summary>
    private const string ScopesRequirement = "must contain 'openid'";

    /// <summary>
    /// Requirement reported for a session lifetime out of range
    /// </summary>
    private const string LifetimeRequirement = "must be between 5 and 43200";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify an invalid value among otherwise valid settings is reported once, with its key and without the value
    /// </summary>
    /// <param name="key">Key of the value in the section</param>
    /// <param name="value">Invalid value</param>
    /// <param name="requirement">Requirement the message states</param>
    /// <param name="allowInsecureHttp">Value of the opt-in for plain HTTP</param>
    [TestMethod]
    [TestCategory("AC3")]
    [TestCategory("AC5")]
    [DataRow("Authority", "", ConfiguredRequirement)]
    [DataRow("Authority", "   ", ConfiguredRequirement)]
    [DataRow("ClientId", "", ConfiguredRequirement)]
    [DataRow("ClientId", "   ", ConfiguredRequirement)]
    [DataRow("ClientSecret", "", ConfiguredRequirement)]
    [DataRow("ClientSecret", "   ", ConfiguredRequirement)]
    [DataRow("RoleClaimType", "", ConfiguredRequirement)]
    [DataRow("RoleClaimType", "   ", ConfiguredRequirement)]
    [DataRow("ContainerActionRole", "", ConfiguredRequirement)]
    [DataRow("ContainerActionRole", "   ", ConfiguredRequirement)]
    [DataRow("Authority", "id.example.test/realms/home", AbsoluteRequirement)]
    [DataRow("Authority", "/realms/home", AbsoluteRequirement)]
    [DataRow("Authority", "https:///realms/home", AbsoluteRequirement)]
    [DataRow("Authority", "https:/id.example.test", AbsoluteRequirement)]
    [DataRow("Authority", "file:///realms/home", AbsoluteRequirement)]
    [DataRow("Authority", "https://admin:hunter2@id.example.test", AbsoluteRequirement)]
    [DataRow("Authority", "https://admin#hunter2@id.example.test", AbsoluteRequirement)]
    [DataRow("Authority", "https://id.example.test/realms/a@b", AbsoluteRequirement)]
    [DataRow("Authority", "https://id.example.test/realms/home?tenant=1", AbsoluteRequirement)]
    [DataRow("Authority", "https://id.example.test/realms/home?", AbsoluteRequirement)]
    [DataRow("Authority", "https://id.example.test/realms/home#top", AbsoluteRequirement)]
    [DataRow("Authority", "https://id.example.test/realms/home#", AbsoluteRequirement)]
    [DataRow("Authority", @"https:\\id.example.test", AbsoluteRequirement)]
    [DataRow("Authority", @"https://id.example.test\realms", AbsoluteRequirement)]
    [DataRow("Authority", "https://id.example.test/my realm", AbsoluteRequirement)]
    [DataRow("Authority", " https://id.example.test", AbsoluteRequirement)]
    [DataRow("Authority", "https://id.example.test/realms\a", AbsoluteRequirement, DisplayName = "Authority with a control character")]
    [DataRow("Authority", "http://admin:hunter2@id.example.test", AbsoluteRequirement)]
    [DataRow("Authority", "http://id.example.test", SchemeRequirement)]
    [DataRow("Authority", "ftp://id.example.test", SchemeRequirement)]
    [DataRow("Authority", "ftp://id.example.test", SchemeRequirement, "true")]
    [DataRow("Scopes:0", "profile", ScopesRequirement)]
    [DataRow("SessionLifetimeMinutes", "4", LifetimeRequirement)]
    [DataRow("SessionLifetimeMinutes", "43201", LifetimeRequirement)]
    public void DockerUpdateGuardOptionsValidatorInvalidSignInSettingNamesKeyWithoutValue(string key,
                                                                                          string value,
                                                                                          string requirement,
                                                                                          string allowInsecureHttp = "false")
    {
        // A scope is reported with the key of the list, not of its entry
        var reportedKey = key.Split(':')[0];

        var failures = Validate((key, value), ("AllowInsecureHttp", allowInsecureHttp));

        Assert.AreSequenceEqual([$"'DockerUpdateGuard:Authentication:{reportedKey}' {requirement}"],
                                failures,
                                "An invalid value must be reported exactly once, with its key and without the value");
    }

    /// <summary>
    /// Verify all violations are reported in one run
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    [TestCategory("AC5")]
    public void DockerUpdateGuardOptionsValidatorInvalidSignInSettingsAreReportedTogether()
    {
        var failures = Validate(("Authority", "http://id.example.test"),
                                ("ClientId", string.Empty),
                                ("ClientSecret", string.Empty),
                                ("Scopes:0", "profile"),
                                ("SessionLifetimeMinutes", "4"),
                                ("RoleClaimType", string.Empty),
                                ("ContainerActionRole", string.Empty));

        Assert.AreSequenceEqual([
                                    $"'DockerUpdateGuard:Authentication:Authority' {SchemeRequirement}",
                                    $"'DockerUpdateGuard:Authentication:ClientId' {ConfiguredRequirement}",
                                    $"'DockerUpdateGuard:Authentication:ClientSecret' {ConfiguredRequirement}",
                                    $"'DockerUpdateGuard:Authentication:Scopes' {ScopesRequirement}",
                                    $"'DockerUpdateGuard:Authentication:SessionLifetimeMinutes' {LifetimeRequirement}",
                                    $"'DockerUpdateGuard:Authentication:RoleClaimType' {ConfiguredRequirement}",
                                    $"'DockerUpdateGuard:Authentication:ContainerActionRole' {ConfiguredRequirement}",
                                ],
                                failures,
                                SequenceOrder.InAnyOrder,
                                "Every violation must be reported at once so that one restart is enough to fix them all");
    }

    /// <summary>
    /// Verify every accepted form of a value passes
    /// </summary>
    /// <param name="key">Key of the value in the section</param>
    /// <param name="value">Valid value</param>
    /// <param name="allowInsecureHttp">Value of the opt-in for plain HTTP</param>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("Authority", "https://id.example.test")]
    [DataRow("Authority", "https://id.example.test/")]
    [DataRow("Authority", "https://id.example.test:8443/realms/home/")]
    [DataRow("Authority", "HTTPS://id.example.test")]
    [DataRow("Authority", "https://id.example.test", "true")]
    [DataRow("Authority", "http://id.example.test:8080/realms/home", "true")]
    [DataRow("Scopes:1", "profile")]
    [DataRow("SessionLifetimeMinutes", "5")]
    [DataRow("SessionLifetimeMinutes", "43200")]
    public void DockerUpdateGuardOptionsValidatorValidSignInFormsPass(string key, string value, string allowInsecureHttp = "false")
    {
        var failures = Validate((key, value), ("AllowInsecureHttp", allowInsecureHttp));

        Assert.IsEmpty(failures, "A documented form of a sign-in setting must not stop the start");
    }

    /// <summary>
    /// Verify settings that violate every rule pass while the sign-in is off
    /// </summary>
    /// <param name="authority">Provider address that is refused when the sign-in is on</param>
    [TestMethod]
    [TestCategory("AC3")]
    [TestCategory("AC5")]
    [DataRow("")]
    [DataRow("https://admin:hunter2@id.example.test")]
    [DataRow("http://id.example.test")]
    public void DockerUpdateGuardOptionsValidatorDisabledSignInIsNotValidated(string authority)
    {
        var failures = Validate(("Enabled", "false"),
                                ("Authority", authority),
                                ("ClientId", string.Empty),
                                ("ClientSecret", string.Empty),
                                ("Scopes:0", "profile"),
                                ("SessionLifetimeMinutes", "4"),
                                ("RoleClaimType", string.Empty),
                                ("ContainerActionRole", string.Empty));

        Assert.IsEmpty(failures, "Settings of a sign-in that is off must not stop the start");
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Bind and validate enabled and valid sign-in settings of which some are replaced, within otherwise valid options
    /// </summary>
    /// <param name="replacements">Keys in the section and their values</param>
    /// <returns>Reported failures</returns>
    private static string[] Validate(params (string Key, string Value)[] replacements)
    {
        var values = new Dictionary<string, string?>
                     {
                         ["DockerUpdateGuard:ConnectionString"] = "Host=database;Database=dug;Username=test;Password=test",
                         ["DockerUpdateGuard:Authentication:Enabled"] = "true",
                         ["DockerUpdateGuard:Authentication:Authority"] = "https://id.example.test/realms/home",
                         ["DockerUpdateGuard:Authentication:ClientId"] = "docker-update-guard",
                         ["DockerUpdateGuard:Authentication:ClientSecret"] = "client-credential",
                         ["DockerUpdateGuard:Authentication:Scopes:0"] = "openid",
                         ["DockerUpdateGuard:Authentication:ContainerActionRole"] = "container-operators",
                     };

        foreach (var (key, value) in replacements)
        {
            values[$"DockerUpdateGuard:Authentication:{key}"] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values)
                                                      .Build();
        var options = new DockerUpdateGuardOptions();

        configuration.GetSection(DockerUpdateGuardOptions.SectionName)
                     .Bind(options);

        var validationResult = new DockerUpdateGuardOptionsValidator(configuration).Validate(Options.DefaultName, options);

        return validationResult.Failures?.ToArray() ?? [];
    }

    #endregion // Static methods
}