using DockerUpdateGuard.Data;
using DockerUpdateGuard.Images.Interfaces;

namespace DockerUpdateGuard.Images;

/// <summary>
/// Disables, enables, deletes and restores observed images
/// </summary>
public class ObservedImageManagementService : IObservedImageManagementService
{
    #region Const fields

    /// <summary>
    /// Message of the skeleton bodies, removed with the implementation
    /// </summary>
    private const string SkeletonMessage = "Skeleton: not implemented";

    #endregion // Const fields

    #region Fields

    // Skeleton: removed with the implementation
#pragma warning disable S4487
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
#pragma warning restore S4487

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

    #region IObservedImageManagementService

    /// <inheritdoc/>
    public Task DisableAsync(Guid observedImageId, CancellationToken cancellationToken = default)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <inheritdoc/>
    public Task EnableAsync(Guid observedImageId, CancellationToken cancellationToken = default)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <inheritdoc/>
    public Task DeleteAsync(Guid observedImageId, CancellationToken cancellationToken = default)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <inheritdoc/>
    public Task RestoreAsync(Guid observedImageId, CancellationToken cancellationToken = default)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    #endregion // IObservedImageManagementService
}