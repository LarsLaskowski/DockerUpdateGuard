using System.Security.Claims;

using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Portainer.Data;

namespace DockerUpdateGuard.Portainer.Interfaces;

/// <summary>
/// Container action service contract
/// </summary>
public interface IContainerActionService
{
    #region Methods

    /// <summary>
    /// Determine which container actions are available for a container
    /// </summary>
    /// <param name="dockerInstanceId">Docker instance identifier</param>
    /// <param name="containerId">Container identifier</param>
    /// <param name="user">Signed-in user, or null without one</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Availability data</returns>
    Task<ContainerActionAvailabilityData> GetAvailabilityAsync(Guid dockerInstanceId, string containerId, ClaimsPrincipal? user, CancellationToken cancellationToken = default);

    /// <summary>
    /// Execute a container action and record it as an action run
    /// </summary>
    /// <param name="dockerInstanceId">Docker instance identifier</param>
    /// <param name="containerId">Container identifier</param>
    /// <param name="actionType">Action type</param>
    /// <param name="user">Signed-in user, or null without one</param>
    /// <returns>Run result</returns>
    Task<ContainerActionRunResultData> ExecuteAsync(Guid dockerInstanceId, string containerId, ContainerActionType actionType, ClaimsPrincipal? user);

    #endregion // Methods
}