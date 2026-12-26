using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for options validation and connection string resolution
/// </summary>
[TestClass]
public class DockerUpdateGuardOptionsValidatorTests
{
    #region Methods

    /// <summary>
    /// Verify inline connection strings take precedence over named entries
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardConnectionStringResolverInlineConnectionStringWins()
    {
        var configuration = CreateConfiguration(new Dictionary<string, string?>
                                                {
                                                    ["ConnectionStrings:DockerUpdateGuard"] = "Host=fallback;Database=dug",
                                                });
        var options = CreateValidOptions();

        options.ConnectionString = " Host=inline;Database=dug; ";

        var resolvedConnectionString = DockerUpdateGuardConnectionStringResolver.ResolveConnectionString(options, configuration);

        Assert.AreEqual("Host=inline;Database=dug;",
                        resolvedConnectionString,
                        "Inline connection strings must be trimmed and preferred over named connection string entries");
    }

    /// <summary>
    /// Verify valid options pass the custom validator
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorValidOptionsReturnSuccess()
    {
        var configuration = CreateConfiguration(new Dictionary<string, string?>
                                                {
                                                    ["ConnectionStrings:DockerUpdateGuard"] = "Host=database;Database=dug",
                                                });
        var validator = new DockerUpdateGuardOptionsValidator(configuration);

        var validationResult = validator.Validate(Options.DefaultName, CreateValidOptions());

        Assert.IsFalse(validationResult.Failed, "A fully configured option set must pass validation");
    }

    /// <summary>
    /// Verify invalid host options return the relevant failures
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorInvalidConfigurationReturnsRelevantFailures()
    {
        var configuration = CreateConfiguration([]);
        var validator = new DockerUpdateGuardOptionsValidator(configuration);
        var options = CreateValidOptions();

        options.DockerHub.RequestTimeoutSeconds = 0;
        options.Database.MigrationStartupTimeoutSeconds = 0;
        options.Vulnerabilities.Enabled = true;
        options.Scanning.CleanupIntervalMinutes = 0;
        options.Scanning.DockerHubAccountDiscoveryIntervalMinutes = 0;
        options.Scanning.DockerHubReservedManualRequestsPerWindow = options.Scanning.DockerHubRequestLimitPerWindow;
        options.Scanning.MajorUpgradeMinimumAgeDays = -1;
        options.Scanning.MajorUpgradeMinimumReleaseCount = -1;
        options.DockerInstances = [
                                      new DockerInstanceOptions
                                      {
                                          Name = "Production",
                                          BaseUrl = "ftp://docker.example.test",
                                          RequestTimeoutSeconds = 0,
                                          Portainer = new PortainerOptions
                                                      {
                                                          Enabled = true,
                                                          BaseUrl = "not-a-valid-uri",
                                                      }
                                      },
                                      new DockerInstanceOptions
                                      {
                                          Name = "Production",
                                          BaseUrl = string.Empty
                                      },
                                  ];

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.IsTrue(validationResult.Failed, "Invalid host options must fail validation");
        Assert.Contains(message => message.Contains("ConnectionString", StringComparison.Ordinal),
                        failures,
                        "Missing connection string configuration must be reported");
        Assert.Contains(message => message.Contains("DockerHub:RequestTimeoutSeconds", StringComparison.Ordinal),
                        failures,
                        "An invalid Docker Hub timeout must be reported");
        Assert.Contains(message => message.Contains("Database:MigrationStartupTimeoutSeconds", StringComparison.Ordinal),
                        failures,
                        "An invalid database migration startup timeout must be reported");
        Assert.Contains(message => message.Contains("Vulnerabilities:Provider", StringComparison.Ordinal),
                        failures,
                        "An enabled vulnerability refresh without a provider must be reported");
        Assert.Contains(message => message.Contains("Scanning:CleanupIntervalMinutes", StringComparison.Ordinal),
                        failures,
                        "An invalid cleanup interval must be reported");
        Assert.Contains(message => message.Contains("Scanning:DockerHubAccountDiscoveryIntervalMinutes", StringComparison.Ordinal),
                        failures,
                        "An invalid Docker Hub account discovery interval must be reported");
        Assert.Contains(message => message.Contains("Scanning:DockerHubReservedManualRequestsPerWindow", StringComparison.Ordinal),
                        failures,
                        "An invalid manual Docker Hub request reserve must be reported");
        Assert.Contains(message => message.Contains("Scanning:MajorUpgradeMinimumAgeDays", StringComparison.Ordinal),
                        failures,
                        "An invalid major upgrade waiting period must be reported");
        Assert.Contains(message => message.Contains("Scanning:MajorUpgradeMinimumReleaseCount", StringComparison.Ordinal),
                        failures,
                        "An invalid major upgrade release requirement must be reported");
        Assert.Contains(message => message.Contains("duplicate instance name", StringComparison.OrdinalIgnoreCase),
                        failures,
                        "Duplicate Docker instance names must be reported");
        Assert.Contains("'BaseUrl' of Docker instance 'Production' must use http, https, tcp, unix or npipe",
                        failures,
                        "Unsupported Docker endpoint schemes must be reported");
        Assert.Contains("'Portainer:BaseUrl' of Docker instance 'Production' must be an absolute http or https URI",
                        failures,
                        "Invalid Portainer endpoints must be reported");
        Assert.Contains("'Portainer' of Docker instance 'Production' must have either ApiToken or Username+Password configured",
                        failures,
                        "Missing Portainer authentication credentials must be reported");
    }

    /// <summary>
    /// Verify invalid upstream feed base addresses are reported
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorInvalidFeedBaseUrlsReturnRelevantFailures()
    {
        var configuration = CreateConfiguration(new Dictionary<string, string?>
                                                {
                                                    ["ConnectionStrings:DockerUpdateGuard"] = "Host=database;Database=dug",
                                                });
        var validator = new DockerUpdateGuardOptionsValidator(configuration);
        var options = CreateValidOptions();

        options.DockerHub.ApiBaseUrl = "not-a-valid-uri";
        options.ReleaseMetadata.DotNetBaseUrl = "ftp://dotnetcli.example.test/";
        options.ReleaseMetadata.NginxBaseUrl = string.Empty;

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.IsTrue(validationResult.Failed, "Invalid upstream feed base addresses must fail validation");
        Assert.Contains(message => message.Contains("DockerHub:ApiBaseUrl' must be an absolute http or https URI", StringComparison.Ordinal),
                        failures,
                        "A malformed Docker Hub API base address must be reported");
        Assert.Contains(message => message.Contains("ReleaseMetadata:DotNetBaseUrl' must be an absolute http or https URI", StringComparison.Ordinal),
                        failures,
                        "A non-http .NET release metadata base address must be reported");
        Assert.Contains(message => message.Contains("ReleaseMetadata:NginxBaseUrl' must be configured", StringComparison.Ordinal),
                        failures,
                        "A missing nginx release feed base address must be reported");
    }

    /// <summary>
    /// Verify a malformed Trivy base URL is reported when the Trivy provider is selected
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorInvalidTrivyBaseUrlReturnsFailure()
    {
        var configuration = CreateConfiguration(new Dictionary<string, string?>
                                                {
                                                    ["ConnectionStrings:DockerUpdateGuard"] = "Host=database;Database=dug",
                                                });
        var validator = new DockerUpdateGuardOptionsValidator(configuration);
        var options = CreateValidOptions();

        options.Vulnerabilities.Enabled = true;
        options.Vulnerabilities.Provider = VulnerabilityProviderKind.Trivy;
        options.Vulnerabilities.TrivyBaseUrl = "not-a-valid-uri";

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.IsTrue(validationResult.Failed, "A malformed Trivy base URL must fail validation");
        Assert.Contains(message => message.Contains("Vulnerabilities:TrivyBaseUrl' must be an absolute http or https URI", StringComparison.Ordinal),
                        failures,
                        "A malformed Trivy base URL must be reported");
    }

    /// <summary>
    /// Verify a missing Trivy base URL is reported when the Trivy provider is selected
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorMissingTrivyBaseUrlReturnsFailure()
    {
        var configuration = CreateConfiguration(new Dictionary<string, string?>
                                                {
                                                    ["ConnectionStrings:DockerUpdateGuard"] = "Host=database;Database=dug",
                                                });
        var validator = new DockerUpdateGuardOptionsValidator(configuration);
        var options = CreateValidOptions();

        options.Vulnerabilities.Enabled = true;
        options.Vulnerabilities.Provider = VulnerabilityProviderKind.Trivy;
        options.Vulnerabilities.TrivyBaseUrl = null;

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.IsTrue(validationResult.Failed, "A missing Trivy base URL must fail validation");
        Assert.Contains(message => message.Contains("Vulnerabilities:TrivyBaseUrl' must be configured", StringComparison.Ordinal),
                        failures,
                        "A missing Trivy base URL must be reported");
    }

    /// <summary>
    /// Verify a valid Trivy base URL passes validation when the Trivy provider is selected
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorValidTrivyBaseUrlReturnsSuccess()
    {
        var configuration = CreateConfiguration(new Dictionary<string, string?>
                                                {
                                                    ["ConnectionStrings:DockerUpdateGuard"] = "Host=database;Database=dug",
                                                });
        var validator = new DockerUpdateGuardOptionsValidator(configuration);
        var options = CreateValidOptions();

        options.Vulnerabilities.Enabled = true;
        options.Vulnerabilities.Provider = VulnerabilityProviderKind.Trivy;
        options.Vulnerabilities.TrivyBaseUrl = "http://trivy.local:4954";

        var validationResult = validator.Validate(Options.DefaultName, options);

        Assert.IsFalse(validationResult.Failed, "A valid Trivy base URL must pass validation");
    }

    /// <summary>
    /// Verify out-of-range upper bound values are reported individually
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorOutOfRangeUpperBoundsReturnsFailures()
    {
        var configuration = CreateConfiguration(new Dictionary<string, string?>
                                                {
                                                    ["ConnectionStrings:DockerUpdateGuard"] = "Host=database;Database=dug",
                                                });
        var validator = new DockerUpdateGuardOptionsValidator(configuration);
        var options = CreateValidOptions();

        options.DockerHub.RequestTimeoutSeconds = 301;
        options.DockerHub.MaxParallelRequests = 33;
        options.Vulnerabilities.RequestTimeoutSeconds = 301;
        options.Vulnerabilities.MaxParallelScans = 9;
        options.Scanning.DiscoveryIntervalMinutes = 1441;
        options.Scanning.OwnImageBaseScanIntervalMinutes = 10081;
        options.Scanning.DockerHubRequestLimitWindowHours = 169;
        options.Scanning.DockerHubRequestLimitPerWindow = 100001;
        options.Scanning.DockerHubReservedManualRequestsPerWindow = 100001;
        options.Scanning.DockerHubAccountDiscoveryIntervalMinutes = 10081;
        options.Scanning.RuntimeImageUpdateScanIntervalMinutes = 1441;
        options.Scanning.ResourceStatisticsIntervalMinutes = 1441;
        options.Scanning.VulnerabilityRefreshIntervalMinutes = 10081;
        options.Scanning.CleanupIntervalMinutes = 10081;
        options.Scanning.RetryCount = 11;
        options.Scanning.RetainScanRunsDays = 3651;
        options.DockerInstances = [
                                      new DockerInstanceOptions
                                      {
                                          Name = "Production",
                                          BaseUrl = "unix:///var/run/docker.sock",
                                          RequestTimeoutSeconds = 301,
                                          Portainer = new PortainerOptions
                                                      {
                                                          Enabled = true,
                                                          BaseUrl = "https://portainer.local",
                                                          ApiToken = "api-token",
                                                          RequestTimeoutSeconds = 301,
                                                      }
                                      },
                                  ];

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.IsTrue(validationResult.Failed, "Values above the documented upper bounds must fail validation");
        Assert.Contains(message => message.Contains("DockerHub:RequestTimeoutSeconds", StringComparison.Ordinal),
                        failures,
                        "A Docker Hub timeout above the upper bound must be reported");
        Assert.Contains(message => message.Contains("DockerHub:MaxParallelRequests", StringComparison.Ordinal),
                        failures,
                        "A Docker Hub parallelism above the upper bound must be reported");
        Assert.Contains(message => message.Contains("Vulnerabilities:RequestTimeoutSeconds", StringComparison.Ordinal),
                        failures,
                        "A vulnerability timeout above the upper bound must be reported");
        Assert.Contains(message => message.Contains("Vulnerabilities:MaxParallelScans", StringComparison.Ordinal),
                        failures,
                        "A vulnerability scan parallelism above the upper bound must be reported");
        Assert.Contains(message => message.Contains("Scanning:DiscoveryIntervalMinutes", StringComparison.Ordinal),
                        failures,
                        "A discovery interval above the upper bound must be reported");
        Assert.Contains(message => message.Contains("Scanning:OwnImageBaseScanIntervalMinutes", StringComparison.Ordinal),
                        failures,
                        "An own-image scan interval above the upper bound must be reported");
        Assert.Contains(message => message.Contains("Scanning:DockerHubRequestLimitWindowHours", StringComparison.Ordinal),
                        failures,
                        "A Docker Hub quota window above the upper bound must be reported");
        Assert.Contains(message => message.Contains("Scanning:DockerHubRequestLimitPerWindow", StringComparison.Ordinal),
                        failures,
                        "A Docker Hub quota above the upper bound must be reported");
        Assert.Contains(message => message.Contains("Scanning:DockerHubReservedManualRequestsPerWindow", StringComparison.Ordinal),
                        failures,
                        "A manual Docker Hub request reserve above the upper bound must be reported");
        Assert.Contains(message => message.Contains("Scanning:DockerHubAccountDiscoveryIntervalMinutes", StringComparison.Ordinal),
                        failures,
                        "A Docker Hub account discovery interval above the upper bound must be reported");
        Assert.Contains(message => message.Contains("Scanning:RuntimeImageUpdateScanIntervalMinutes", StringComparison.Ordinal),
                        failures,
                        "A runtime scan interval above the upper bound must be reported");
        Assert.Contains(message => message.Contains("Scanning:ResourceStatisticsIntervalMinutes", StringComparison.Ordinal),
                        failures,
                        "A resource statistics interval above the upper bound must be reported");
        Assert.Contains(message => message.Contains("Scanning:VulnerabilityRefreshIntervalMinutes", StringComparison.Ordinal),
                        failures,
                        "A vulnerability refresh interval above the upper bound must be reported");
        Assert.Contains(message => message.Contains("Scanning:CleanupIntervalMinutes", StringComparison.Ordinal),
                        failures,
                        "A cleanup interval above the upper bound must be reported");
        Assert.Contains(message => message.Contains("Scanning:RetryCount", StringComparison.Ordinal),
                        failures,
                        "A retry count above the upper bound must be reported");
        Assert.Contains(message => message.Contains("Scanning:RetainScanRunsDays", StringComparison.Ordinal),
                        failures,
                        "A scan retention period above the upper bound must be reported");
        Assert.Contains("'RequestTimeoutSeconds' of Docker instance 'Production' must be between 1 and 300",
                        failures,
                        "A Docker instance timeout above the upper bound must be reported");
        Assert.Contains("'Portainer:RequestTimeoutSeconds' of Docker instance 'Production' must be between 1 and 300",
                        failures,
                        "A Portainer timeout above the upper bound must be reported");
    }

    /// <summary>
    /// Verify invalid database resilience options are reported individually
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorInvalidDatabaseOptionsReturnsFailures()
    {
        var configuration = CreateConfiguration(new Dictionary<string, string?>
                                                {
                                                    ["ConnectionStrings:DockerUpdateGuard"] = "Host=database;Database=dug",
                                                });
        var validator = new DockerUpdateGuardOptionsValidator(configuration);
        var options = CreateValidOptions();

        options.Database.MaxConnectionRetryCount = 0;
        options.Database.MaxConnectionRetryDelaySeconds = 0;
        options.Database.MigrationStartupTimeoutSeconds = 0;
        options.Database.MigrationRetryDelaySeconds = 0;

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.IsTrue(validationResult.Failed, "Invalid database options must fail validation");
        Assert.Contains(message => message.Contains("Database:MaxConnectionRetryCount", StringComparison.Ordinal),
                        failures,
                        "An invalid maximum connection retry count must be reported");
        Assert.Contains(message => message.Contains("Database:MaxConnectionRetryDelaySeconds", StringComparison.Ordinal),
                        failures,
                        "An invalid maximum connection retry delay must be reported");
        Assert.Contains(message => message.Contains("Database:MigrationStartupTimeoutSeconds", StringComparison.Ordinal),
                        failures,
                        "An invalid migration startup timeout must be reported");
        Assert.Contains(message => message.Contains("Database:MigrationRetryDelaySeconds", StringComparison.Ordinal),
                        failures,
                        "An invalid migration retry delay must be reported");
    }

    /// <summary>
    /// Verify a migration lock timeout that is not positive is reported
    /// </summary>
    /// <param name="timeoutSeconds">Invalid timeout</param>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow(0)]
    [DataRow(-1)]
    public void DockerUpdateGuardOptionsValidatorMigrationLockTimeoutSecondsNotPositiveFails(int timeoutSeconds)
    {
        var configuration = CreateConfiguration(new Dictionary<string, string?>
                                                {
                                                    ["ConnectionStrings:DockerUpdateGuard"] = "Host=database;Database=dug",
                                                });
        var validator = new DockerUpdateGuardOptionsValidator(configuration);
        var options = CreateValidOptions();

        options.Database.MigrationLockTimeoutSeconds = timeoutSeconds;

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.IsTrue(validationResult.Failed, "A migration lock timeout that is not positive must fail validation");
        Assert.Contains("'DockerUpdateGuard:Database:MigrationLockTimeoutSeconds' must be greater than zero",
                        failures,
                        "The failure must name the key and the rule");
    }

    /// <summary>
    /// Verify the default migration lock timeout is 900 seconds and valid
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void DockerUpdateGuardOptionsValidatorMigrationLockTimeoutSecondsDefaultIsValid()
    {
        var configuration = CreateConfiguration(new Dictionary<string, string?>
                                                {
                                                    ["ConnectionStrings:DockerUpdateGuard"] = "Host=database;Database=dug",
                                                });
        var validator = new DockerUpdateGuardOptionsValidator(configuration);
        var options = CreateValidOptions();

        var validationResult = validator.Validate(Options.DefaultName, options);

        Assert.AreEqual(900, new DatabaseOptions().MigrationLockTimeoutSeconds, "The migration lock timeout must default to 900 seconds");
        Assert.IsFalse(validationResult.Failed, "The default migration lock timeout must validate");
    }

    /// <summary>
    /// Verify a migration command timeout that is not positive is reported
    /// </summary>
    /// <param name="timeoutSeconds">Invalid timeout</param>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow(0)]
    [DataRow(-1)]
    public void DockerUpdateGuardOptionsValidatorMigrationCommandTimeoutSecondsNotPositiveFails(int timeoutSeconds)
    {
        var configuration = CreateConfiguration(new Dictionary<string, string?>
                                                {
                                                    ["ConnectionStrings:DockerUpdateGuard"] = "Host=database;Database=dug",
                                                });
        var validator = new DockerUpdateGuardOptionsValidator(configuration);
        var options = CreateValidOptions();

        options.Database.MigrationCommandTimeoutSeconds = timeoutSeconds;

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.IsTrue(validationResult.Failed, "A migration command timeout that is not positive must fail validation");
        Assert.Contains("'DockerUpdateGuard:Database:MigrationCommandTimeoutSeconds' must be greater than zero",
                        failures,
                        "The failure must name the key and the rule");
    }

    /// <summary>
    /// Verify the default migration command timeout is 900 seconds and valid
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void DockerUpdateGuardOptionsValidatorMigrationCommandTimeoutSecondsDefaultIsValid()
    {
        var configuration = CreateConfiguration(new Dictionary<string, string?>
                                                {
                                                    ["ConnectionStrings:DockerUpdateGuard"] = "Host=database;Database=dug",
                                                });
        var validator = new DockerUpdateGuardOptionsValidator(configuration);
        var options = CreateValidOptions();

        var validationResult = validator.Validate(Options.DefaultName, options);

        Assert.AreEqual(900, new DatabaseOptions().MigrationCommandTimeoutSeconds, "The migration command timeout must default to 900 seconds");
        Assert.IsFalse(validationResult.Failed, "The default migration command timeout must validate");
    }

    /// <summary>
    /// Verify the development configuration sample exposes the complete host configuration schema
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorDevelopmentConfigurationSampleExposesAllHostOptions()
    {
        var configuration = TestDevelopmentConfiguration.Create();
        var applicationSection = configuration.GetSection(DockerUpdateGuardOptions.SectionName);
        var dockerInstancesSection = applicationSection.GetSection(nameof(DockerUpdateGuardOptions.DockerInstances));

        var namedConnectionString = configuration.GetConnectionString("DockerUpdateGuard");
        var inlineConnectionString = applicationSection[nameof(DockerUpdateGuardOptions.ConnectionString)];

        Assert.IsFalse(string.IsNullOrWhiteSpace(inlineConnectionString), "The development configuration sample must include the inline application connection string");
        Assert.AreEqual("DockerUpdateGuard",
                        applicationSection[nameof(DockerUpdateGuardOptions.ConnectionStringName)],
                        "The development configuration sample must include the configured connection string name");
        Assert.IsTrue(string.IsNullOrWhiteSpace(namedConnectionString) == false || string.IsNullOrWhiteSpace(inlineConnectionString) == false, "The development configuration sample must expose at least one configured database connection path");

        var dockerHubRegistry = applicationSection["DockerHub:Registry"];
        var supportedDockerHubRegistries = new[] { "docker.io" };

        Assert.IsFalse(string.IsNullOrWhiteSpace(dockerHubRegistry), "The development configuration sample must include the Docker Hub registry");
        Assert.Contains(dockerHubRegistry, supportedDockerHubRegistries, "The development configuration sample must include a supported Docker Hub registry value");
        Assert.IsFalse(string.IsNullOrWhiteSpace(applicationSection["DockerHub:UserName"]), "The development configuration sample must include the Docker Hub user name value or placeholder");
        Assert.IsFalse(string.IsNullOrWhiteSpace(applicationSection["DockerHub:Pat"]), "The development configuration sample must include the Docker Hub PAT value or placeholder");
        Assert.AreEqual("30",
                        applicationSection["DockerHub:RequestTimeoutSeconds"],
                        "The development configuration sample must include the Docker Hub timeout");
        Assert.AreEqual("4",
                        applicationSection["DockerHub:MaxParallelRequests"],
                        "The development configuration sample must include the Docker Hub parallelism");
        Assert.AreEqual("True",
                        applicationSection["Vulnerabilities:Enabled"],
                        "The development configuration sample must include the vulnerability enable flag");
        Assert.AreEqual("Trivy",
                        applicationSection["Vulnerabilities:Provider"],
                        "The development configuration sample must include the vulnerability provider");
        Assert.AreEqual("30",
                        applicationSection["Vulnerabilities:RequestTimeoutSeconds"],
                        "The development configuration sample must include the vulnerability timeout");
        Assert.AreEqual("5",
                        applicationSection["Scanning:DiscoveryIntervalMinutes"],
                        "The development configuration sample must include the discovery interval");
        Assert.AreEqual("15",
                        applicationSection["Scanning:DockerHubAccountDiscoveryIntervalMinutes"],
                        "The development configuration sample must include the Docker Hub account discovery interval");
        Assert.AreEqual("30",
                        applicationSection["Scanning:OwnImageBaseScanIntervalMinutes"],
                        "The development configuration sample must include the own-image scan interval");
        Assert.AreEqual("6",
                        applicationSection["Scanning:DockerHubRequestLimitWindowHours"],
                        "The development configuration sample must include the Docker Hub quota window");
        Assert.AreEqual("200",
                        applicationSection["Scanning:DockerHubRequestLimitPerWindow"],
                        "The development configuration sample must include the Docker Hub quota");
        Assert.AreEqual("40",
                        applicationSection["Scanning:DockerHubReservedManualRequestsPerWindow"],
                        "The development configuration sample must include the Docker Hub manual request reserve");
        Assert.AreEqual("10",
                        applicationSection["Scanning:RuntimeImageUpdateScanIntervalMinutes"],
                        "The development configuration sample must include the runtime scan interval");
        Assert.AreEqual("60",
                        applicationSection["Scanning:VulnerabilityRefreshIntervalMinutes"],
                        "The development configuration sample must include the vulnerability refresh interval");
        Assert.AreEqual("720",
                        applicationSection["Scanning:CleanupIntervalMinutes"],
                        "The development configuration sample must include the cleanup interval");
        Assert.AreEqual("1",
                        applicationSection["Scanning:RetryCount"],
                        "The development configuration sample must include the retry count");
        Assert.AreEqual("14",
                        applicationSection["Scanning:RetainScanRunsDays"],
                        "The development configuration sample must include the scan retention period");
        Assert.IsNotEmpty(dockerInstancesSection.GetChildren(),
                          "The development configuration sample must include at least one Docker instance entry");
        Assert.AreEqual("Docker Desktop",
                        applicationSection["DockerInstances:0:Name"],
                        "The first Docker instance sample must expose the name");
        Assert.AreEqual("npipe://./pipe/docker_engine",
                        applicationSection["DockerInstances:0:BaseUrl"],
                        "The first Docker instance sample must expose the base URL");
        Assert.AreEqual("True",
                        applicationSection["DockerInstances:0:Enabled"],
                        "The first Docker instance sample must expose the enabled flag");
        Assert.AreEqual("False",
                        applicationSection["DockerInstances:0:UseTls"],
                        "The first Docker instance sample must expose the TLS flag");
        Assert.AreEqual("False",
                        applicationSection["DockerInstances:0:SkipCertificateValidation"],
                        "The first Docker instance sample must expose the certificate validation flag");
        Assert.AreEqual("15",
                        applicationSection["DockerInstances:0:RequestTimeoutSeconds"],
                        "The first Docker instance sample must expose the request timeout");
        Assert.AreEqual("False",
                        applicationSection["DockerInstances:0:Portainer:Enabled"],
                        "The first Docker instance sample must expose the Portainer enabled flag");
        Assert.AreEqual("https://portainer.local",
                        applicationSection["DockerInstances:0:Portainer:BaseUrl"],
                        "The first Docker instance sample must expose the Portainer base URL");
        Assert.AreEqual("admin",
                        applicationSection["DockerInstances:0:Portainer:Username"],
                        "The first Docker instance sample must expose the Portainer username");
        Assert.AreEqual("change-me",
                        applicationSection["DockerInstances:0:Portainer:Password"],
                        "The first Docker instance sample must expose the Portainer password placeholder");
        Assert.AreEqual("1",
                        applicationSection["DockerInstances:0:Portainer:EndpointId"],
                        "The first Docker instance sample must expose the Portainer endpoint identifier");
        Assert.AreEqual("15",
                        applicationSection["DockerInstances:0:Portainer:RequestTimeoutSeconds"],
                        "The first Docker instance sample must expose the Portainer timeout");
    }

    /// <summary>
    /// Verify every invalid key of a Docker instance is reported relative to the instance
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorInvalidDockerInstanceReturnsFailuresRelativeToInstance()
    {
        var validator = CreateAtSignValidator();
        var options = CreateValidOptions();

        options.DockerInstances = [
                                      new DockerInstanceOptions
                                      {
                                          Name = "Production",
                                          BaseUrl = string.Empty,
                                          RequestTimeoutSeconds = 0,
                                          Portainer = new PortainerOptions
                                                      {
                                                          Enabled = true,
                                                          BaseUrl = string.Empty,
                                                          RequestTimeoutSeconds = 0,
                                                      },
                                      },
                                  ];

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.IsTrue(validationResult.Failed, "An invalid Docker instance must fail validation");
        Assert.AreSequenceEqual([
                                    "'BaseUrl' of Docker instance 'Production' must be configured",
                                    "'RequestTimeoutSeconds' of Docker instance 'Production' must be between 1 and 300",
                                    "'Portainer:BaseUrl' of Docker instance 'Production' must be configured when Portainer is enabled",
                                    "'Portainer' of Docker instance 'Production' must have either ApiToken or Username+Password configured",
                                    "'Portainer:RequestTimeoutSeconds' of Docker instance 'Production' must be between 1 and 300"
                                ],
                                failures,
                                "Every failure of the instance must name its key relative to the instance, in check order");
        Assert.DoesNotContain(message => message.Contains("DockerInstances:Production", StringComparison.Ordinal),
                              failures,
                              "No failure may place the instance name where the list position belongs");
    }

    /// <summary>
    /// Verify the shipped appsettings pass validation once a connection string is supplied
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void DockerUpdateGuardOptionsValidatorShippedAppSettingsWithConnectionStringSucceeds()
    {
        var configuration = CreateShippedConfiguration(true);
        var options = BindShippedOptions(configuration);
        var validator = new DockerUpdateGuardOptionsValidator(configuration);

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = string.Join("; ", validationResult.Failures ?? []);

        Assert.IsFalse(validationResult.Failed, $"The shipped appsettings must pass validation with a connection string, failures: {failures}");
    }

    /// <summary>
    /// Verify the shipped appsettings configure the local Docker socket instance
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    public void DockerUpdateGuardOptionsValidatorShippedAppSettingsConfigureLocalDockerSocketInstance()
    {
        var options = BindShippedOptions(CreateShippedConfiguration(false));

        Assert.HasCount(1, options.DockerInstances, "The shipped appsettings must configure exactly one Docker instance");
        Assert.AreEqual("Local Docker", options.DockerInstances[0].Name, "The shipped instance must be named Local Docker");
        Assert.AreEqual("unix:///var/run/docker.sock", options.DockerInstances[0].BaseUrl, "The shipped instance must use the Docker socket");
        Assert.IsTrue(options.DockerInstances[0].Enabled, "The shipped instance must be enabled");
    }

    /// <summary>
    /// Verify the shipped appsettings without a connection string fail only for the connection string
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void DockerUpdateGuardOptionsValidatorShippedAppSettingsWithoutConnectionStringReturnsOnlyConnectionStringFailure()
    {
        var configuration = CreateShippedConfiguration(false);
        var options = BindShippedOptions(configuration);
        var validator = new DockerUpdateGuardOptionsValidator(configuration);

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.IsTrue(validationResult.Failed, "The shipped appsettings without a connection string must fail validation");
        Assert.AreSequenceEqual(["'DockerUpdateGuard:ConnectionString' or 'ConnectionStrings:DockerUpdateGuard' must be configured"],
                                failures,
                                "The connection string must be the only failure of the shipped appsettings");
    }

    /// <summary>
    /// Verify a Docker instance without a name is reported naming the section
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void DockerUpdateGuardOptionsValidatorDockerInstanceWithoutNameReturnsFailureNamingSection()
    {
        var validator = CreateAtSignValidator();
        var options = CreateValidOptions();

        options.DockerInstances = [
                                      new DockerInstanceOptions
                                      {
                                          Name = string.Empty,
                                          BaseUrl = "unix:///var/run/docker.sock",
                                      },
                                      new DockerInstanceOptions
                                      {
                                          Name = "   ",
                                          BaseUrl = "unix:///var/run/docker.sock",
                                      },
                                  ];

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];
        var nameFailures = failures.Where(message => message.Contains("'Name' must be configured", StringComparison.Ordinal))
                                   .ToArray();

        Assert.IsTrue(validationResult.Failed, "Docker instances without a name must fail validation");
        Assert.AreSequenceEqual([
                                    "'Name' must be configured for every entry of 'DockerUpdateGuard:DockerInstances'",
                                    "'Name' must be configured for every entry of 'DockerUpdateGuard:DockerInstances'"
                                ],
                                nameFailures,
                                "Every entry without a name must be reported once with the exact text");
        Assert.DoesNotContain(message => message.Contains("'DockerUpdateGuard:DockerInstances:Name'", StringComparison.Ordinal),
                              failures,
                              "No failure may name the non-key DockerInstances:Name");
    }

    /// <summary>
    /// Verify that a Portainer BaseUrl using http without AllowInsecureHttp fails validation
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorPortainerHttpWithoutAllowInsecureHttpReturnsFailure()
    {
        var configuration = CreateConfiguration(new Dictionary<string, string?>
                                                {
                                                    ["ConnectionStrings:DockerUpdateGuard"] = "Host=database;Database=dug",
                                                });
        var validator = new DockerUpdateGuardOptionsValidator(configuration);
        var options = CreateValidOptions();

        options.DockerInstances = [
                                      new DockerInstanceOptions
                                      {
                                          Name = "Production",
                                          BaseUrl = "unix:///var/run/docker.sock",
                                          RequestTimeoutSeconds = 15,
                                          Portainer = new PortainerOptions
                                                      {
                                                          Enabled = true,
                                                          BaseUrl = "http://portainer.local",
                                                          ApiToken = "api-token",
                                                          AllowInsecureHttp = false,
                                                      }
                                      },
                                  ];

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.IsTrue(validationResult.Failed, "A Portainer BaseUrl with plaintext http and AllowInsecureHttp=false must fail validation");
        Assert.Contains("'Portainer:BaseUrl' of Docker instance 'Production' uses plaintext HTTP; API keys, passwords and tokens will be transmitted unencrypted — set 'Portainer:AllowInsecureHttp' of Docker instance 'Production' to true to explicitly allow it",
                        failures,
                        "The plaintext HTTP failure must carry the exact text naming the opt-in key relative to the instance");
    }

    /// <summary>
    /// Verify that a Portainer BaseUrl using http with AllowInsecureHttp set to true passes validation
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorPortainerHttpWithAllowInsecureHttpReturnsSuccess()
    {
        var configuration = CreateConfiguration(new Dictionary<string, string?>
                                                {
                                                    ["ConnectionStrings:DockerUpdateGuard"] = "Host=database;Database=dug",
                                                });
        var validator = new DockerUpdateGuardOptionsValidator(configuration);
        var options = CreateValidOptions();

        options.DockerInstances = [
                                      new DockerInstanceOptions
                                      {
                                          Name = "Production",
                                          BaseUrl = "unix:///var/run/docker.sock",
                                          RequestTimeoutSeconds = 15,
                                          Portainer = new PortainerOptions
                                                      {
                                                          Enabled = true,
                                                          BaseUrl = "http://portainer.local",
                                                          ApiToken = "api-token",
                                                          AllowInsecureHttp = true,
                                                      }
                                      },
                                  ];

        var validationResult = validator.Validate(Options.DefaultName, options);

        Assert.IsFalse(validationResult.Failed, "A Portainer BaseUrl with plaintext http and AllowInsecureHttp=true must pass validation");
    }

    /// <summary>
    /// Verify a PEM certificate path fails validation with the exact message and is not read
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorValidateWithPemCertificatePathFails()
    {
        var readCount = 0;
        var validator = CreateCertificateValidator(_ =>
                                                   {
                                                       readCount++;

                                                       return [];
                                                   });
        var options = CreateOptionsWithCertificate("/certs/client.pem");

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.IsTrue(validationResult.Failed, "A PEM client certificate path must fail validation");
        Assert.Contains("'CertificatePath' of Docker instance 'Production' names an unusable client certificate '/certs/client.pem': only password-less PKCS#12 files with the extension .pfx or .p12 are supported",
                        failures,
                        "The unsupported-format failure must carry the exact message");
        Assert.AreEqual(0, readCount, "A file with an unsupported extension must not be read");
    }

    /// <summary>
    /// Verify a missing certificate file fails validation
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorValidateWithMissingCertificateFileFails()
    {
        var validator = CreateCertificateValidator(_ => throw new FileNotFoundException());
        var options = CreateOptionsWithCertificate("/certs/client.pfx");

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.Contains("'CertificatePath' of Docker instance 'Production' names an unusable client certificate '/certs/client.pfx': the file does not exist",
                        failures,
                        "A missing certificate file must fail validation with the exact message");
    }

    /// <summary>
    /// Verify a password-protected bundle fails validation
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorValidateWithPasswordProtectedPfxFails()
    {
        var bytes = ClientCertificateTestData.CreateBundleWithPrivateKey("secret");
        var validator = CreateCertificateValidator(_ => bytes);
        var options = CreateOptionsWithCertificate("/certs/client.pfx");

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.Contains("'CertificatePath' of Docker instance 'Production' names an unusable client certificate '/certs/client.pfx': the file cannot be read or is not a password-less PKCS#12 bundle",
                        failures,
                        "A password-protected bundle must fail validation with the exact message");
    }

    /// <summary>
    /// Verify a bundle without a private key fails validation
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorValidateWithPfxWithoutPrivateKeyFails()
    {
        var bytes = ClientCertificateTestData.CreateBundleWithoutPrivateKey();
        var validator = CreateCertificateValidator(_ => bytes);
        var options = CreateOptionsWithCertificate("/certs/client.pfx");

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.Contains("'CertificatePath' of Docker instance 'Production' names an unusable client certificate '/certs/client.pfx': the bundle contains no certificate with a private key",
                        failures,
                        "A bundle without private key must fail validation with the exact message");
    }

    /// <summary>
    /// Verify a password-less bundle with a private key passes validation and is read
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorValidateWithValidPfxSucceeds()
    {
        var bytes = ClientCertificateTestData.CreateBundleWithPrivateKey(null);
        var readPaths = new List<string>();
        var validator = CreateCertificateValidator(path =>
                                                   {
                                                       readPaths.Add(path);

                                                       return bytes;
                                                   });
        var options = CreateOptionsWithCertificate("client.P12");

        var validationResult = validator.Validate(Options.DefaultName, options);

        Assert.IsFalse(validationResult.Failed, "A password-less bundle with a private key must pass validation");
        Assert.AreSequenceEqual(["client.P12"],
                                readPaths,
                                "Validation must read the configured certificate file exactly once");
    }

    /// <summary>
    /// Verify a blank certificate path passes validation without a read
    /// </summary>
    /// <param name="path">Certificate path</param>
    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void DockerUpdateGuardOptionsValidatorValidateWithBlankCertificatePathSucceeds(string? path)
    {
        var readCount = 0;
        var validator = CreateCertificateValidator(_ =>
                                                   {
                                                       readCount++;

                                                       return [];
                                                   });
        var options = CreateOptionsWithCertificate(path);

        var validationResult = validator.Validate(Options.DefaultName, options);

        Assert.IsFalse(validationResult.Failed, "A blank certificate path must pass validation");
        Assert.AreEqual(0, readCount, "A blank certificate path must not be read");
    }

    /// <summary>
    /// Verify a disabled instance is not checked for its certificate path
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorValidateWithDisabledInstanceSkipsCertificatePath()
    {
        var readCount = 0;
        var validator = CreateCertificateValidator(_ =>
                                                   {
                                                       readCount++;

                                                       return [];
                                                   });
        var options = CreateOptionsWithCertificate("/certs/client.pem");

        options.DockerInstances[0].Enabled = false;

        var validationResult = validator.Validate(Options.DefaultName, options);

        Assert.IsFalse(validationResult.Failed, "A disabled instance must not be checked for its certificate path");
        Assert.AreEqual(0, readCount, "A disabled instance must not read its certificate file");
    }

    /// <summary>
    /// Verify an enabled instance on a transport that never presents the certificate is still checked
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorValidateWithUnusableCertificateOnUnixInstanceFails()
    {
        var validator = CreateCertificateValidator(_ => []);
        var options = CreateOptionsWithCertificate("/certs/client.pem");

        options.DockerInstances[0].BaseUrl = "unix:///var/run/docker.sock";

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.Contains("'CertificatePath' of Docker instance 'Production' names an unusable client certificate '/certs/client.pem': only password-less PKCS#12 files with the extension .pfx or .p12 are supported",
                        failures,
                        "An enabled instance must be checked for its certificate path whatever its transport");
    }

    /// <summary>
    /// Verify a Docker Hub user name outside the namespace grammar fails with the fixed text only
    /// </summary>
    /// <param name="userName">Configured Docker Hub user name; null stands for 256 letters</param>
    [TestMethod]
    [DataRow(".")]
    [DataRow("..")]
    [DataRow(" .. ")]
    [DataRow("...")]
    [DataRow(".acme")]
    [DataRow("acme.")]
    [DataRow("acme/..")]
    [DataRow("../acme")]
    [DataRow("acme/x")]
    [DataRow("%2e%2e")]
    [DataRow("acme?x")]
    [DataRow("acme#x")]
    [DataRow("ac me")]
    [DataRow("acme:pw")]
    [DataRow("me@example.com")]
    [DataRow("a___b")]
    [DataRow("acme-")]
    [DataRow("\u212Acme")]
    [DataRow("ac\u200Bme")]
    [DataRow(null)]
    public void DockerUpdateGuardOptionsValidatorInvalidDockerHubUserNameReturnsFailure(string? userName)
    {
        const string failureText = "'DockerUpdateGuard:DockerHub:UserName' must be a Docker Hub user name: letters and digits, optionally separated by '.', '_' or '-'";

        var validator = CreateAtSignValidator();
        var options = CreateValidOptions();
        var value = userName ?? new string('a', 256);

        options.DockerHub.UserName = value;

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.IsTrue(validationResult.Failed, "A Docker Hub user name outside the namespace grammar must fail validation");
        Assert.AreSequenceEqual([failureText],
                                failures,
                                "The user name failure must be the only failure and carry the fixed text");
    }

    /// <summary>
    /// Verify a blank or valid Docker Hub user name passes validation
    /// </summary>
    /// <param name="userName">Configured Docker Hub user name; "255" stands for 255 letters</param>
    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("acme")]
    [DataRow("Acme")]
    [DataRow("  acme  ")]
    [DataRow("my.org")]
    [DataRow("my_org")]
    [DataRow("my__org")]
    [DataRow("my-org")]
    [DataRow("my---org")]
    [DataRow("a1b2")]
    [DataRow("a")]
    [DataRow("255")]
    public void DockerUpdateGuardOptionsValidatorValidDockerHubUserNameReturnsSuccess(string? userName)
    {
        var validator = CreateAtSignValidator();
        var options = CreateValidOptions();
        var value = userName == "255" ? new string('a', 255) : userName;

        options.DockerHub.UserName = value;

        var validationResult = validator.Validate(Options.DefaultName, options);

        Assert.IsTrue(validationResult.Succeeded,
                      $"A blank or valid Docker Hub user name must pass validation, failures: {string.Join("; ", validationResult.Failures ?? [])}");
    }

    /// <summary>
    /// Verify a Docker Hub user name surrounded by no-break spaces is trimmed and passes validation
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorNoBreakSpaceDockerHubUserNameReturnsSuccess()
    {
        const string userName = "\u00A0acme\u00A0";

        Assert.IsTrue(char.IsWhiteSpace(userName[0]), "The user name must start with a no-break space that counts as white space");

        var validator = CreateAtSignValidator();
        var options = CreateValidOptions();

        options.DockerHub.UserName = userName;

        var validationResult = validator.Validate(Options.DefaultName, options);

        Assert.IsTrue(validationResult.Succeeded,
                      $"A Docker Hub user name surrounded by no-break spaces must pass validation, failures: {string.Join("; ", validationResult.Failures ?? [])}");
    }

    /// <summary>
    /// Verify a Portainer base URL with an at sign outside its user info fails with the fixed text only
    /// </summary>
    /// <param name="baseUrl">Configured Portainer base URL</param>
    [TestMethod]
    [DataRow("https://admin#secret@portainer.example:9443")]
    [DataRow("https://admin?secret@portainer.example:9443")]
    [DataRow("https://admin/secret@portainer.example:9443")]
    [DataRow("https://admin:#secret@portainer.example:9443")]
    [DataRow("https://user:secret@portainer.example:9443#x@y")]
    [DataRow("https://portainer.example/@scope")]
    [DataRow("https://@portainer.example")]
    [DataRow("http://admin#secret@portainer.local")]
    public void DockerUpdateGuardOptionsValidatorPortainerBaseUrlWithAtSignOutsideUserInfoReturnsFailure(string baseUrl)
    {
        const string key = "Portainer:BaseUrl";

        var validator = CreateAtSignValidator();
        var options = CreateValidOptions();

        options.DockerInstances = [
                                      new DockerInstanceOptions
                                      {
                                          Name = "Production",
                                          BaseUrl = "https://docker.example.test",
                                          Portainer = new PortainerOptions
                                                      {
                                                          Enabled = true,
                                                          BaseUrl = baseUrl,
                                                          ApiToken = "token-value",
                                                          AllowInsecureHttp = false,
                                                      },
                                      },
                                  ];

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];
        var keyFailures = failures.Where(message => message.Contains($"'{key}' of Docker instance 'Production'", StringComparison.Ordinal))
                                  .ToArray();

        Assert.IsTrue(validationResult.Failed, "A Portainer base URL with an at sign outside its user info must fail validation");
        Assert.AreSequenceEqual([CreateInstanceAtSignFailure(key, "Production")],
                                keyFailures,
                                "The at sign failure must be the only failure naming the Portainer base URL key, replacing the plaintext HTTP failure");
        Assert.DoesNotContain(message => message.Contains("secret", StringComparison.Ordinal),
                              failures,
                              "No failure may repeat any part of the configured value");
    }

    /// <summary>
    /// Verify a Docker instance base URL with an at sign outside its user info fails with the fixed text only
    /// </summary>
    /// <param name="baseUrl">Configured Docker instance base URL</param>
    [TestMethod]
    [DataRow("https://admin#secret@docker.example:2376")]
    [DataRow("tcp://admin#secret@docker.example:2376")]
    [DataRow("npipe://admin#secret@./pipe/docker_engine")]
    [DataRow("tcp:admin@docker.example:2376")]
    public void DockerUpdateGuardOptionsValidatorDockerInstanceBaseUrlWithAtSignOutsideUserInfoReturnsFailure(string baseUrl)
    {
        const string key = "BaseUrl";

        var validator = CreateAtSignValidator();
        var options = CreateValidOptions();

        options.DockerInstances = [
                                      new DockerInstanceOptions
                                      {
                                          Name = "Production",
                                          BaseUrl = baseUrl,
                                      },
                                  ];

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];
        var keyFailures = failures.Where(message => message.Contains($"'{key}' of Docker instance 'Production'", StringComparison.Ordinal))
                                  .ToArray();

        Assert.IsTrue(validationResult.Failed, "A Docker instance base URL with an at sign outside its user info must fail validation");
        Assert.AreSequenceEqual([CreateInstanceAtSignFailure(key, "Production")],
                                keyFailures,
                                "The at sign failure must be the only failure naming the Docker instance base URL key");
        Assert.DoesNotContain(message => message.Contains("secret", StringComparison.Ordinal),
                              failures,
                              "No failure may repeat any part of the configured value");
    }

    /// <summary>
    /// Verify every configured HTTP URL key rejects an at sign outside its user info
    /// </summary>
    [TestMethod]
    public void DockerUpdateGuardOptionsValidatorHttpUrlsWithAtSignOutsideUserInfoReturnFailures()
    {
        var validator = CreateAtSignValidator();
        var options = CreateValidOptions();

        options.DockerHub.ApiBaseUrl = "https://admin#secret@hub.example";
        options.ReleaseMetadata.DotNetBaseUrl = "https://admin#secret@dotnet.example";
        options.ReleaseMetadata.NginxBaseUrl = "https://admin#secret@nginx.example";
        options.Vulnerabilities.Enabled = true;
        options.Vulnerabilities.Provider = VulnerabilityProviderKind.Trivy;
        options.Vulnerabilities.TrivyBaseUrl = "https://admin#secret@trivy.example";
        options.Vulnerabilities.DockerScoutLoginUrl = "https://admin#secret@login.example";
        options.Vulnerabilities.DockerScoutBaseUrl = "https://admin#secret@scout.example";

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.IsTrue(validationResult.Failed, "URLs with an at sign outside their user info must fail validation");
        Assert.Contains(CreateAtSignFailure("DockerUpdateGuard:DockerHub:ApiBaseUrl"),
                        failures,
                        "The Docker Hub API base URL must be rejected with the fixed text");
        Assert.Contains(CreateAtSignFailure("DockerUpdateGuard:ReleaseMetadata:DotNetBaseUrl"),
                        failures,
                        "The .NET release feed URL must be rejected with the fixed text");
        Assert.Contains(CreateAtSignFailure("DockerUpdateGuard:ReleaseMetadata:NginxBaseUrl"),
                        failures,
                        "The nginx release feed URL must be rejected with the fixed text");
        Assert.Contains(CreateAtSignFailure("DockerUpdateGuard:Vulnerabilities:TrivyBaseUrl"),
                        failures,
                        "The Trivy base URL must be rejected with the fixed text");
        Assert.Contains(CreateAtSignFailure("DockerUpdateGuard:Vulnerabilities:DockerScoutLoginUrl"),
                        failures,
                        "The Docker Scout login URL must be rejected with the fixed text");
        Assert.Contains(CreateAtSignFailure("DockerUpdateGuard:Vulnerabilities:DockerScoutBaseUrl"),
                        failures,
                        "The Docker Scout base URL must be rejected with the fixed text");
        Assert.DoesNotContain(message => message.Contains("secret", StringComparison.Ordinal),
                              failures,
                              "No failure may repeat any part of a configured value");
    }

    /// <summary>
    /// Verify URLs whose only at sign ends a non-empty user info keep passing validation
    /// </summary>
    /// <param name="url">Configured URL</param>
    [TestMethod]
    [DataRow("https://user:secret@portainer.example:9443")]
    [DataRow("https://token@portainer.example")]
    [DataRow("https://user%23x:se%40cret@portainer.example")]
    [DataRow("https://portainer.example@other.example")]
    public void DockerUpdateGuardOptionsValidatorUrlsWithUserInfoReturnSuccess(string url)
    {
        var validator = CreateAtSignValidator();
        var options = CreateValidOptions();

        options.DockerInstances = [
                                      new DockerInstanceOptions
                                      {
                                          Name = "Production",
                                          BaseUrl = "https://docker.example.test",
                                          Portainer = new PortainerOptions
                                                      {
                                                          Enabled = true,
                                                          BaseUrl = url,
                                                          ApiToken = "token-value",
                                                          AllowInsecureHttp = false,
                                                      },
                                      },
                                  ];
        options.DockerHub.ApiBaseUrl = url;
        options.Vulnerabilities.DockerScoutBaseUrl = url;

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.IsTrue(validationResult.Succeeded, $"A URL whose only at sign ends its user info must pass validation: {string.Join("; ", failures)}");
        Assert.IsEmpty(failures, "A URL with a non-empty user info must produce no failure for the Portainer, Docker Hub API or Docker Scout key");
    }

    /// <summary>
    /// Verify Docker instance base URLs and the Docker Hub registry name without a misplaced at sign pass validation
    /// </summary>
    /// <param name="baseUrl">Configured Docker instance base URL</param>
    [TestMethod]
    [DataRow("tcp://user:secret@docker.example:2376")]
    [DataRow("unix:///var/run/docker.sock")]
    public void DockerUpdateGuardOptionsValidatorDockerInstanceBaseUrlWithUserInfoReturnsSuccess(string baseUrl)
    {
        var validator = CreateAtSignValidator();
        var options = CreateValidOptions();

        options.DockerInstances = [
                                      new DockerInstanceOptions
                                      {
                                          Name = "Production",
                                          BaseUrl = baseUrl,
                                      },
                                  ];
        options.DockerHub.Registry = "docker.io";

        var validationResult = validator.Validate(Options.DefaultName, options);
        var failures = validationResult.Failures?.ToArray() ?? [];

        Assert.IsTrue(validationResult.Succeeded, $"A Docker instance base URL without a misplaced at sign must pass validation: {string.Join("; ", failures)}");
        Assert.IsEmpty(failures, "The Docker instance base URL and the docker.io registry name must produce no failure");
    }

    /// <summary>
    /// Verify a Docker Hub registry naming a host other than Docker Hub fails with the fixed host failure only
    /// </summary>
    /// <param name="registry">Configured Docker Hub registry</param>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("ghcr.io")]
    [DataRow("registry.example.internal")]
    [DataRow("localhost")]
    public void DockerUpdateGuardOptionsValidatorDockerHubRegistryNonDockerHubHostFailsValidation(string registry)
    {
        var failures = ValidateDockerHubRegistry(registry);

        Assert.AreSequenceEqual([CreateRegistryHostFailure()],
                                GetDockerHubRegistryFailures(failures),
                                "A foreign registry host must produce exactly the fixed Docker Hub host failure for the registry key");
        Assert.DoesNotContain(message => message.Contains(registry, StringComparison.Ordinal),
                              failures,
                              "No failure may repeat the configured registry value");
    }

    /// <summary>
    /// Verify a Docker Hub registry given as an absolute URL fails with the fixed host failure only, also for a Docker Hub host
    /// </summary>
    /// <param name="registry">Configured Docker Hub registry</param>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("https://registry.example.internal")]
    [DataRow("https://docker.io")]
    [DataRow("https://admin#secret@registry.example")]
    public void DockerUpdateGuardOptionsValidatorDockerHubRegistryAbsoluteUrlFailsValidation(string registry)
    {
        var failures = ValidateDockerHubRegistry(registry);

        Assert.AreSequenceEqual([CreateRegistryHostFailure()],
                                GetDockerHubRegistryFailures(failures),
                                "An absolute registry URL must produce exactly the fixed Docker Hub host failure for the registry key");
        Assert.DoesNotContain(message => message.Contains("secret", StringComparison.Ordinal),
                              failures,
                              "No failure may repeat any part of the configured registry value");
        Assert.DoesNotContain(message => message.Contains("https://", StringComparison.Ordinal),
                              failures,
                              "No failure may repeat the configured registry URL");
    }

    /// <summary>
    /// Verify a Docker Hub host with a port, a path, user info or a trailing dot fails with the fixed host failure only
    /// </summary>
    /// <param name="registry">Configured Docker Hub registry</param>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow("docker.io:443")]
    [DataRow("docker.io/library")]
    [DataRow("user@docker.io")]
    [DataRow("docker.io.")]
    public void DockerUpdateGuardOptionsValidatorDockerHubRegistryHostWithPortPathOrUserInfoFailsValidation(string registry)
    {
        var failures = ValidateDockerHubRegistry(registry);

        Assert.AreSequenceEqual([CreateRegistryHostFailure()],
                                GetDockerHubRegistryFailures(failures),
                                "A Docker Hub host with a port, a path, user info or a trailing dot must produce exactly the fixed Docker Hub host failure");
        Assert.DoesNotContain(message => message.Contains(registry, StringComparison.Ordinal),
                              failures,
                              "No failure may repeat the configured registry value");
    }

    /// <summary>
    /// Verify each Docker Hub registry host passes validation in any case and with surrounding whitespace
    /// </summary>
    /// <param name="registry">Configured Docker Hub registry</param>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("docker.io")]
    [DataRow("index.docker.io")]
    [DataRow("registry-1.docker.io")]
    [DataRow("hub.docker.com")]
    [DataRow("docker.com")]
    [DataRow("www.docker.com")]
    [DataRow("DOCKER.IO")]
    [DataRow(" docker.io ")]
    [DataRow("\tHub.Docker.Com\n")]
    public void DockerUpdateGuardOptionsValidatorDockerHubRegistryDockerHubHostPassesValidation(string registry)
    {
        var failures = ValidateDockerHubRegistry(registry);

        Assert.IsEmpty(failures, $"A Docker Hub registry host must produce no failure: {string.Join("; ", failures)}");
    }

    /// <summary>
    /// Verify every blank value of a Trivy registry credential is reported once with the position of its entry
    /// </summary>
    /// <param name="registry">Configured registry of the second entry</param>
    /// <param name="username">Configured user name of the second entry</param>
    /// <param name="password">Configured password of the second entry</param>
    /// <param name="expectedProperties">Properties that must be reported</param>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow("", "svc-scan", "pull-only-token", new[] { "Registry" })]
    [DataRow("  ", "svc-scan", "pull-only-token", new[] { "Registry" })]
    [DataRow("registry.example.com", "", "pull-only-token", new[] { "Username" })]
    [DataRow("registry.example.com", "  ", "pull-only-token", new[] { "Username" })]
    [DataRow("registry.example.com", "svc-scan", "", new[] { "Password" })]
    [DataRow("registry.example.com", "svc-scan", "  ", new[] { "Password" })]
    [DataRow("", "", "", new[] { "Registry", "Username", "Password" })]
    public void DockerUpdateGuardOptionsValidatorIncompleteTrivyRegistryCredentialReturnsFailure(string registry,
                                                                                                 string username,
                                                                                                 string password,
                                                                                                 string[] expectedProperties)
    {
        var failures = ValidateTrivyRegistryCredentials(CreateTrivyRegistryCredential("first.example.com"),
                                                        CreateTrivyRegistryCredential(registry, username, password));

        Assert.AreEquivalent(expectedProperties.Select(property => $"'DockerUpdateGuard:Vulnerabilities:TrivyRegistryCredentials:1:{property}' must be configured").ToArray(),
                             failures,
                             "Each blank value must be reported exactly once, with the position of its entry");
    }

    /// <summary>
    /// Verify a registry that is no host with an optional port, or a Docker Hub host, is reported without repeating the value
    /// </summary>
    /// <param name="registry">Configured registry</param>
    [TestMethod]
    [TestCategory("AC7")]
    [DataRow("https://registry.example.com")]
    [DataRow("registry.example.com/team")]
    [DataRow("user:pw@registry.example.com")]
    [DataRow("docker.io")]
    [DataRow("index.docker.io")]
    public void DockerUpdateGuardOptionsValidatorInvalidTrivyCredentialRegistryReturnsFailure(string registry)
    {
        var failures = ValidateTrivyRegistryCredentials(CreateTrivyRegistryCredential(registry));

        Assert.AreSequenceEqual(["'DockerUpdateGuard:Vulnerabilities:TrivyRegistryCredentials:0:Registry' must be a registry host with an optional port, other than Docker Hub"],
                                failures,
                                "The failure must name the key only, because the value may hold credentials");
    }

    /// <summary>
    /// Verify a second entry for the same registry is reported, whatever its case and surrounding whitespace
    /// </summary>
    /// <param name="firstRegistry">Configured registry of the first entry</param>
    /// <param name="repeatedRegistry">Configured registry of the second entry</param>
    [TestMethod]
    [TestCategory("AC8")]
    [DataRow("registry.example.com", "registry.example.com", DisplayName = "Same spelling")]
    [DataRow("registry.example.com", "Registry.Example.com", DisplayName = "Other case")]
    [DataRow(" registry.example.com ", "registry.example.com", DisplayName = "Surrounding whitespace")]
    public void DockerUpdateGuardOptionsValidatorDuplicateTrivyCredentialRegistryReturnsFailure(string firstRegistry, string repeatedRegistry)
    {
        var failures = ValidateTrivyRegistryCredentials(CreateTrivyRegistryCredential(firstRegistry), CreateTrivyRegistryCredential(repeatedRegistry));

        Assert.AreSequenceEqual([$"'DockerUpdateGuard:Vulnerabilities:TrivyRegistryCredentials' contains duplicate registry '{repeatedRegistry}'"],
                                failures,
                                "Only one entry per registry may exist, otherwise it is unclear which credentials are used");
    }

    /// <summary>
    /// Verify a user name with a colon is reported without repeating the value
    /// </summary>
    [TestMethod]
    [TestCategory("AC10")]
    public void DockerUpdateGuardOptionsValidatorTrivyCredentialUsernameWithColonReturnsFailure()
    {
        var failures = ValidateTrivyRegistryCredentials(CreateTrivyRegistryCredential("registry.example.com", "svc:scan"));

        Assert.AreSequenceEqual(["'DockerUpdateGuard:Vulnerabilities:TrivyRegistryCredentials:0:Username' must not contain a colon"],
                                failures,
                                "A colon would move the end of the user name into the password, and the value must not be repeated");
    }

    /// <summary>
    /// Verify complete credentials of distinct registries pass, a second port of the same host included
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void DockerUpdateGuardOptionsValidatorValidTrivyRegistryCredentialsReturnSuccess()
    {
        var failures = ValidateTrivyRegistryCredentials(CreateTrivyRegistryCredential("registry.example.com"),
                                                        CreateTrivyRegistryCredential("registry.example.com:5000", password: "p,a:s s"),
                                                        CreateTrivyRegistryCredential("10.0.0.5:5000"));

        Assert.IsEmpty(failures, $"Complete credentials of distinct registries must produce no failure: {string.Join("; ", failures)}");
    }

    /// <summary>
    /// Verify unusable registry credentials are ignored while Trivy is not the active provider
    /// </summary>
    /// <param name="enabled">Is the vulnerability refresh enabled?</param>
    /// <param name="provider">Configured provider</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow(true, VulnerabilityProviderKind.DockerScout)]
    [DataRow(false, VulnerabilityProviderKind.Trivy)]
    public void DockerUpdateGuardOptionsValidatorTrivyRegistryCredentialsOfOtherProviderAreNotValidated(bool enabled, VulnerabilityProviderKind provider)
    {
        var options = CreateValidOptions();

        options.Vulnerabilities.Enabled = enabled;
        options.Vulnerabilities.Provider = provider;
        options.Vulnerabilities.TrivyRegistryCredentials = [CreateTrivyRegistryCredential("docker.io", "svc:scan", string.Empty)];

        var validationResult = CreateAtSignValidator().Validate(Options.DefaultName, options);

        Assert.IsTrue(validationResult.Succeeded, $"Credentials nothing uses must not keep the application from starting: {validationResult.FailureMessage}");
    }

    /// <summary>
    /// Create the credentials of a private registry
    /// </summary>
    /// <param name="registry">Registry</param>
    /// <param name="username">User name</param>
    /// <param name="password">Password</param>
    /// <returns>Credentials</returns>
    private static TrivyRegistryCredentialOptions CreateTrivyRegistryCredential(string registry, string username = "svc-scan", string password = "pull-only-token")
    {
        return new TrivyRegistryCredentialOptions
               {
                   Registry = registry,
                   Username = username,
                   Password = password,
               };
    }

    /// <summary>
    /// Validate otherwise valid options of the Trivy provider with the given registry credentials
    /// </summary>
    /// <param name="credentials">Configured registry credentials</param>
    /// <returns>Every validation failure</returns>
    private static string[] ValidateTrivyRegistryCredentials(params TrivyRegistryCredentialOptions[] credentials)
    {
        var options = CreateValidOptions();

        options.Vulnerabilities.Enabled = true;
        options.Vulnerabilities.Provider = VulnerabilityProviderKind.Trivy;
        options.Vulnerabilities.TrivyBaseUrl = "http://trivy.local:4954";
        options.Vulnerabilities.TrivyRegistryCredentials = credentials;

        var validationResult = CreateAtSignValidator().Validate(Options.DefaultName, options);

        return validationResult.Failures?.ToArray() ?? [];
    }

    /// <summary>
    /// Validate otherwise valid options with the given Docker Hub registry
    /// </summary>
    /// <param name="registry">Configured Docker Hub registry</param>
    /// <returns>Every validation failure</returns>
    private static string[] ValidateDockerHubRegistry(string registry)
    {
        var validator = CreateAtSignValidator();
        var options = CreateValidOptions();

        options.DockerHub.Registry = registry;

        var validationResult = validator.Validate(Options.DefaultName, options);

        return validationResult.Failures?.ToArray() ?? [];
    }

    /// <summary>
    /// Select the failures naming the Docker Hub registry key
    /// </summary>
    /// <param name="failures">Every validation failure</param>
    /// <returns>Failures naming the Docker Hub registry key</returns>
    private static string[] GetDockerHubRegistryFailures(string[] failures)
    {
        return [.. failures.Where(message => message.Contains("'DockerUpdateGuard:DockerHub:Registry'", StringComparison.Ordinal))];
    }

    /// <summary>
    /// Create the failure text the plan fixes for a Docker Hub registry that is not a Docker Hub host
    /// </summary>
    /// <returns>Failure text</returns>
    private static string CreateRegistryHostFailure()
    {
        return "'DockerUpdateGuard:DockerHub:Registry' must be a Docker Hub registry host (docker.io, index.docker.io, registry-1.docker.io, hub.docker.com, docker.com, www.docker.com)";
    }

    /// <summary>
    /// Create a validator with a resolvable connection string
    /// </summary>
    /// <returns>Validator</returns>
    private static DockerUpdateGuardOptionsValidator CreateAtSignValidator()
    {
        var configuration = CreateConfiguration(new Dictionary<string, string?>
                                                {
                                                    ["ConnectionStrings:DockerUpdateGuard"] = "Host=database;Database=dug",
                                                });

        return new DockerUpdateGuardOptionsValidator(configuration);
    }

    /// <summary>
    /// Create the failure text the plan fixes for an at sign outside the user info of a key
    /// </summary>
    /// <param name="key">Full configuration path</param>
    /// <returns>Failure text</returns>
    private static string CreateAtSignFailure(string key)
    {
        return $"'{key}' has an '@' that does not end its user info; percent-encode '@', '#', '?' and '/' in a user name or password";
    }

    /// <summary>
    /// Create the failure text the plan fixes for an at sign outside the user info of a key inside a Docker instance
    /// </summary>
    /// <param name="key">Key relative to the Docker instance</param>
    /// <param name="instanceName">Configured instance name</param>
    /// <returns>Failure text</returns>
    private static string CreateInstanceAtSignFailure(string key, string instanceName)
    {
        return $"'{key}' of Docker instance '{instanceName}' has an '@' that does not end its user info; percent-encode '@', '#', '?' and '/' in a user name or password";
    }

    /// <summary>
    /// Create a validator whose certificate loader reads through the given delegate
    /// </summary>
    /// <param name="readAllBytes">File reader</param>
    /// <returns>Validator</returns>
    private static DockerUpdateGuardOptionsValidator CreateCertificateValidator(Func<string, byte[]> readAllBytes)
    {
        var configuration = CreateConfiguration(new Dictionary<string, string?>
                                                {
                                                    ["ConnectionStrings:DockerUpdateGuard"] = "Host=database;Database=dug",
                                                });

        return new DockerUpdateGuardOptionsValidator(configuration, new ClientCertificateLoader(readAllBytes));
    }

    /// <summary>
    /// Create valid options with one enabled Docker instance that sets a certificate path
    /// </summary>
    /// <param name="certificatePath">Certificate path</param>
    /// <returns>Configured options</returns>
    private static DockerUpdateGuardOptions CreateOptionsWithCertificate(string? certificatePath)
    {
        var options = CreateValidOptions();

        options.DockerInstances = [
                                      new DockerInstanceOptions
                                      {
                                          Name = "Production",
                                          BaseUrl = "https://docker.example.test",
                                          Enabled = true,
                                          CertificatePath = certificatePath,
                                      },
                                  ];

        return options;
    }

    /// <summary>
    /// Create a valid options object for tests
    /// </summary>
    /// <returns>Configured options</returns>
    private static DockerUpdateGuardOptions CreateValidOptions()
    {
        var scanningOptions = new ScanningOptions
                              {
                                  DiscoveryIntervalMinutes = 15,
                                  DockerHubAccountDiscoveryIntervalMinutes = 60,
                                  OwnImageBaseScanIntervalMinutes = 60,
                                  DockerHubRequestLimitWindowHours = 6,
                                  DockerHubRequestLimitPerWindow = 200,
                                  DockerHubReservedManualRequestsPerWindow = 40,
                                  RuntimeImageUpdateScanIntervalMinutes = 30,
                                  VulnerabilityRefreshIntervalMinutes = 180,
                                  CleanupIntervalMinutes = 720,
                                  RetryCount = 2,
                                  RetainScanRunsDays = 30
                              };

        var dockerHubOptions = new DockerHubOptions
                               {
                                   Registry = "docker.io",
                                   RequestTimeoutSeconds = 30,
                                   MaxParallelRequests = 4,
                               };
        var vulnerabilityOptions = new VulnerabilityOptions
                                   {
                                       Enabled = false,
                                       Provider = VulnerabilityProviderKind.None,
                                       RequestTimeoutSeconds = 30,
                                   };
        var options = new DockerUpdateGuardOptions
                      {
                          ConnectionStringName = "DockerUpdateGuard",
                          DockerHub = dockerHubOptions,
                          Vulnerabilities = vulnerabilityOptions,
                          Scanning = scanningOptions,
                          DockerInstances = [],
                      };

        return options;
    }

    /// <summary>
    /// Load the shipped host appsettings, optionally with an in-memory connection string
    /// </summary>
    /// <param name="withConnectionString">Whether to supply a connection string</param>
    /// <returns>Configuration root</returns>
    private static IConfiguration CreateShippedConfiguration(bool withConnectionString)
    {
        var builder = new ConfigurationBuilder().SetBasePath(HostProjectDirectory.GetPath())
                                                .AddJsonFile("appsettings.json", optional: false);

        if (withConnectionString)
        {
            builder.AddInMemoryCollection(new Dictionary<string, string?>
                                          {
                                              ["ConnectionStrings:DockerUpdateGuard"] = "Host=database;Database=dug",
                                          });
        }

        return builder.Build();
    }

    /// <summary>
    /// Bind the host options from the configuration
    /// </summary>
    /// <param name="configuration">Configuration root</param>
    /// <returns>Bound options</returns>
    private static DockerUpdateGuardOptions BindShippedOptions(IConfiguration configuration)
    {
        var options = new DockerUpdateGuardOptions();

        configuration.GetSection(DockerUpdateGuardOptions.SectionName)
                     .Bind(options);

        return options;
    }

    /// <summary>
    /// Create an in-memory configuration root
    /// </summary>
    /// <param name="values">Configuration entries</param>
    /// <returns>Configuration root</returns>
    private static IConfiguration CreateConfiguration(IEnumerable<KeyValuePair<string, string?>> values)
    {
        return new ConfigurationBuilder().AddInMemoryCollection(values)
                                         .Build();
    }

    #endregion // Methods
}