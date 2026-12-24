using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;

using Microsoft.EntityFrameworkCore;

namespace DockerUpdateGuard.UI;

/// <summary>
/// Queries of the view service that depend on the state of observed images
/// </summary>
internal static class ObservedImageStateQueries
{
    #region Static methods

    /// <summary>
    /// Count the enabled observed images of a registration source
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="source">Registration source</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Number of enabled images</returns>
    public static Task<int> CountEnabledAsync(DockerUpdateGuardDbContext dbContext, RegistrationSource source, CancellationToken cancellationToken)
    {
        return dbContext.ObservedImages.CountAsync(entity => entity.Source == source && entity.IsEnabled, cancellationToken);
    }

    /// <summary>
    /// Read the ignored observed images ordered by name
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Ignored observed images</returns>
    public static async Task<IReadOnlyList<IgnoredObservedImageData>> LoadIgnoredAsync(DockerUpdateGuardDbContext dbContext, CancellationToken cancellationToken)
    {
        var ignoredImages = await dbContext.ObservedImages.Include(entity => entity.CurrentImageVersion.RegistryRepository)
                                                          .Where(entity => entity.StateReason == ObservedImageStateReason.Ignored)
                                                          .AsNoTracking()
                                                          .ToListAsync(cancellationToken)
                                                          .ConfigureAwait(false);

        return [
                   .. ignoredImages.OrderBy(entity => entity.Name, StringComparer.OrdinalIgnoreCase)
                                   .ThenBy(entity => entity.Id)
                                   .Select(entity => new IgnoredObservedImageData
                                                     {
                                                         Id = entity.Id,
                                                         Name = entity.Name,
                                                         Repository = $"{entity.CurrentImageVersion.RegistryRepository.Registry}/{entity.CurrentImageVersion.RegistryRepository.Repository}",
                                                         IgnoredAtUtc = entity.StateChangedAtUtc,
                                                     })
               ];
    }

    #endregion // Static methods
}