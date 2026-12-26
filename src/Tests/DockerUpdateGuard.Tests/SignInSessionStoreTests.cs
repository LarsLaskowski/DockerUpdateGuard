using System.Security.Claims;
using System.Text;

using DockerUpdateGuard.Data;
using DockerUpdateGuard.SignIn;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="SignInSessionStore"/>
/// </summary>
[TestClass]
public class SignInSessionStoreTests
{
    #region Properties

    /// <summary>
    /// Test context providing information about and functionality for the current test run
    /// </summary>
    public TestContext TestContext { get; set; }

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Create the services the store takes its database context from
    /// </summary>
    /// <param name="database">Database</param>
    /// <param name="interceptors">Interceptors of the contexts</param>
    /// <returns>Services</returns>
    private static ServiceProvider CreateServices(SqliteTestDatabase database, params SignInSessionFailingInterceptor[] interceptors)
    {
        var services = new ServiceCollection();

        services.AddScoped<DockerUpdateGuardDbContext>(_ => database.CreateSortableTimestampDbContext(interceptors));

        return services.BuildServiceProvider();
    }

    /// <summary>
    /// Create the store
    /// </summary>
    /// <param name="services">Services with the database context</param>
    /// <param name="clock">Clock</param>
    /// <param name="logger">Logger</param>
    /// <returns>Store</returns>
    private static SignInSessionStore CreateStore(ServiceProvider services, AdvanceableTimeProvider clock, TestLogger<SignInSessionStore> logger)
    {
        return new SignInSessionStore(services.GetRequiredService<IServiceScopeFactory>(),
                                      new EphemeralDataProtectionProvider(),
                                      new SignInSessionMonitor(),
                                      clock,
                                      logger);
    }

    /// <summary>
    /// Create a session of a user
    /// </summary>
    /// <param name="expiresAtUtc">Expiry</param>
    /// <param name="userName">User name</param>
    /// <returns>Session</returns>
    private static AuthenticationTicket CreateTicket(DateTimeOffset expiresAtUtc, string userName = "alice")
    {
        var properties = new AuthenticationProperties
                         {
                             ExpiresUtc = expiresAtUtc,
                         };
        var identity = new ClaimsIdentity([new Claim("sub", $"{userName}-id"), new Claim("name", userName)], "provider", "name", "role");

        return new AuthenticationTicket(new ClaimsPrincipal(identity), properties, SignInDefaults.SessionScheme);
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify a sign-in stores the ID token as its only token, and nothing of the session readable in the database
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC15")]
    public async Task SignInSessionStoreKeepsOnlyIdTokenEncryptedAsync()
    {
        var harness = new SignInHarness(new OpenIdProviderStub());

        await using (harness)
        {
            await harness.StartAsync(TestContext.CancellationToken);
            await harness.CreateBrowser().SignInSuccessfullyAsync();

            var session = Assert.ContainsSingle(await harness.GetStoredSessionsAsync(), "One sign-in must store one session");
            var store = harness.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
                                        .Get(SignInDefaults.SessionScheme)
                                        .SessionStore;

            Assert.IsNotNull(store, "The session must be kept outside the cookie");

            var ticket = await store.RetrieveAsync(session.Key, TestContext.CancellationToken);
            var storedText = Encoding.Latin1.GetString(session.ProtectedTicket);
            var otherSecrets = harness.Provider.IssuedSecrets.Where(secret => secret != harness.Provider.LastIdToken);

            Assert.IsNotNull(ticket, "The stored session must be readable by the application");
            Assert.AreSequenceEqual(["id_token"], ticket.Properties.GetTokens().Select(token => token.Name), "Access and refresh token must not be kept");
            Assert.AreEqual(harness.Provider.LastIdToken, ticket.Properties.GetTokenValue("id_token"), "The sign-out needs the ID token unchanged");
            Assert.IsEmpty(ticket.Properties.Items.Values.Intersect(otherSecrets), "No code, access or refresh token may be kept under another name");
            Assert.AreEqual(64, session.Key.Length, "The key must carry 256 random bits");
            Assert.DoesNotContain(harness.Provider.LastIdToken, storedText, "The ID token must not be readable in the database");
            Assert.DoesNotContain("alice", storedText, "The user must not be readable in the database");
        }
    }

    /// <summary>
    /// Verify a session past its expiry is no session, even while its row still exists
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC15")]
    public async Task SignInSessionStoreExpiredSessionIsNoSessionAsync()
    {
        var clock = new AdvanceableTimeProvider();

        using (var database = new SqliteTestDatabase())
        {
            var services = CreateServices(database);

            await using (services)
            {
                var store = CreateStore(services, clock, new TestLogger<SignInSessionStore>());
                var key = await store.StoreAsync(CreateTicket(clock.GetUtcNow().AddMinutes(5)));

                clock.Advance(TimeSpan.FromMinutes(4));

                var ticketBefore = await store.RetrieveAsync(key);

                clock.Advance(TimeSpan.FromMinutes(1.5));

                var ticketAfter = await store.RetrieveAsync(key);

                Assert.AreEqual("alice", ticketBefore?.Principal.Identity?.Name, "The session must be valid until its expiry");
                Assert.IsNull(ticketAfter, "An expired session must not sign anyone in");
            }
        }
    }

    /// <summary>
    /// Verify a stored session whose protection keys are gone is no session, instead of a failure of the database
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC15")]
    public async Task SignInSessionStoreUndecryptableSessionIsNoSessionAsync()
    {
        var clock = new AdvanceableTimeProvider();
        var logger = new TestLogger<SignInSessionStore>();

        using (var database = new SqliteTestDatabase())
        {
            var services = CreateServices(database);

            await using (services)
            {
                var context = new DefaultHttpContext();
                var key = await CreateStore(services, clock, logger).StoreAsync(CreateTicket(clock.GetUtcNow().AddMinutes(5)));

                var ticket = await CreateStore(services, clock, logger).RetrieveAsync(key, context, TestContext.CancellationToken);

                Assert.IsNull(ticket, "A session nobody can decrypt must not sign anyone in");
                Assert.IsFalse(SignInSessionStore.IsUnreadable(context), "The user must be able to sign in again instead of ending on the error page");
                Assert.IsEmpty(logger.Entries, "The database has answered, so no failure of it may be logged");
            }
        }
    }

    /// <summary>
    /// Verify a renewed session keeps its key and gets the user and the expiry of the new ticket
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC15")]
    public async Task SignInSessionStoreRenewedSessionHasNewTicketAndExpiryAsync()
    {
        var clock = new AdvanceableTimeProvider();

        using (var database = new SqliteTestDatabase())
        {
            var services = CreateServices(database);

            await using (services)
            {
                var store = CreateStore(services, clock, new TestLogger<SignInSessionStore>());
                var key = await store.StoreAsync(CreateTicket(clock.GetUtcNow().AddMinutes(5)));

                await store.RenewAsync(key, CreateTicket(clock.GetUtcNow().AddMinutes(10), "alice renewed"));

                clock.Advance(TimeSpan.FromMinutes(9));

                var ticketBefore = await store.RetrieveAsync(key);

                clock.Advance(TimeSpan.FromMinutes(1));

                var ticketAfter = await store.RetrieveAsync(key);

                Assert.AreEqual("alice renewed", ticketBefore?.Principal.Identity?.Name, "The new ticket must replace the stored one until its own expiry");
                Assert.IsNull(ticketAfter, "The session must end at the expiry of the new ticket");
            }
        }
    }

    /// <summary>
    /// Verify the renewal of a session that was removed meanwhile does not bring it back
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC15")]
    public async Task SignInSessionStoreRenewalOfRemovedSessionStoresNothingAsync()
    {
        var clock = new AdvanceableTimeProvider();

        using (var database = new SqliteTestDatabase())
        {
            var services = CreateServices(database);

            await using (services)
            {
                var store = CreateStore(services, clock, new TestLogger<SignInSessionStore>());
                var ticket = CreateTicket(clock.GetUtcNow().AddMinutes(5));
                var key = await store.StoreAsync(ticket);

                await store.RemoveAsync(key);
                await store.RenewAsync(key, ticket);

                Assert.IsNull(await store.RetrieveAsync(key), "A request that was running during the sign-out must not undo it");
            }
        }
    }

    /// <summary>
    /// Verify a read the browser gave up is cancelled without a log entry and without marking the session as unreadable
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC15")]
    public async Task SignInSessionStoreAbortedReadIsNotLoggedAsync()
    {
        var clock = new AdvanceableTimeProvider();
        var interceptor = new SignInSessionFailingInterceptor();
        var logger = new TestLogger<SignInSessionStore>();

        using (var database = new SqliteTestDatabase())
            using (var abort = new CancellationTokenSource())
            {
                var services = CreateServices(database, interceptor);

                await using (services)
                {
                    var store = CreateStore(services, clock, logger);
                    var context = new DefaultHttpContext();
                    var key = await store.StoreAsync(CreateTicket(clock.GetUtcNow().AddMinutes(5)));

                    interceptor.Fault = SessionDatabaseFault.ReadHangs;

                    var read = store.RetrieveAsync(key, context, abort.Token);

                    await Task.WhenAny(interceptor.Stalled, read);
                    await abort.CancelAsync();

                    await Assert.ThrowsAsync<OperationCanceledException>(() => read, "The platform must learn that the request was aborted");
                    Assert.IsEmpty(logger.Entries, "A browser that closes a connection is no failure of the database");
                    Assert.IsFalse(SignInSessionStore.IsUnreadable(context), "Only a failed read marks the session as unreadable");
                }
            }
    }

    #endregion // Methods
}