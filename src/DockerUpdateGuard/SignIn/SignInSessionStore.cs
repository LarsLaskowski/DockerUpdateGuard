using System.Security.Claims;
using System.Security.Cryptography;

using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace DockerUpdateGuard.SignIn;

/// <summary>
/// Keeps the sessions of signed-in users in the database
/// </summary>
public class SignInSessionStore : ITicketStore
{
    #region Const fields

    /// <summary>
    /// Purpose of the protector of the stored tickets
    /// </summary>
    private const string ProtectorPurpose = "DockerUpdateGuard.SignIn.SessionTicket";

    /// <summary>
    /// Random bytes of a session key
    /// </summary>
    private const int KeyByteCount = 32;

    #endregion // Const fields

    #region Fields

    /// <summary>
    /// Time a read or a removal may take
    /// </summary>
    private static readonly TimeSpan _databaseDeadline = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Marks a request whose stored session could not be read
    /// </summary>
    private static readonly object _unreadableItem = new();

    /// <summary>
    /// Service-scope factory
    /// </summary>
    private readonly IServiceScopeFactory _serviceScopeFactory;

    /// <summary>
    /// Protector of the stored tickets
    /// </summary>
    private readonly IDataProtectionProvider _dataProtectionProvider;

    /// <summary>
    /// Monitor told about ended sessions
    /// </summary>
    private readonly SignInSessionMonitor _monitor;

    /// <summary>
    /// Time provider
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Logger
    /// </summary>
    private readonly ILogger<SignInSessionStore> _logger;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="serviceScopeFactory">Service scope factory</param>
    /// <param name="dataProtectionProvider">Data protection provider</param>
    /// <param name="monitor">Monitor told about ended sessions</param>
    /// <param name="timeProvider">Time provider</param>
    /// <param name="logger">Logger</param>
    public SignInSessionStore(IServiceScopeFactory serviceScopeFactory,
                              IDataProtectionProvider dataProtectionProvider,
                              SignInSessionMonitor monitor,
                              TimeProvider timeProvider,
                              ILogger<SignInSessionStore> logger)
    {
        _serviceScopeFactory = serviceScopeFactory;
        _dataProtectionProvider = dataProtectionProvider;
        _monitor = monitor;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    #endregion // Constructors

    #region Static methods

    /// <summary>
    /// Whether the stored session of the request could not be read
    /// </summary>
    /// <param name="context">Request</param>
    /// <returns><see langword="true"/> when the read failed</returns>
    public static bool IsUnreadable(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.Items.ContainsKey(_unreadableItem);
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Create the protector of the stored tickets
    /// </summary>
    /// <returns>Protector</returns>
    private IDataProtector CreateProtector()
    {
        return _dataProtectionProvider.CreateProtector(ProtectorPurpose);
    }

    /// <summary>
    /// Read the ticket of a stored session
    /// </summary>
    /// <param name="key">Key of the session</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Ticket, or null when there is no valid session</returns>
    private async Task<AuthenticationTicket?> ReadTicketAsync(string key, CancellationToken cancellationToken)
    {
        var scope = _serviceScopeFactory.CreateAsyncScope();

        await using (scope.ConfigureAwait(false))
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<DockerUpdateGuardDbContext>();
            var session = await dbContext.SignInSessions.AsNoTracking()
                                                        .FirstOrDefaultAsync(entity => entity.Key == key, cancellationToken)
                                                        .ConfigureAwait(false);

            if (session is null || session.ExpiresAtUtc <= _timeProvider.GetUtcNow())
            {
                return null;
            }

            try
            {
                return TicketSerializer.Default.Deserialize(CreateProtector().Unprotect(session.ProtectedTicket));
            }
            catch (CryptographicException)
            {
                return null;
            }
        }
    }

    #endregion // Methods

    #region ITicketStore

    /// <inheritdoc/>
    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);

        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(KeyByteCount));
        var scope = _serviceScopeFactory.CreateAsyncScope();

        await using (scope.ConfigureAwait(false))
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<DockerUpdateGuardDbContext>();

            dbContext.SignInSessions.Add(new SignInSession
                                         {
                                             Key = key,
                                             ProtectedTicket = CreateProtector().Protect(TicketSerializer.Default.Serialize(ticket)),
                                             ExpiresAtUtc = ticket.Properties.ExpiresUtc ?? _timeProvider.GetUtcNow(),
                                         });

            await dbContext.SaveChangesAsync()
                           .ConfigureAwait(false);
        }

        return key;
    }

    /// <inheritdoc/>
    public async Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);

        var scope = _serviceScopeFactory.CreateAsyncScope();

        await using (scope.ConfigureAwait(false))
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<DockerUpdateGuardDbContext>();
            var session = await dbContext.SignInSessions.FirstOrDefaultAsync(entity => entity.Key == key)
                                                        .ConfigureAwait(false);

            // A removed session must not come back
            if (session is not null)
            {
                session.ProtectedTicket = CreateProtector().Protect(TicketSerializer.Default.Serialize(ticket));
                session.ExpiresAtUtc = ticket.Properties.ExpiresUtc ?? _timeProvider.GetUtcNow();

                await dbContext.SaveChangesAsync()
                               .ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc/>
    public Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        return RetrieveAsync(key, null!, CancellationToken.None);
    }

    /// <inheritdoc/>
    public async Task<AuthenticationTicket?> RetrieveAsync(string key, HttpContext httpContext, CancellationToken cancellationToken)
    {
        using (var deadline = new CancellationTokenSource(_databaseDeadline, _timeProvider))
        {
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, cancellationToken))
            {
                try
                {
                    var ticket = await ReadTicketAsync(key, linked.Token).ConfigureAwait(false);

                    (ticket?.Principal.Identity as ClaimsIdentity)?.AddClaim(new Claim(SignInDefaults.SessionKeyClaim, key));

                    return ticket;
                }
                catch (Exception exception) when (cancellationToken.IsCancellationRequested == false)
                {
                    _logger.SignInSessionNotAccessible(exception);

                    httpContext?.Items[_unreadableItem] = true;

                    return null;
                }
            }
        }
    }

    /// <inheritdoc/>
    public async Task RemoveAsync(string key)
    {
        try
        {
            using (var deadline = new CancellationTokenSource(_databaseDeadline, _timeProvider))
            {
                var scope = _serviceScopeFactory.CreateAsyncScope();

                await using (scope.ConfigureAwait(false))
                {
                    var dbContext = scope.ServiceProvider.GetRequiredService<DockerUpdateGuardDbContext>();

                    await dbContext.SignInSessions.Where(entity => entity.Key == key)
                                                  .ExecuteDeleteAsync(deadline.Token)
                                                  .ConfigureAwait(false);
                }
            }
        }
        catch (Exception exception)
        {
            _logger.SignInSessionNotAccessible(exception);

            throw;
        }
        finally
        {
            // Also after a failure: the removal may have been committed, and a second attempt would tell nobody
            _monitor.End(key);
        }
    }

    #endregion // ITicketStore
}