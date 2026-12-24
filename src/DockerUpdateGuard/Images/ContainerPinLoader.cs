using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Docker;

namespace DockerUpdateGuard.Images;

/// <summary>
/// Loading of the pinned tags of a Docker instance
/// </summary>
internal static class ContainerPinLoader
{
    #region Static methods

    /// <summary>
    /// Load the pins of the discovered containers and move the pins of replaced containers
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="dockerInstanceId">Docker instance identifier</param>
    /// <param name="containers">Discovered containers</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Pins by container identifier</returns>
    public static Task<IReadOnlyDictionary<string, RuntimeContainerTagSelection>> LoadAsync(DockerUpdateGuardDbContext dbContext,
                                                                                            Guid dockerInstanceId,
                                                                                            IReadOnlyList<RuntimeContainerDescriptor> containers,
                                                                                            CancellationToken cancellationToken)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Static methods
}