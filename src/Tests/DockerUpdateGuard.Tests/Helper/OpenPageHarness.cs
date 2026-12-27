using System.Security.Claims;

using DockerUpdateGuard.Data;
using DockerUpdateGuard.SignIn;
using DockerUpdateGuard.Tests.Data;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Real session store and monitor on a SQLite database and a clock of the test, for pages opened under stored sessions
/// </summary>
internal sealed class OpenPageHarness : IDisposable
{
    #region Fields

    /// <summary>
    /// Cancellation token of the test
    /// </summary>
    private readonly CancellationToken _cancellationToken;

    /// <summary>
    /// Database of the sessions
    /// </summary>
    private readonly SqliteTestDatabase _database = new();

    /// <summary>
    /// Services of the store
    /// </summary>
    private readonly ServiceProvider _services;

    /// <summary>
    /// Pages created so far
    /// </summary>
    private readonly List<OpenPage> _pages = [];

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="cancellationToken">Cancellation token of the test</param>
    public OpenPageHarness(CancellationToken cancellationToken)
    {
        _cancellationToken = cancellationToken;

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddScoped<DockerUpdateGuardDbContext>(_ => _database.CreateSortableTimestampDbContext(SessionDatabase));
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<SignInSessionMonitor>();
        services.AddSingleton<SignInSessionStore>();

        _services = services.BuildServiceProvider();
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Clock of sessions and pages
    /// </summary>
    public AdvanceableTimeProvider Clock { get; } = new();

    /// <summary>
    /// Faults of the database's session table
    /// </summary>
    public SignInSessionFailingInterceptor SessionDatabase { get; } = new();

    /// <summary>
    /// Store of the sessions
    /// </summary>
    public SignInSessionStore Store => _services.GetRequiredService<SignInSessionStore>();

    /// <summary>
    /// Monitor of ended sessions
    /// </summary>
    public SignInSessionMonitor Monitor => _services.GetRequiredService<SignInSessionMonitor>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Store a session as a sign-in does and read its user as a page request does
    /// </summary>
    /// <param name="userName">Name of the user</param>
    /// <param name="lifetime">Lifetime of the session</param>
    /// <returns>Key of the session and its user, who carries the key</returns>
    public async Task<(string Key, ClaimsPrincipal User)> SignInAsync(string userName, TimeSpan lifetime)
    {
        var providerUser = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", $"{userName}-id"), new Claim("preferred_username", userName)], "provider"));
        var ticket = new AuthenticationTicket(SignInPrincipal.Create(providerUser),
                                              new AuthenticationProperties
                                              {
                                                  ExpiresUtc = Clock.GetUtcNow() + lifetime,
                                              },
                                              SignInDefaults.SessionScheme);
        var key = await Store.StoreAsync(ticket);
        var storedTicket = await Store.RetrieveAsync(key);

        Assert.IsNotNull(storedTicket, "The session must be readable before the actual test starts");

        return (key, storedTicket.Principal);
    }

    /// <summary>
    /// Create a page that is not open yet, as during the prerender
    /// </summary>
    /// <param name="user">User the page is requested by</param>
    /// <returns>Page, disposed with the harness</returns>
    public OpenPage CreatePage(ClaimsPrincipal user)
    {
        var page = new OpenPage(this, user, _cancellationToken);

        _pages.Add(page);

        return page;
    }

    /// <summary>
    /// Open a page and connect it, in the order of the platform
    /// </summary>
    /// <param name="user">User the page is opened by</param>
    /// <returns>Open page</returns>
    public async Task<OpenPage> OpenPageAsync(ClaimsPrincipal user)
    {
        var page = CreatePage(user);

        await page.OpenAsync();
        await page.ConnectAsync();

        return page;
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _pages.ForEach(page => page.Dispose());
        _services.Dispose();
        _database.Dispose();
    }

    #endregion // IDisposable
}