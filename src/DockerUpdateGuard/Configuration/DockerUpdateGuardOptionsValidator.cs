using System.Diagnostics.CodeAnalysis;

using DockerUpdateGuard.DockerHub;
using DockerUpdateGuard.Images.Helper;

using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.Configuration;

/// <summary>
/// Validates the host configuration before startup completes
/// </summary>
public class DockerUpdateGuardOptionsValidator : IValidateOptions<DockerUpdateGuardOptions>
{
    #region Constants

    /// <summary>
    /// Key of the Portainer base URL relative to a Docker instance
    /// </summary>
    private const string PortainerBaseUrlKey = "Portainer:BaseUrl";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Configuration root
    /// </summary>
    private readonly IConfiguration _configuration;

    /// <summary>
    /// Client certificate loader
    /// </summary>
    private readonly ClientCertificateLoader _clientCertificateLoader;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="configuration">Configuration root</param>
    public DockerUpdateGuardOptionsValidator(IConfiguration configuration)
        : this(configuration, new ClientCertificateLoader())
    {
    }

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="configuration">Configuration root</param>
    /// <param name="clientCertificateLoader">Client certificate loader</param>
    public DockerUpdateGuardOptionsValidator(IConfiguration configuration, ClientCertificateLoader clientCertificateLoader)
    {
        _configuration = configuration;
        _clientCertificateLoader = clientCertificateLoader;
    }

    #endregion // Constructors

    #region Static methods

    /// <summary>
    /// Validate database options
    /// </summary>
    /// <param name="options">Database options</param>
    /// <param name="failures">Failure list</param>
    private static void ValidateDatabaseOptions(DatabaseOptions options, List<string> failures)
    {
        if (options.MaxConnectionRetryCount <= 0)
        {
            failures.Add($"'{DockerUpdateGuardOptions.SectionName}:Database:MaxConnectionRetryCount' must be greater than zero");
        }

        if (options.MaxConnectionRetryDelaySeconds <= 0)
        {
            failures.Add($"'{DockerUpdateGuardOptions.SectionName}:Database:MaxConnectionRetryDelaySeconds' must be greater than zero");
        }

        if (options.MigrationStartupTimeoutSeconds <= 0)
        {
            failures.Add($"'{DockerUpdateGuardOptions.SectionName}:Database:MigrationStartupTimeoutSeconds' must be greater than zero");
        }

        if (options.MigrationRetryDelaySeconds <= 0)
        {
            failures.Add($"'{DockerUpdateGuardOptions.SectionName}:Database:MigrationRetryDelaySeconds' must be greater than zero");
        }

        if (options.MigrationLockTimeoutSeconds <= 0)
        {
            failures.Add($"'{DockerUpdateGuardOptions.SectionName}:Database:MigrationLockTimeoutSeconds' must be greater than zero");
        }

        if (options.MigrationCommandTimeoutSeconds <= 0)
        {
            failures.Add($"'{DockerUpdateGuardOptions.SectionName}:Database:MigrationCommandTimeoutSeconds' must be greater than zero");
        }
    }

    /// <summary>
    /// Validate Docker Hub options
    /// </summary>
    /// <param name="options">Docker Hub options</param>
    /// <param name="failures">Failure list</param>
    private static void ValidateDockerHubOptions(DockerHubOptions options, List<string> failures)
    {
        if (string.IsNullOrWhiteSpace(options.Registry))
        {
            failures.Add($"'{DockerUpdateGuardOptions.SectionName}:DockerHub:Registry' must be configured");
        }
        else if (DockerHubHosts.IsDockerHubHost(options.Registry.Trim()) == false)
        {
            failures.Add($"'{DockerUpdateGuardOptions.SectionName}:DockerHub:Registry' must be a Docker Hub registry host ({string.Join(", ", DockerHubHosts.Names)})");
        }

        if (string.IsNullOrWhiteSpace(options.UserName) == false
            && RegistryReferenceValidator.IsValidNamespace(options.UserName.Trim()) == false)
        {
            failures.Add($"'{DockerUpdateGuardOptions.SectionName}:DockerHub:UserName' must be a Docker Hub user name: letters and digits, optionally separated by '.', '_' or '-'");
        }

        if (options.RequestTimeoutSeconds is <= 0 or > 300)
        {
            failures.Add($"'{DockerUpdateGuardOptions.SectionName}:DockerHub:RequestTimeoutSeconds' must be between 1 and 300");
        }

        if (options.MaxParallelRequests is <= 0 or > 32)
        {
            failures.Add($"'{DockerUpdateGuardOptions.SectionName}:DockerHub:MaxParallelRequests' must be between 1 and 32");
        }

        ValidateAbsoluteHttpUri(options.ApiBaseUrl,
                                $"{DockerUpdateGuardOptions.SectionName}:DockerHub:ApiBaseUrl",
                                failures);
    }

    /// <summary>
    /// Validate release metadata options
    /// </summary>
    /// <param name="options">Release metadata options</param>
    /// <param name="failures">Failure list</param>
    private static void ValidateReleaseMetadataOptions(ReleaseMetadataOptions options, List<string> failures)
    {
        ValidateAbsoluteHttpUri(options.DotNetBaseUrl,
                                $"{DockerUpdateGuardOptions.SectionName}:ReleaseMetadata:DotNetBaseUrl",
                                failures);
        ValidateAbsoluteHttpUri(options.NginxBaseUrl,
                                $"{DockerUpdateGuardOptions.SectionName}:ReleaseMetadata:NginxBaseUrl",
                                failures);
    }

    /// <summary>
    /// Validate that a value is an absolute http or https URI
    /// </summary>
    /// <param name="value">Value to validate</param>
    /// <param name="propertyPath">Fully qualified configuration path</param>
    /// <param name="failures">Failure list</param>
    private static void ValidateAbsoluteHttpUri(string value, string propertyPath, List<string> failures)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            failures.Add($"'{propertyPath}' must be configured");

            return;
        }

        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) == false
            || (uri.Scheme != Uri.UriSchemeHttp
                && uri.Scheme != Uri.UriSchemeHttps))
        {
            failures.Add($"'{propertyPath}' must be an absolute http or https URI");
        }
        else if (HasAtSignOutsideUserInfo(value, uri))
        {
            failures.Add(CreateAtSignFailure($"'{propertyPath}'"));
        }
    }

    /// <summary>
    /// Validate vulnerability options
    /// </summary>
    /// <param name="options">Vulnerability options</param>
    /// <param name="failures">Failure list</param>
    private static void ValidateVulnerabilityOptions(VulnerabilityOptions options, List<string> failures)
    {
        if (options.Enabled && options.Provider == VulnerabilityProviderKind.None)
        {
            failures.Add($"'{DockerUpdateGuardOptions.SectionName}:Vulnerabilities:Provider' must be configured when vulnerability refresh is enabled");
        }

        if (options.Enabled && options.Provider == VulnerabilityProviderKind.Trivy)
        {
            ValidateAbsoluteHttpUri(options.TrivyBaseUrl ?? string.Empty,
                                    $"{DockerUpdateGuardOptions.SectionName}:Vulnerabilities:TrivyBaseUrl",
                                    failures);
            ValidateTrivyRegistryCredentials(options.TrivyRegistryCredentials, failures);
        }

        if (options.RequestTimeoutSeconds is <= 0 or > 300)
        {
            failures.Add($"'{DockerUpdateGuardOptions.SectionName}:Vulnerabilities:RequestTimeoutSeconds' must be between 1 and 300");
        }

        ValidateRange(options.MaxParallelScans,
                      1,
                      8,
                      $"{DockerUpdateGuardOptions.SectionName}:Vulnerabilities:MaxParallelScans",
                      failures);
        ValidateAbsoluteHttpUri(options.DockerScoutLoginUrl,
                                $"{DockerUpdateGuardOptions.SectionName}:Vulnerabilities:DockerScoutLoginUrl",
                                failures);
        ValidateAbsoluteHttpUri(options.DockerScoutBaseUrl,
                                $"{DockerUpdateGuardOptions.SectionName}:Vulnerabilities:DockerScoutBaseUrl",
                                failures);
    }

    /// <summary>
    /// Validate the credentials of the private registries Trivy scans
    /// </summary>
    /// <param name="credentials">Configured registry credentials</param>
    /// <param name="failures">Failure list</param>
    private static void ValidateTrivyRegistryCredentials(IList<TrivyRegistryCredentialOptions> credentials, List<string> failures)
    {
        var listKey = $"{DockerUpdateGuardOptions.SectionName}:Vulnerabilities:TrivyRegistryCredentials";
        var knownRegistries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < credentials.Count; index++)
        {
            var credential = credentials[index];
            var entryKey = $"{listKey}:{index}";

            ValidateTrivyCredentialRegistry(credential.Registry, listKey, entryKey, knownRegistries, failures);

            if (string.IsNullOrWhiteSpace(credential.Username))
            {
                failures.Add($"'{entryKey}:Username' must be configured");
            }
            else if (credential.Username.Contains(':'))
            {
                failures.Add($"'{entryKey}:Username' must not contain a colon");
            }

            if (string.IsNullOrWhiteSpace(credential.Password))
            {
                failures.Add($"'{entryKey}:Password' must be configured");
            }
        }
    }

    /// <summary>
    /// Validate the registry of one Trivy registry credential; an invalid value is not repeated because it may hold credentials
    /// </summary>
    /// <param name="registry">Configured registry</param>
    /// <param name="listKey">Configuration path of the credential list</param>
    /// <param name="entryKey">Configuration path of the entry</param>
    /// <param name="knownRegistries">Registries of the earlier entries</param>
    /// <param name="failures">Failure list</param>
    private static void ValidateTrivyCredentialRegistry(string registry,
                                                        string listKey,
                                                        string entryKey,
                                                        HashSet<string> knownRegistries,
                                                        List<string> failures)
    {
        if (string.IsNullOrWhiteSpace(registry))
        {
            failures.Add($"'{entryKey}:Registry' must be configured");

            return;
        }

        var host = registry.Trim();

        if (RegistryReferenceValidator.IsValidRegistry(host) == false
            || DockerHubHosts.IsDockerHubHost(host))
        {
            failures.Add($"'{entryKey}:Registry' must be a registry host with an optional port, other than Docker Hub");
        }
        else if (knownRegistries.Add(host) == false)
        {
            failures.Add($"'{listKey}' contains duplicate registry '{host}'");
        }
    }

    /// <summary>
    /// Validate scanning options
    /// </summary>
    /// <param name="options">Scanning options</param>
    /// <param name="failures">Failure list</param>
    private static void ValidateScanningOptions(ScanningOptions options, List<string> failures)
    {
        ValidateRange(options.DiscoveryIntervalMinutes,
                      1,
                      1440,
                      $"{DockerUpdateGuardOptions.SectionName}:Scanning:DiscoveryIntervalMinutes",
                      failures);
        ValidateRange(options.OwnImageBaseScanIntervalMinutes,
                      1,
                      10080,
                      $"{DockerUpdateGuardOptions.SectionName}:Scanning:OwnImageBaseScanIntervalMinutes",
                      failures);
        ValidateRange(options.DockerHubRequestLimitWindowHours,
                      1,
                      168,
                      $"{DockerUpdateGuardOptions.SectionName}:Scanning:DockerHubRequestLimitWindowHours",
                      failures);
        ValidateRange(options.DockerHubRequestLimitPerWindow,
                      1,
                      100000,
                      $"{DockerUpdateGuardOptions.SectionName}:Scanning:DockerHubRequestLimitPerWindow",
                      failures);
        ValidateRange(options.DockerHubReservedManualRequestsPerWindow,
                      0,
                      100000,
                      $"{DockerUpdateGuardOptions.SectionName}:Scanning:DockerHubReservedManualRequestsPerWindow",
                      failures);

        if (options.DockerHubReservedManualRequestsPerWindow >= options.DockerHubRequestLimitPerWindow)
        {
            failures.Add($"'{DockerUpdateGuardOptions.SectionName}:Scanning:DockerHubReservedManualRequestsPerWindow' must be smaller than DockerHubRequestLimitPerWindow");
        }

        ValidateScanningIntervalOptions(options, failures);
    }

    /// <summary>
    /// Validate the remaining scanning options after the Docker Hub request limits
    /// </summary>
    /// <param name="options">Scanning options</param>
    /// <param name="failures">Failure list</param>
    private static void ValidateScanningIntervalOptions(ScanningOptions options, List<string> failures)
    {
        ValidateRange(options.DockerHubAccountDiscoveryIntervalMinutes,
                      1,
                      10080,
                      $"{DockerUpdateGuardOptions.SectionName}:Scanning:DockerHubAccountDiscoveryIntervalMinutes",
                      failures);
        ValidateRange(options.RuntimeImageUpdateScanIntervalMinutes,
                      1,
                      1440,
                      $"{DockerUpdateGuardOptions.SectionName}:Scanning:RuntimeImageUpdateScanIntervalMinutes",
                      failures);
        ValidateRange(options.ResourceStatisticsIntervalMinutes,
                      1,
                      1440,
                      $"{DockerUpdateGuardOptions.SectionName}:Scanning:ResourceStatisticsIntervalMinutes",
                      failures);
        ValidateRange(options.VulnerabilityRefreshIntervalMinutes,
                      1,
                      10080,
                      $"{DockerUpdateGuardOptions.SectionName}:Scanning:VulnerabilityRefreshIntervalMinutes",
                      failures);
        ValidateRange(options.CleanupIntervalMinutes,
                      1,
                      10080,
                      $"{DockerUpdateGuardOptions.SectionName}:Scanning:CleanupIntervalMinutes",
                      failures);
        ValidateRange(options.RetryCount,
                      0,
                      10,
                      $"{DockerUpdateGuardOptions.SectionName}:Scanning:RetryCount",
                      failures);
        ValidateRange(options.RetainScanRunsDays,
                      1,
                      3650,
                      $"{DockerUpdateGuardOptions.SectionName}:Scanning:RetainScanRunsDays",
                      failures);
        ValidateRange(options.MajorUpgradeMinimumAgeDays,
                      0,
                      3650,
                      $"{DockerUpdateGuardOptions.SectionName}:Scanning:MajorUpgradeMinimumAgeDays",
                      failures);
        ValidateRange(options.MajorUpgradeMinimumReleaseCount,
                      0,
                      100,
                      $"{DockerUpdateGuardOptions.SectionName}:Scanning:MajorUpgradeMinimumReleaseCount",
                      failures);
    }

    /// <summary>
    /// Validate the forwarded headers settings; an invalid value is not repeated, and only the need for a trusted sender depends on the switch
    /// </summary>
    /// <param name="options">Forwarded headers settings</param>
    /// <param name="failures">Failure list</param>
    private static void ValidateForwardedHeaderOptions(ForwardedHeaderTrustOptions options, List<string> failures)
    {
        const string sectionKey = $"{DockerUpdateGuardOptions.SectionName}:ForwardedHeaders";

        if (options.Enabled
            && options.KnownProxies.Count == 0
            && options.KnownNetworks.Count == 0)
        {
            failures.Add($"'{sectionKey}:KnownProxies' or '{sectionKey}:KnownNetworks' must be configured when forwarded headers are enabled");
        }

        ValidateEntries(options.KnownProxies,
                        entry => ForwardedHeaderEntryParser.TryParseAddress(entry, out _),
                        $"{sectionKey}:KnownProxies",
                        "must be an IP address",
                        failures);
        ValidateEntries(options.KnownNetworks,
                        entry => ForwardedHeaderEntryParser.TryParseNetwork(entry, out _),
                        $"{sectionKey}:KnownNetworks",
                        "must be a network in CIDR notation without host bits",
                        failures);
        ValidateRange(options.ForwardLimit,
                      1,
                      10,
                      $"{sectionKey}:ForwardLimit",
                      failures);
        ValidateEntries(options.AllowedHosts,
                        ForwardedHeaderEntryParser.IsSingleHost,
                        $"{sectionKey}:AllowedHosts",
                        "must name a host without scheme, port or path",
                        failures);
    }

    /// <summary>
    /// Validate the sign-in settings; they are only checked when the sign-in is enabled, and an invalid value is not repeated
    /// </summary>
    /// <param name="options">Sign-in settings</param>
    /// <param name="failures">Failure list</param>
    private static void ValidateSignInOptions(SignInOptions options, List<string> failures)
    {
        const string sectionKey = $"{DockerUpdateGuardOptions.SectionName}:Authentication";

        if (options.Enabled == false)
        {
            return;
        }

        ValidateAuthority(options, sectionKey, failures);
        ValidateRequiredSignInValue(options.ClientId, $"{sectionKey}:ClientId", failures);
        ValidateRequiredSignInValue(options.ClientSecret, $"{sectionKey}:ClientSecret", failures);

        if (options.Scopes.Contains("openid") == false)
        {
            failures.Add($"'{sectionKey}:Scopes' must contain 'openid'");
        }

        ValidateRange(options.SessionLifetimeMinutes,
                      5,
                      43200,
                      $"{sectionKey}:SessionLifetimeMinutes",
                      failures);
        ValidateRequiredSignInValue(options.RoleClaimType, $"{sectionKey}:RoleClaimType", failures);
        ValidateRequiredSignInValue(options.ContainerActionRole, $"{sectionKey}:ContainerActionRole", failures);
    }

    /// <summary>
    /// Validate that a value the sign-in needs is configured
    /// </summary>
    /// <param name="value">Value to validate</param>
    /// <param name="propertyPath">Fully qualified configuration path</param>
    /// <param name="failures">Failure list</param>
    /// <returns>True when the value is configured</returns>
    private static bool ValidateRequiredSignInValue(string value, string propertyPath, List<string> failures)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            failures.Add($"'{propertyPath}' must be configured when authentication is enabled");

            return false;
        }

        return true;
    }

    /// <summary>
    /// Validate the provider address: its form first, then its scheme
    /// </summary>
    /// <param name="options">Sign-in settings</param>
    /// <param name="sectionKey">Configuration path of the section</param>
    /// <param name="failures">Failure list</param>
    private static void ValidateAuthority(SignInOptions options, string sectionKey, List<string> failures)
    {
        var propertyPath = $"{sectionKey}:Authority";

        if (ValidateRequiredSignInValue(options.Authority, propertyPath, failures) == false)
        {
            return;
        }

        if (TryParseAuthority(options.Authority, out var authority) == false)
        {
            failures.Add($"'{propertyPath}' must be an absolute URL without user info, query or fragment");
        }
        else if (authority.Scheme != Uri.UriSchemeHttps
                 && (authority.Scheme != Uri.UriSchemeHttp || options.AllowInsecureHttp == false))
        {
            failures.Add($"'{propertyPath}' must use https, or http when '{sectionKey}:AllowInsecureHttp' is set");
        }
    }

    /// <summary>
    /// Parse a provider address; the raw text is checked because the parser would repair or hide some of the refused forms
    /// </summary>
    /// <param name="value">Configured value</param>
    /// <param name="authority">Parsed address</param>
    /// <returns>True when the value is an absolute URL with a host and without user info, query or fragment</returns>
    private static bool TryParseAuthority(string value, [NotNullWhen(true)] out Uri? authority)
    {
        authority = null;

        if (value.Any(character => character is '@' or '?' or '#' or '\\'
                                   || char.IsWhiteSpace(character)
                                   || char.IsControl(character)))
        {
            return false;
        }

        return Uri.TryCreate(value, UriKind.Absolute, out authority)
               && value.StartsWith($"{authority.Scheme}{Uri.SchemeDelimiter}", StringComparison.OrdinalIgnoreCase)
               && string.IsNullOrEmpty(authority.Host) == false;
    }

    /// <summary>
    /// Validate each entry of a list and name an invalid one by its position
    /// </summary>
    /// <param name="entries">Configured entries</param>
    /// <param name="isValid">Check of one entry</param>
    /// <param name="listKey">Configuration path of the list</param>
    /// <param name="requirement">Requirement an invalid entry misses</param>
    /// <param name="failures">Failure list</param>
    private static void ValidateEntries(IList<string> entries,
                                        Func<string, bool> isValid,
                                        string listKey,
                                        string requirement,
                                        List<string> failures)
    {
        for (var index = 0; index < entries.Count; index++)
        {
            if (isValid(entries[index]) == false)
            {
                failures.Add($"'{listKey}:{index}' {requirement}");
            }
        }
    }

    /// <summary>
    /// Validate that a value falls within an inclusive range
    /// </summary>
    /// <param name="value">Value to validate</param>
    /// <param name="minimum">Inclusive minimum</param>
    /// <param name="maximum">Inclusive maximum</param>
    /// <param name="propertyPath">Fully qualified configuration path</param>
    /// <param name="failures">Failure list</param>
    private static void ValidateRange(int value, int minimum, int maximum, string propertyPath, List<string> failures)
    {
        if (value < minimum || value > maximum)
        {
            failures.Add($"'{propertyPath}' must be between {minimum} and {maximum}");
        }
    }

    /// <summary>
    /// Validate a single Docker instance
    /// </summary>
    /// <param name="instance">Docker instance</param>
    /// <param name="failures">Failure list</param>
    private static void ValidateDockerInstance(DockerInstanceOptions instance, List<string> failures)
    {
        if (string.IsNullOrWhiteSpace(instance.BaseUrl))
        {
            failures.Add($"{DescribeInstanceKey(instance.Name, "BaseUrl")} must be configured");
        }
        else if (TryValidateDockerUri(instance.BaseUrl, out var dockerUri) == false)
        {
            failures.Add($"{DescribeInstanceKey(instance.Name, "BaseUrl")} must use http, https, tcp, unix or npipe");
        }
        else if (HasAtSignOutsideUserInfo(instance.BaseUrl, dockerUri))
        {
            failures.Add(CreateAtSignFailure(DescribeInstanceKey(instance.Name, "BaseUrl")));
        }

        if (instance.RequestTimeoutSeconds is <= 0 or > 300)
        {
            failures.Add($"{DescribeInstanceKey(instance.Name, "RequestTimeoutSeconds")} must be between 1 and 300");
        }

        if (instance.Portainer.Enabled)
        {
            ValidatePortainerOptions(instance.Name, instance.Portainer, failures);
        }
    }

    /// <summary>
    /// Validate the Portainer configuration of a Docker instance
    /// </summary>
    /// <param name="instanceName">Owning Docker instance name</param>
    /// <param name="portainer">Portainer options</param>
    /// <param name="failures">Failure list</param>
    private static void ValidatePortainerOptions(string instanceName, PortainerOptions portainer, List<string> failures)
    {
        if (string.IsNullOrWhiteSpace(portainer.BaseUrl))
        {
            failures.Add($"{DescribeInstanceKey(instanceName, PortainerBaseUrlKey)} must be configured when Portainer is enabled");
        }
        else if (Uri.TryCreate(portainer.BaseUrl, UriKind.Absolute, out var portainerUri) == false
                 || (portainerUri.Scheme != Uri.UriSchemeHttp
                     && portainerUri.Scheme != Uri.UriSchemeHttps))
        {
            failures.Add($"{DescribeInstanceKey(instanceName, PortainerBaseUrlKey)} must be an absolute http or https URI");
        }
        else if (HasAtSignOutsideUserInfo(portainer.BaseUrl, portainerUri))
        {
            failures.Add(CreateAtSignFailure(DescribeInstanceKey(instanceName, PortainerBaseUrlKey)));
        }
        else if (portainerUri.Scheme == Uri.UriSchemeHttp && portainer.AllowInsecureHttp == false)
        {
            failures.Add($"{DescribeInstanceKey(instanceName, PortainerBaseUrlKey)} uses plaintext HTTP; API keys, passwords and tokens will be transmitted unencrypted — set {DescribeInstanceKey(instanceName, "Portainer:AllowInsecureHttp")} to true to explicitly allow it");
        }

        var hasApiToken = string.IsNullOrWhiteSpace(portainer.ApiToken) == false;
        var hasUsernamePassword = string.IsNullOrWhiteSpace(portainer.Username) == false
                                  && string.IsNullOrWhiteSpace(portainer.Password) == false;

        if (hasApiToken == false && hasUsernamePassword == false)
        {
            failures.Add($"{DescribeInstanceKey(instanceName, "Portainer")} must have either ApiToken or Username+Password configured");
        }

        if (portainer.RequestTimeoutSeconds is <= 0 or > 300)
        {
            failures.Add($"{DescribeInstanceKey(instanceName, "Portainer:RequestTimeoutSeconds")} must be between 1 and 300");
        }
    }

    /// <summary>
    /// Validate a Docker endpoint URI candidate
    /// </summary>
    /// <param name="value">Endpoint value</param>
    /// <param name="uri">Parsed endpoint</param>
    /// <returns>True when valid</returns>
    private static bool TryValidateDockerUri(string value, [NotNullWhen(true)] out Uri? uri)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out uri) == false)
        {
            return false;
        }

        return uri.Scheme == Uri.UriSchemeHttp
               || uri.Scheme == Uri.UriSchemeHttps
               || uri.Scheme == "tcp"
               || uri.Scheme == "unix"
               || uri.Scheme == "npipe";
    }

    /// <summary>
    /// Check whether an already parsed absolute URI value contains an '@' that is not the separator of a non-empty user info
    /// </summary>
    /// <param name="value">Configured value</param>
    /// <param name="uri">Parsed value</param>
    /// <returns>True when the value has an '@' outside its user info</returns>
    private static bool HasAtSignOutsideUserInfo(string value, Uri uri)
    {
        return value.Contains('@')
               && (value.IndexOf('@') != value.LastIndexOf('@')
                   || string.IsNullOrEmpty(uri.UserInfo));
    }

    /// <summary>
    /// Create the failure text for a value with an '@' outside its user info
    /// </summary>
    /// <param name="subject">Quoted subject the failure names</param>
    /// <returns>Failure text</returns>
    private static string CreateAtSignFailure(string subject)
    {
        return $"{subject} has an '@' that does not end its user info; percent-encode '@', '#', '?' and '/' in a user name or password";
    }

    /// <summary>
    /// Describe a key inside a Docker instance relative to that instance
    /// </summary>
    /// <param name="instanceName">Docker instance name as configured</param>
    /// <param name="relativeKey">Key relative to the Docker instance entry</param>
    /// <returns>Quoted key with the instance it belongs to</returns>
    private static string DescribeInstanceKey(string instanceName, string relativeKey)
    {
        return $"'{relativeKey}' of Docker instance '{instanceName}'";
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Validate Docker instances
    /// </summary>
    /// <param name="instances">Configured instances</param>
    /// <param name="failures">Failure list</param>
    private void ValidateDockerInstances(IEnumerable<DockerInstanceOptions> instances, List<string> failures)
    {
        var knownNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var instance in instances)
        {
            if (string.IsNullOrWhiteSpace(instance.Name))
            {
                failures.Add($"'Name' must be configured for every entry of '{DockerUpdateGuardOptions.SectionName}:DockerInstances'");

                continue;
            }

            if (knownNames.Add(instance.Name.Trim()) == false)
            {
                failures.Add($"'{DockerUpdateGuardOptions.SectionName}:DockerInstances' contains duplicate instance name '{instance.Name}'");
            }

            ValidateDockerInstance(instance, failures);
            ValidateCertificatePath(instance, failures);
        }
    }

    /// <summary>
    /// Validate the client certificate path of a Docker instance
    /// </summary>
    /// <param name="instance">Docker instance</param>
    /// <param name="failures">Failure list</param>
    private void ValidateCertificatePath(DockerInstanceOptions instance, List<string> failures)
    {
        if (instance.Enabled == false
            || string.IsNullOrWhiteSpace(instance.CertificatePath))
        {
            return;
        }

        var status = _clientCertificateLoader.TryLoad(instance.CertificatePath, out var certificate);

        certificate?.Dispose();

        if (status is ClientCertificateLoadStatus.Loaded or ClientCertificateLoadStatus.NotSet)
        {
            return;
        }

        failures.Add($"{DescribeInstanceKey(instance.Name, "CertificatePath")} names an unusable client certificate '{instance.CertificatePath}': {ClientCertificateLoader.DescribeFailure(status)}");
    }

    #endregion // Methods

    #region IValidateOptions

    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, DockerUpdateGuardOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();
        var connectionString = DockerUpdateGuardConnectionStringResolver.ResolveConnectionString(options, _configuration);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            failures.Add($"'{DockerUpdateGuardOptions.SectionName}:ConnectionString' or 'ConnectionStrings:{options.ConnectionStringName}' must be configured");
        }

        ValidateDatabaseOptions(options.Database, failures);
        ValidateDockerHubOptions(options.DockerHub, failures);
        ValidateReleaseMetadataOptions(options.ReleaseMetadata, failures);
        ValidateVulnerabilityOptions(options.Vulnerabilities, failures);
        ValidateScanningOptions(options.Scanning, failures);
        ValidateDockerInstances(options.DockerInstances, failures);
        ValidateForwardedHeaderOptions(options.ForwardedHeaders, failures);
        ValidateSignInOptions(options.Authentication, failures);

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    #endregion // IValidateOptions
}