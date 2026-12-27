using System.Security.Claims;

using DockerUpdateGuard.Configuration;

using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.Portainer;

/// <summary>
/// Decides who may run container actions and which name their runs record
/// </summary>
public sealed class ContainerActionAccess
{
    #region Fields

#pragma warning disable S4487 // Skeleton: removed with the implementation
    /// <summary>
    /// Options as read at startup
    /// </summary>
    private readonly IOptions<DockerUpdateGuardOptions> _options;
#pragma warning restore S4487

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="options">Application options</param>
    public ContainerActionAccess(IOptions<DockerUpdateGuardOptions> options)
    {
        _options = options;
    }

    #endregion // Constructors

    #region Methods

#pragma warning disable S2325 // Skeleton: removed with the implementation
    /// <summary>
    /// Check whether a user may run container actions
    /// </summary>
    /// <param name="user">Signed-in user, or null without one</param>
    /// <returns>True if the user may run container actions</returns>
    public bool IsAllowed(ClaimsPrincipal? user)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }
#pragma warning restore S2325

#pragma warning disable S2325 // Skeleton: removed with the implementation
    /// <summary>
    /// Get the name that a run of an action records as requester
    /// </summary>
    /// <param name="user">Signed-in user, or null without one</param>
    /// <returns>Requester, or null without a signed-in user</returns>
    public string? GetRequester(ClaimsPrincipal? user)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }
#pragma warning restore S2325

    #endregion // Methods
}