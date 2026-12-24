using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace DockerUpdateGuard.Images;

/// <summary>
/// Disables, enables, deletes and restores observed images
/// </summary>
public class ObservedImageManagementService : IObservedImageManagementService
{
    #region Constants

    /// <summary>
    /// Message of an action on an unknown image
    /// </summary>
    private const string UnknownImageMessage = "The observed image does not exist";

    /// <summary>
    /// Message of enabling an ignored image
    /// </summary>
    private const string IgnoredImageMessage = "The image is ignored; restore it on the My Images page";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Database context
    /// </summary>
    private readonly DockerUpdateGuardDbContext _dbContext;

    /// <summary>
    /// Image-scan orchestrator
    /// </summary>
    private readonly IImageScanOrchestrator _imageScanOrchestrator;

    /// <summary>
    /// Time provider
    /// </summary>
    private readonly TimeProvider _timeProvider;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="imageScanOrchestrator">Image-scan orchestrator</param>
    /// <param name="timeProvider">Time provider</param>
    public ObservedImageManagementService(DockerUpdateGuardDbContext dbContext,
                                          IImageScanOrchestrator imageScanOrchestrator,
                                          TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _imageScanOrchestrator = imageScanOrchestrator;
        _timeProvider = timeProvider;
    }

    #endregion // Constructors

    #region Methods

    /// <summary>
    /// Load an observed image that must exist
    /// </summary>
    /// <param name="observedImageId">Observed image identifier</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Observed image</returns>
    /// <exception cref="ReportableException">The image does not exist</exception>
    private async Task<ObservedImage> GetRequiredImageAsync(Guid observedImageId, CancellationToken cancellationToken)
    {
        var observedImage = await FindImageAsync(observedImageId, cancellationToken).ConfigureAwait(false);

        return observedImage ?? throw new ReportableException(UnknownImageMessage);
    }

    /// <summary>
    /// Load an observed image
    /// </summary>
    /// <param name="observedImageId">Observed image identifier</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Observed image, or null when it does not exist</returns>
    private Task<ObservedImage?> FindImageAsync(Guid observedImageId, CancellationToken cancellationToken)
    {
        return _dbContext.ObservedImages.SingleOrDefaultAsync(entity => entity.Id == observedImageId, cancellationToken);
    }

    /// <summary>
    /// Set the state of an image and save it
    /// </summary>
    /// <param name="observedImage">Observed image</param>
    /// <param name="stateReason">Reason of the new state</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task SaveStateAsync(ObservedImage observedImage, ObservedImageStateReason stateReason, CancellationToken cancellationToken)
    {
        observedImage.SetState(stateReason, _timeProvider.GetUtcNow());

        await _dbContext.SaveChangesAsync(cancellationToken)
                        .ConfigureAwait(false);
    }

    /// <summary>
    /// Save an image as enabled and then scan it
    /// </summary>
    /// <param name="observedImage">Observed image</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task EnableAndScanAsync(ObservedImage observedImage, CancellationToken cancellationToken)
    {
        await SaveStateAsync(observedImage, ObservedImageStateReason.None, cancellationToken).ConfigureAwait(false);

        await _imageScanOrchestrator.ScanAsync(observedImage.Id, ScanTriggerSource.Manual, cancellationToken)
                                    .ConfigureAwait(false);
    }

    /// <summary>
    /// Remove an image and deactivate its active update findings in one save
    /// </summary>
    /// <param name="observedImage">Observed image</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task RemoveImageAsync(ObservedImage observedImage, CancellationToken cancellationToken)
    {
        var activeFindings = await _dbContext.UpdateFindings.Where(entity => entity.ObservedImageId == observedImage.Id && entity.IsActive)
                                                            .ToListAsync(cancellationToken)
                                                            .ConfigureAwait(false);
        var now = _timeProvider.GetUtcNow();

        foreach (var activeFinding in activeFindings)
        {
            activeFinding.IsActive = false;
            activeFinding.ResolvedAtUtc = now;
        }

        _dbContext.ObservedImages.Remove(observedImage);

        await _dbContext.SaveChangesAsync(cancellationToken)
                        .ConfigureAwait(false);
    }

    #endregion // Methods

    #region IObservedImageManagementService

    /// <inheritdoc/>
    public async Task DisableAsync(Guid observedImageId, CancellationToken cancellationToken = default)
    {
        var observedImage = await GetRequiredImageAsync(observedImageId, cancellationToken).ConfigureAwait(false);

        if (observedImage.StateReason is ObservedImageStateReason.None or ObservedImageStateReason.MissingFromAccount)
        {
            await SaveStateAsync(observedImage, ObservedImageStateReason.DisabledByUser, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async Task EnableAsync(Guid observedImageId, CancellationToken cancellationToken = default)
    {
        var observedImage = await GetRequiredImageAsync(observedImageId, cancellationToken).ConfigureAwait(false);

        if (observedImage.StateReason == ObservedImageStateReason.Ignored)
        {
            throw new ReportableException(IgnoredImageMessage);
        }

        if (observedImage.StateReason != ObservedImageStateReason.None)
        {
            await EnableAndScanAsync(observedImage, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async Task DeleteAsync(Guid observedImageId, CancellationToken cancellationToken = default)
    {
        var observedImage = await FindImageAsync(observedImageId, cancellationToken).ConfigureAwait(false);

        if (observedImage is null)
        {
            return;
        }

        if (observedImage.Source == RegistrationSource.Discovery)
        {
            // SetState leaves an image that is ignored already as it is
            await SaveStateAsync(observedImage, ObservedImageStateReason.Ignored, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await RemoveImageAsync(observedImage, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async Task RestoreAsync(Guid observedImageId, CancellationToken cancellationToken = default)
    {
        var observedImage = await GetRequiredImageAsync(observedImageId, cancellationToken).ConfigureAwait(false);

        if (observedImage.StateReason == ObservedImageStateReason.Ignored)
        {
            await EnableAndScanAsync(observedImage, cancellationToken).ConfigureAwait(false);
        }
    }

    #endregion // IObservedImageManagementService
}