using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.SignIn;
using DockerUpdateGuard.Tests.Data;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using OpenTelemetry.Trace;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Runs the application's real registrations and pipeline with the sign-in on an in-memory server, a SQLite database, a clock of the test and a stub of the provider
/// </summary>
internal sealed class SignInHarness : IAsyncDisposable
{
    #region Constants

    /// <summary>
    /// Path of an added page that shows the name of the session's user; it needs a session like any page
    /// </summary>
    public const string UserPath = "/test/user";

    /// <summary>
    /// Path of an added page that shows the anti-forgery token a form of the session's user carries
    /// </summary>
    public const string FormTokenPath = "/test/form-token";

    /// <summary>
    /// Path of an added page that shows whether the session's user has the role for container actions; it needs a session like any page
    /// </summary>
    public const string RolePath = "/test/role";

    /// <summary>
    /// Answer of the role page for a user with the role
    /// </summary>
    public const string RoleGranted = "granted";

    /// <summary>
    /// Answer of the role page for a user without the role
    /// </summary>
    public const string RoleDenied = "denied";

    /// <summary>
    /// Configured role for container actions
    /// </summary>
    public const string ContainerActionRoleName = "ops";

    /// <summary>
    /// Form field of the anti-forgery token
    /// </summary>
    public const string FormTokenField = "__RequestVerificationToken";

    /// <summary>
    /// Start of the names of the sign-in settings
    /// </summary>
    private const string SettingsPrefix = "DockerUpdateGuard:Authentication:";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Settings on top of the shipped ones and the ones that enable the sign-in
    /// </summary>
    private readonly Dictionary<string, string?> _settings;

    /// <summary>
    /// Database, which outlives a restart
    /// </summary>
    private readonly SqliteTestDatabase _database = new();

    /// <summary>
    /// Running application
    /// </summary>
    private WebApplication? _application;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="provider">Provider</param>
    /// <param name="settings">Settings that differ from an enabled sign-in at the provider</param>
    public SignInHarness(OpenIdProviderStub provider, params (string Name, string Value)[] settings)
    {
        Provider = provider;
        _settings = new Dictionary<string, string?>
                    {
                        ["DockerUpdateGuard:ConnectionString"] = "Host=database;Database=dug;Username=test;Password=test",
                        ["Telemetry:EnableLogging"] = "false",
                        ["Telemetry:EnableMetrics"] = "false",
                        ["Telemetry:EnableTracing"] = "false",
                        [$"{SettingsPrefix}Enabled"] = "true",
                        [$"{SettingsPrefix}Authority"] = provider.Authority,
                        [$"{SettingsPrefix}ClientId"] = OpenIdProviderStub.ClientId,
                        [$"{SettingsPrefix}ClientSecret"] = OpenIdProviderStub.ClientSecret,
                        [$"{SettingsPrefix}ContainerActionRole"] = ContainerActionRoleName,
                    };

        foreach (var (name, value) in settings)
        {
            _settings[name] = value;
        }
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Setting that turns the sign-in off again, with the provider still configured
    /// </summary>
    public static (string Name, string Value) Disabled => ($"{SettingsPrefix}Enabled", "false");

    /// <summary>
    /// Provider
    /// </summary>
    public OpenIdProviderStub Provider { get; }

    /// <summary>
    /// Clock of the application
    /// </summary>
    public AdvanceableTimeProvider Clock { get; } = new();

    /// <summary>
    /// Log entries that pass the configured levels
    /// </summary>
    public RecordingLoggerProvider Logs { get; } = new();

    /// <summary>
    /// Faults of the database's session table
    /// </summary>
    public SignInSessionFailingInterceptor SessionDatabase { get; } = new();

    /// <summary>
    /// Does the application run its cleanup job? The other jobs reach real services and never run
    /// </summary>
    public bool RunsCleanupJob { get; init; }

    /// <summary>
    /// Server that hands requests to the running application
    /// </summary>
    public InMemoryServer Server { get; private set; } = new();

    /// <summary>
    /// Cancellation token of the test
    /// </summary>
    public CancellationToken CancellationToken { get; private set; }

    /// <summary>
    /// Services of the running application
    /// </summary>
    public IServiceProvider Services => _application?.Services ?? throw new InvalidOperationException("The application has not been started");

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Describe whether the user of a request has the role for container actions
    /// </summary>
    /// <param name="context">Request</param>
    /// <param name="options">Options of the running application</param>
    /// <returns>Answer of the role page</returns>
    private static string DescribeRole(HttpContext context, IOptions<DockerUpdateGuardOptions> options)
    {
        return ContainerActionRole.IsProven(context.User, options.Value.Authentication) ? RoleGranted : RoleDenied;
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Change a setting; it takes effect at the next start
    /// </summary>
    /// <param name="name">Complete key of the setting</param>
    /// <param name="value">New value</param>
    public void ChangeSetting(string name, string value)
    {
        _settings[name] = value;
    }

    /// <summary>
    /// Start the application; a second call replaces the running instance by a new one on the same database
    /// </summary>
    /// <param name="cancellationToken">Cancellation token of the test</param>
    /// <returns>Task</returns>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await StopAsync();

        CancellationToken = cancellationToken;
        Server = new InMemoryServer();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
                                                   {
                                                       ApplicationName = typeof(SignInDefaults).Assembly.GetName().Name,
                                                       ContentRootPath = HostProjectDirectory.GetPath(),
                                                       EnvironmentName = Environments.Production,
                                                   });

        // The shipped settings alone, without the process environment
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddJsonFile(Path.Combine(HostProjectDirectory.GetPath(), "appsettings.json"), false, false);
        builder.Configuration.AddInMemoryCollection(_settings);
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(Logs);
        builder.WebHost.UseStaticWebAssets();
        AddServices(builder);

        _application = builder.Build();
        _application.UseDockerUpdateGuardWebInterface();
        _application.MapGet(UserPath, (HttpContext context) => context.User.Identity?.Name ?? string.Empty);
        _application.MapGet(FormTokenPath, (HttpContext context, IAntiforgery antiforgery) => antiforgery.GetAndStoreTokens(context).RequestToken);
        _application.MapGet(RolePath, DescribeRole);

        // Telemetry's hosted service, which would attach the tracing, does not run here
        _ = _application.Services.GetService<TracerProvider>();

        await _application.StartAsync(cancellationToken);
    }

    /// <summary>
    /// Create a browser that opens the application over plain HTTP by a name of the local network
    /// </summary>
    /// <returns>Browser without cookies</returns>
    public SignInBrowser CreateBrowser()
    {
        return CreateBrowser("http://dug.example.lan");
    }

    /// <summary>
    /// Create a browser
    /// </summary>
    /// <param name="origin">Scheme, host and port the application is opened with</param>
    /// <returns>Browser without cookies</returns>
    public SignInBrowser CreateBrowser(string origin)
    {
        return new SignInBrowser(this, new Uri(origin));
    }

    /// <summary>
    /// Create a database context of the application's database
    /// </summary>
    /// <returns>Database context</returns>
    public DockerUpdateGuardDbContext CreateDbContext()
    {
        return _database.CreateSortableTimestampDbContext(SessionDatabase);
    }

    /// <summary>
    /// Read the stored sessions
    /// </summary>
    /// <returns>Sessions</returns>
    public async Task<List<SignInSession>> GetStoredSessionsAsync()
    {
        var dbContext = CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            return await dbContext.SignInSessions.AsNoTracking()
                                                 .ToListAsync(CancellationToken);
        }
    }

    /// <summary>
    /// Let the deadlines of a request pass that waits for the silent provider
    /// </summary>
    /// <param name="request">Running request</param>
    /// <returns>Answer, which arrived within the 15 seconds a user may wait</returns>
    public async Task<BrowserResponse> CompleteDespiteSilentProviderAsync(Task<BrowserResponse> request)
    {
        await Task.WhenAny(Provider.Stalled, request);

        return await Clock.CompleteWithinAsync(request, TimeSpan.FromSeconds(15));
    }

    /// <summary>
    /// Let the deadline of a request pass whose session read may hang
    /// </summary>
    /// <param name="request">Running request</param>
    /// <returns>Answer, which arrived within the 5 seconds a read may take</returns>
    public async Task<BrowserResponse> CompleteDespiteSessionFaultAsync(Task<BrowserResponse> request)
    {
        await Task.WhenAny(SessionDatabase.Stalled, request);

        return await Clock.CompleteWithinAsync(request, TimeSpan.FromSeconds(5));
    }

    /// <summary>
    /// Register the application's services and replace what reaches outside the process
    /// </summary>
    /// <param name="builder">Application builder</param>
    private void AddServices(WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<TimeProvider>(Clock);
        builder.Services.AddDockerUpdateGuardHost(builder.Configuration);
        builder.Services.AddDockerUpdateGuardWebInterface();
        builder.Services.RemoveAll<IHostedService>();

        if (RunsCleanupJob)
        {
            builder.Services.AddHostedService<ScanCleanupBackgroundService>();
        }

        builder.Services.RemoveAll<DockerUpdateGuardDbContext>();
        builder.Services.AddScoped(_ => CreateDbContext());
        builder.Services.AddSingleton<IServer>(Server);
        builder.Services.Configure<OpenIdConnectOptions>(SignInDefaults.ProviderScheme, options => options.BackchannelHttpHandler = Provider);
        builder.Services.PostConfigure<KeyManagementOptions>(options => options.XmlRepository ??= new InMemoryXmlRepository());
    }

    /// <summary>
    /// Stop and dispose the running application
    /// </summary>
    /// <returns>Task</returns>
    private async Task StopAsync()
    {
        if (_application is not null)
        {
            await _application.StopAsync(CancellationToken.None);
            await _application.DisposeAsync();

            _application = null;
        }
    }

    #endregion // Methods

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await StopAsync();

        _database.Dispose();
        Provider.Dispose();
    }

    #endregion // IAsyncDisposable
}