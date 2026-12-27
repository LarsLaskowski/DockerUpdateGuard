using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Data;
using DockerUpdateGuard.Docker;
using DockerUpdateGuard.DockerHub;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Portainer;
using DockerUpdateGuard.Portainer.Interfaces;
using DockerUpdateGuard.SignIn;
using DockerUpdateGuard.Telemetry;
using DockerUpdateGuard.UI;
using DockerUpdateGuard.Vulnerabilities;
using DockerUpdateGuard.Vulnerabilities.Interfaces;

using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace DockerUpdateGuard;

/// <summary>
/// Host project service registration helpers
/// </summary>
public static class ServiceCollectionExtensions
{
    #region Const fields

    /// <summary>
    /// User agent sent with all outbound registry and metadata requests
    /// </summary>
    private const string OutboundUserAgent = "DockerUpdateGuard/1.0";

    #endregion // Const fields

    #region Methods

    /// <summary>
    /// Register the first host iteration services
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <param name="configuration">Application configuration</param>
    /// <returns>Returns the service collection</returns>
    public static IServiceCollection AddDockerUpdateGuardHost(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var optionsSection = configuration.GetSection(DockerUpdateGuardOptions.SectionName);
        var applicationOptions = new DockerUpdateGuardOptions();

        optionsSection.Bind(applicationOptions);

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IPostConfigureOptions<DockerUpdateGuardOptions>, DockerUpdateGuardOptionsPostConfigure>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<DockerUpdateGuardOptions>, DockerUpdateGuardOptionsValidator>());
        services.AddOptions<DockerUpdateGuardOptions>()
                .Bind(optionsSection)
                .ValidateOnStart();

        var connectionString = DockerUpdateGuardConnectionStringResolver.ResolveConnectionString(applicationOptions, configuration);

        services.AddDockerUpdateGuardData(options =>
                                          {
                                              options.UseNpgsql(connectionString,
                                                                npgsqlOptions =>
                                                                {
                                                                    npgsqlOptions.MigrationsAssembly(typeof(DockerUpdateGuardDbContext).Assembly.GetName().Name);
                                                                    npgsqlOptions.EnableRetryOnFailure(applicationOptions.Database.MaxConnectionRetryCount,
                                                                                                       TimeSpan.FromSeconds(applicationOptions.Database.MaxConnectionRetryDelaySeconds),
                                                                                                       errorCodesToAdd: null);
                                                                });
                                          });
        services.AddDockerUpdateGuardTelemetry(configuration);
        AddOutboundHttpClients(services, applicationOptions);
        AddApplicationServices(services);
        DisablePlatformForwardedHeaders(services, applicationOptions.ForwardedHeaders);

        if (applicationOptions.Authentication.Enabled)
        {
            services.AddDockerUpdateGuardSignIn();
        }

        return services;
    }

    /// <summary>
    /// Stop the pass the platform adds for <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> while the application runs its own
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <param name="trust">Forwarded headers settings</param>
    private static void DisablePlatformForwardedHeaders(IServiceCollection services, ForwardedHeaderTrustOptions trust)
    {
        if (trust.Enabled)
        {
            services.PostConfigure<ForwardedHeadersOptions>(options => options.ForwardedHeaders = ForwardedHeaders.None);
        }
    }

    /// <summary>
    /// Register the outbound HTTP clients and their handlers
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <param name="applicationOptions">Bound application options</param>
    private static void AddOutboundHttpClients(IServiceCollection services, DockerUpdateGuardOptions applicationOptions)
    {
        services.AddTransient<TransientHttpRetryHandler>();
        services.AddHttpClient<DockerHubClient>(client =>
                                                {
                                                    client.BaseAddress = DockerHubClient.GetBaseUri(applicationOptions.DockerHub);
                                                    client.Timeout = TimeSpan.FromSeconds(applicationOptions.DockerHub.RequestTimeoutSeconds);
                                                    client.DefaultRequestHeaders.UserAgent.ParseAdd(OutboundUserAgent);
                                                })
                .AddHttpMessageHandler(serviceProvider => new RequestDeadlineHandler(serviceProvider.GetRequiredService<TimeProvider>(),
                                                                                     TimeSpan.FromSeconds(applicationOptions.DockerHub.RequestTimeoutSeconds)))
                .AddHttpMessageHandler<TransientHttpRetryHandler>();
        services.AddHttpClient<OciRegistryClient>(client =>
                                                  {
                                                      client.Timeout = TimeSpan.FromSeconds(applicationOptions.DockerHub.RequestTimeoutSeconds);
                                                      client.DefaultRequestHeaders.UserAgent.ParseAdd(OutboundUserAgent);
                                                  })
                .AddHttpMessageHandler(serviceProvider => new RequestDeadlineHandler(serviceProvider.GetRequiredService<TimeProvider>(),
                                                                                     TimeSpan.FromSeconds(applicationOptions.DockerHub.RequestTimeoutSeconds)))
                .AddHttpMessageHandler<TransientHttpRetryHandler>();
        services.AddHttpClient<DotNetReleaseMetadataService>(client =>
                                                             {
                                                                 client.BaseAddress = new Uri(applicationOptions.ReleaseMetadata.DotNetBaseUrl);
                                                                 client.Timeout = TimeSpan.FromSeconds(applicationOptions.DockerHub.RequestTimeoutSeconds);
                                                                 client.DefaultRequestHeaders.UserAgent.ParseAdd(OutboundUserAgent);
                                                             })
                .AddHttpMessageHandler<TransientHttpRetryHandler>();
        services.AddHttpClient<NginxReleaseMetadataService>(client =>
                                                            {
                                                                client.BaseAddress = new Uri(applicationOptions.ReleaseMetadata.NginxBaseUrl);
                                                                client.Timeout = TimeSpan.FromSeconds(applicationOptions.DockerHub.RequestTimeoutSeconds);
                                                                client.DefaultRequestHeaders.UserAgent.ParseAdd(OutboundUserAgent);
                                                            })
                .AddHttpMessageHandler<TransientHttpRetryHandler>();
        services.AddHttpClient(PortainerClient.HttpClientName)
                .AddHttpMessageHandler<TransientHttpRetryHandler>();
        services.AddHttpClient(DockerScoutVulnerabilityProvider.HttpClientName)
                .AddHttpMessageHandler<TransientHttpRetryHandler>();
    }

    /// <summary>
    /// Register the application services, the vulnerability providers and the hosted services
    /// </summary>
    /// <param name="services">Service collection</param>
    private static void AddApplicationServices(IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<LoginRetryAfterRegistry>();
        services.AddSingleton<DockerHubAccessTokenCache>();
        services.AddSingleton<DockerHubRequestLimiter>();
        services.AddSingleton<ApplicationTelemetry>();
        services.AddSingleton<IDockerInstanceClient, DockerInstanceClient>();
        services.AddSingleton<IPortainerClient, PortainerClient>();
        services.AddSingleton<ContainerActionAccess>();
        services.AddSingleton<IContainerActionService, ContainerActionService>();

        services.TryAddSingleton<IProcessRunner, ProcessRunner>();
        services.AddSingleton<DefaultVulnerabilityProvider>();
        services.AddSingleton<DockerScoutVulnerabilityProvider>();
        services.AddSingleton<TrivyJavaDbDownloadBackgroundService>();
        services.AddSingleton<ITrivyJavaDbDownload>(serviceProvider => serviceProvider.GetRequiredService<TrivyJavaDbDownloadBackgroundService>());
        services.AddSingleton<TrivyVulnerabilityProvider>();
        services.AddSingleton<IVulnerabilityProviderResolver, VulnerabilityProviderResolver>();

        services.AddScoped<IDockerHubClient>(serviceProvider => serviceProvider.GetRequiredService<DockerHubClient>());
        services.AddScoped<IRegistryMetadataClient>(serviceProvider => serviceProvider.GetRequiredService<DockerHubClient>());
        services.AddScoped<IRegistryMetadataClient>(serviceProvider => serviceProvider.GetRequiredService<OciRegistryClient>());
        services.AddScoped<IRegistryMetadataService, RegistryMetadataService>();
        services.AddScoped<IImageReferenceParser, ImageReferenceParser>();
        services.AddScoped<IUpdateDetectionService, UpdateDetectionService>();
        services.AddScoped<IDotNetReleaseMetadataService>(serviceProvider => serviceProvider.GetRequiredService<DotNetReleaseMetadataService>());
        services.AddScoped<INginxReleaseMetadataService>(serviceProvider => serviceProvider.GetRequiredService<NginxReleaseMetadataService>());
        services.AddScoped<IDerivedBaseRuntimeDetector, DerivedBaseRuntimeDetector>();
        services.AddScoped<IBaseImageResolver, RegistryBaseImageResolver>();
        services.AddScoped<IImageRegistrationService, ImageRegistrationService>();
        services.AddScoped<IInstanceDiscoveryService, InstanceDiscoveryService>();
        services.AddScoped<IDockerHubAccountImageDiscoveryService, DockerHubAccountImageDiscoveryService>();
        services.AddScoped<IImageScanOrchestrator, ImageScanOrchestrator>();
        services.AddScoped<IObservedImageManagementService, ObservedImageManagementService>();
        services.AddScoped<IRuntimeContainerScanOrchestrator, RuntimeContainerScanOrchestrator>();
        services.AddScoped<IResourceStatisticsCollector, ResourceStatisticsCollector>();
        services.AddScoped<IVulnerabilityEnrichmentService, VulnerabilityEnrichmentService>();
        services.AddSingleton<DashboardRefreshState>();
        services.AddScoped<IApplicationViewService, ApplicationViewService>();
        services.AddScoped<IRuntimeContainerTagSelectionService, RuntimeContainerTagSelectionService>();
        services.AddHostedService<DockerInstanceDiscoveryBackgroundService>();
        services.AddHostedService<DockerHubAccountImageDiscoveryBackgroundService>();
        services.AddHostedService<OwnImageBaseRefreshBackgroundService>();
        services.AddHostedService<RuntimeContainerRefreshBackgroundService>();
        services.AddHostedService<ResourceStatisticsRefreshBackgroundService>();
        services.AddHostedService<VulnerabilityRefreshBackgroundService>();
        services.AddHostedService<ScanCleanupBackgroundService>();
        services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<TrivyJavaDbDownloadBackgroundService>());
    }

    #endregion // Methods
}