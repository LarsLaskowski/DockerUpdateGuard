using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;

namespace DockerUpdateGuard.SignIn;

/// <summary>
/// Keeps the sessions of signed-in users in the database
/// </summary>
public class SignInSessionStore : ITicketStore
{
    #region Const fields

    // Skeleton: removed with the implementation

    /// <summary>
    /// Message of the members that are not implemented yet
    /// </summary>
    private const string NotImplementedMessage = "Skeleton: not implemented";

    #endregion // Const fields

    #region Fields

#pragma warning disable S4487 // Skeleton: removed with the implementation
    /// <summary>
    /// Service-scope factory
    /// </summary>
    private readonly IServiceScopeFactory _serviceScopeFactory;

    /// <summary>
    /// Provider of the protector of the stored tickets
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
#pragma warning restore S4487 // Skeleton: removed with the implementation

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
        throw new InvalidOperationException(NotImplementedMessage);
    }

    #endregion // Static methods

    #region ITicketStore

    /// <inheritdoc/>
    public Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        throw new InvalidOperationException(NotImplementedMessage);
    }

    /// <inheritdoc/>
    public Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        throw new InvalidOperationException(NotImplementedMessage);
    }

    /// <inheritdoc/>
    public Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        throw new InvalidOperationException(NotImplementedMessage);
    }

    /// <inheritdoc/>
    public Task<AuthenticationTicket?> RetrieveAsync(string key, HttpContext httpContext, CancellationToken cancellationToken)
    {
        throw new InvalidOperationException(NotImplementedMessage);
    }

    /// <inheritdoc/>
    public Task RemoveAsync(string key)
    {
        throw new InvalidOperationException(NotImplementedMessage);
    }

    #endregion // ITicketStore
}