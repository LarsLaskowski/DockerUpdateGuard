using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Docker;

using Microsoft.EntityFrameworkCore;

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
    public static async Task<IReadOnlyDictionary<string, RuntimeContainerTagSelection>> LoadAsync(DockerUpdateGuardDbContext dbContext,
                                                                                                  Guid dockerInstanceId,
                                                                                                  IReadOnlyList<RuntimeContainerDescriptor> containers,
                                                                                                  CancellationToken cancellationToken)
    {
        var pins = await dbContext.RuntimeContainerTagSelections.AsNoTracking()
                                                                .Where(entity => entity.DockerInstanceId == dockerInstanceId)
                                                                .ToDictionaryAsync(entity => entity.ContainerId,
                                                                                   StringComparer.Ordinal,
                                                                                   cancellationToken)
                                                                .ConfigureAwait(false);
        var discoveredContainerIds = containers.Select(entity => entity.ContainerId)
                                               .ToHashSet(StringComparer.Ordinal);

        if (pins.Keys.All(discoveredContainerIds.Contains))
        {
            return pins;
        }

        var unpinnedContainers = containers.Where(entity => pins.ContainsKey(entity.ContainerId) == false)
                                           .ToList();
        var unpinnedContainerIds = unpinnedContainers.Select(entity => entity.ContainerId)
                                                     .ToList();
        var recordedContainerIds = await dbContext.ContainerSnapshots.Where(entity => entity.DockerInstanceId == dockerInstanceId
                                                                                      && unpinnedContainerIds.Contains(entity.ContainerId))
                                                                     .Select(entity => entity.ContainerId)
                                                                     .Distinct()
                                                                     .ToListAsync(cancellationToken)
                                                                     .ConfigureAwait(false);

        foreach (var container in unpinnedContainers.Where(entity => recordedContainerIds.Contains(entity.ContainerId, StringComparer.Ordinal) == false))
        {
            var predecessorId = await LoadLatestContainerIdAsync(dbContext,
                                                                 dockerInstanceId,
                                                                 container.Name,
                                                                 cancellationToken).ConfigureAwait(false);

            if (predecessorId is null
                || discoveredContainerIds.Contains(predecessorId)
                || pins.Remove(predecessorId, out var pin) == false)
            {
                continue;
            }

            if (await TryMoveAsync(dbContext, pin, container.ContainerId, cancellationToken).ConfigureAwait(false))
            {
                pins.Add(container.ContainerId, pin);
            }
        }

        return pins;
    }

    /// <summary>
    /// Load the container identifier of the latest snapshot recorded under a name
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="dockerInstanceId">Docker instance identifier</param>
    /// <param name="containerName">Container name</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Container identifier, or null without a snapshot of that name</returns>
    private static async Task<string?> LoadLatestContainerIdAsync(DockerUpdateGuardDbContext dbContext,
                                                                  Guid dockerInstanceId,
                                                                  string containerName,
                                                                  CancellationToken cancellationToken)
    {
        var snapshots = await dbContext.ContainerSnapshots.Where(entity => entity.DockerInstanceId == dockerInstanceId
                                                                           && entity.Name == containerName)
                                                          .Select(entity => new
                                                                            {
                                                                                entity.ContainerId,
                                                                                entity.RecordedAtUtc,
                                                                            })
                                                          .ToListAsync(cancellationToken)
                                                          .ConfigureAwait(false);

        return snapshots.OrderByDescending(entity => entity.RecordedAtUtc)
                        .Select(entity => entity.ContainerId)
                        .FirstOrDefault();
    }

    /// <summary>
    /// Move a pin to another container and save it at once, writing the container identifier only
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="pin">Untracked pin</param>
    /// <param name="containerId">Identifier of the new container</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>False when the pin was cleared meanwhile</returns>
    private static async Task<bool> TryMoveAsync(DockerUpdateGuardDbContext dbContext,
                                                 RuntimeContainerTagSelection pin,
                                                 string containerId,
                                                 CancellationToken cancellationToken)
    {
        var entry = dbContext.Attach(pin);

        try
        {
            pin.ContainerId = containerId;

            await dbContext.SaveChangesAsync(cancellationToken)
                           .ConfigureAwait(false);

            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
        finally
        {
            entry.State = EntityState.Detached;
        }
    }

    #endregion // Static methods
}