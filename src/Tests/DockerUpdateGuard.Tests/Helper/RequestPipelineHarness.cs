using System.Net;

using DockerUpdateGuard.Configuration;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Runs the application's service registration and request pipeline, without its background services, on an in-memory server
/// </summary>
internal sealed class RequestPipelineHarness : IAsyncDisposable
{
    #region Constants

    /// <summary>
    /// Host the proxy sends unless a request names another one
    /// </summary>
    public const string SentHost = "dug.example.lan";

    /// <summary>
    /// Path and query of every request
    /// </summary>
    public const string PathAndQuery = "/images/details?tag=1.2";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Application under test
    /// </summary>
    private readonly WebApplication _application;

    /// <summary>
    /// Server that hands the requests to the application
    /// </summary>
    private readonly InMemoryServer _server;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="application">Application under test</param>
    /// <param name="server">Server that hands the requests to the application</param>
    private RequestPipelineHarness(WebApplication application, InMemoryServer server)
    {
        _application = application;
        _server = server;
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Forwarded headers settings of the options as they read after the last reload
    /// </summary>
    public ForwardedHeaderTrustOptions CurrentTrust => _application.Services
                                                                   .GetRequiredService<IOptionsMonitor<DockerUpdateGuardOptions>>()
                                                                   .CurrentValue
                                                                   .ForwardedHeaders;

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Build and start the application with exactly the given settings, beside a connection string and disabled telemetry
    /// </summary>
    /// <param name="settings">Configuration values, the platform switch and the HTTPS port included</param>
    /// <param name="environmentName">Name of the host environment</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Harness with the started application</returns>
    public static async Task<RequestPipelineHarness> StartAsync(IEnumerable<KeyValuePair<string, string?>> settings,
                                                                string environmentName,
                                                                CancellationToken cancellationToken)
    {
        var server = new InMemoryServer();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
                                                   {
                                                       EnvironmentName = environmentName,
                                                   });

        // Neither the process environment nor a settings file may decide a test
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                                                    {
                                                        ["DockerUpdateGuard:ConnectionString"] = "Host=database;Database=dug;Username=test;Password=test",
                                                        ["Telemetry:EnableLogging"] = "false",
                                                        ["Telemetry:EnableMetrics"] = "false",
                                                        ["Telemetry:EnableTracing"] = "false",
                                                    });
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Logging.ClearProviders();
        builder.Services.AddDockerUpdateGuardHost(builder.Configuration);
        builder.Services.RemoveAll<IHostedService>();
        builder.Services.AddSingleton<IServer>(server);

        var application = builder.Build();

        application.UseDockerUpdateGuardRequestPipeline();
        application.Run(context => context.Response.WriteAsync("served", context.RequestAborted));

        await application.StartAsync(cancellationToken);

        return new RequestPipelineHarness(application, server);
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Send a plain HTTP request to the application
    /// </summary>
    /// <param name="senderAddress">Address of the direct sender</param>
    /// <param name="headers">Request headers; a <c>Host</c> replaces the default one</param>
    /// <returns>The request as the pipeline left it, and its response</returns>
    public async Task<HttpContext> SendAsync(string senderAddress, params (string Name, string Value)[] headers)
    {
        var target = new Uri($"http://{SentHost}{PathAndQuery}");
        var context = new DefaultHttpContext();

        context.Connection.RemoteIpAddress = IPAddress.Parse(senderAddress);
        context.Request.Method = HttpMethods.Get;
        context.Request.Protocol = HttpProtocol.Http11;
        context.Request.Scheme = target.Scheme;
        context.Request.Host = new HostString(target.Host);
        context.Request.Path = target.AbsolutePath;
        context.Request.QueryString = new QueryString(target.Query);

        foreach (var (name, value) in headers)
        {
            context.Request.Headers[name] = value;
        }

        await _server.ProcessAsync(context.Features);

        return context;
    }

    /// <summary>
    /// Change settings of the running application and reload its configuration
    /// </summary>
    /// <param name="settings">Changed configuration values</param>
    public void Reload(params (string Key, string Value)[] settings)
    {
        foreach (var (key, value) in settings)
        {
            _application.Configuration[key] = value;
        }

        ((IConfigurationRoot)_application.Configuration).Reload();
    }

    #endregion // Methods

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _application.DisposeAsync();
    }

    #endregion // IAsyncDisposable
}