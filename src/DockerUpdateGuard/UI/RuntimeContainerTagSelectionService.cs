using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Enums;

using Microsoft.EntityFrameworkCore;

namespace DockerUpdateGuard.UI;

/// <summary>
/// Runtime container manual tag selection command service
/// </summary>
public class RuntimeContainerTagSelectionService : IRuntimeContainerTagSelectionService
{
    #region Fields

    /// <summary>
    /// Database context
    /// </summary>
    private readonly DockerUpdateGuardDbContext _dbContext;

    /// <summary>
    /// Clock of the pin timestamps
    /// </summary>
    private readonly TimeProvider _timeProvider;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="timeProvider">Time provider</param>
    public RuntimeContainerTagSelectionService(DockerUpdateGuardDbContext dbContext, TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
    }

    #endregion // Constructors

    #region Methods

    /// <summary>
    /// Detach all tracked pins, so every call reads the stored row afresh and a failed write is never repeated
    /// </summary>
    private void DetachSelections()
    {
        foreach (var entry in _dbContext.ChangeTracker.Entries<RuntimeContainerTagSelection>().ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    #endregion // Methods

    #region IRuntimeContainerTagSelectionService

    /// <inheritdoc/>
    public async Task SaveSelectionAsync(Guid dockerInstanceId,
                                         string containerId,
                                         string tag,
                                         string? digest,
                                         CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(containerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);

        try
        {
            var latestSnapshot = await _dbContext.ContainerSnapshots.Include(entity => entity.ImageVersion.RegistryRepository)
                                                                    .AsNoTracking()
                                                                    .OrderByDescending(entity => entity.RecordedAtUtc)
                                                                    .FirstOrDefaultAsync(entity => entity.DockerInstanceId == dockerInstanceId
                                                                                                   && entity.ContainerId == containerId,
                                                                                         cancellationToken)
                                                                    .ConfigureAwait(false) ?? throw new InvalidOperationException($"Runtime container '{dockerInstanceId}/{containerId}' was not found");

            var selection = await _dbContext.RuntimeContainerTagSelections
                                            .SingleOrDefaultAsync(entity => entity.DockerInstanceId == dockerInstanceId
                                                                            && entity.ContainerId == containerId,
                                                                  cancellationToken)
                                            .ConfigureAwait(false);

            if (selection is null)
            {
                selection = new RuntimeContainerTagSelection
                            {
                                DockerInstanceId = dockerInstanceId,
                                ContainerId = containerId,
                            };
                _dbContext.RuntimeContainerTagSelections.Add(selection);
            }

            selection.RegistryRepositoryId = latestSnapshot.ImageVersion.RegistryRepositoryId;
            selection.Tag = tag.Trim();

            // The column is required and EF Core does not pass null to the value converter; empty is read back as null
            selection.Digest = string.IsNullOrWhiteSpace(digest) ? string.Empty : digest.Trim();
            selection.SelectedAtUtc = _timeProvider.GetUtcNow();

            await _dbContext.SaveChangesAsync(cancellationToken)
                            .ConfigureAwait(false);
        }
        finally
        {
            DetachSelections();
        }
    }

    /// <inheritdoc/>
    public async Task ClearSelectionAsync(Guid dockerInstanceId, string containerId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(containerId);

        try
        {
            var selection = await _dbContext.RuntimeContainerTagSelections
                                            .SingleOrDefaultAsync(entity => entity.DockerInstanceId == dockerInstanceId
                                                                            && entity.ContainerId == containerId,
                                                                  cancellationToken)
                                            .ConfigureAwait(false);

            if (selection is null)
            {
                return;
            }

            _dbContext.RuntimeContainerTagSelections.Remove(selection);

            await _dbContext.SaveChangesAsync(cancellationToken)
                            .ConfigureAwait(false);
        }
        finally
        {
            DetachSelections();
        }
    }

    /// <inheritdoc/>
    public async Task<ContainerUpdateTargetData?> GetEffectiveTargetAsync(Guid dockerInstanceId, string containerId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(containerId);

        var latestSnapshot = await _dbContext.ContainerSnapshots.Include(entity => entity.ImageVersion)
                                                                .Include(entity => entity.ScanRun)
                                                                .AsNoTracking()
                                                                .OrderByDescending(entity => entity.RecordedAtUtc)
                                                                .FirstOrDefaultAsync(entity => entity.DockerInstanceId == dockerInstanceId
                                                                                               && entity.ContainerId == containerId,
                                                                                     cancellationToken)
                                                                .ConfigureAwait(false);

        if (latestSnapshot is null || latestSnapshot.UpdateAssessmentStatus != UpdateAssessmentStatus.UpdateAvailable)
        {
            return null;
        }

        var pin = await _dbContext.RuntimeContainerTagSelections.AsNoTracking()
                                                                .SingleOrDefaultAsync(entity => entity.DockerInstanceId == dockerInstanceId
                                                                                                && entity.ContainerId == containerId,
                                                                                      cancellationToken)
                                                                .ConfigureAwait(false);

        if (ContainerPinAssessment.GetState(pin, latestSnapshot) != ContainerPinState.Applies)
        {
            return null;
        }

        return await _dbContext.UpdateFindings.Where(entity => entity.ContainerSnapshotId == latestSnapshot.Id
                                                               && entity.IsActive
                                                               && entity.Type == UpdateFindingType.RuntimeImageUpdate
                                                               && entity.RecommendedImageVersion != null)
                                              .Select(entity => new ContainerUpdateTargetData
                                                                {
                                                                    Tag = entity.RecommendedImageVersion!.Tag,
                                                                    Digest = entity.RecommendedImageVersion.Digest,
                                                                })
                                              .FirstOrDefaultAsync(cancellationToken)
                                              .ConfigureAwait(false);
    }

    #endregion // IRuntimeContainerTagSelectionService
}