namespace DockerUpdateGuard.Images.Interfaces;

/// <summary>
/// State transitions of observed images requested by the user
/// </summary>
public interface IObservedImageManagementService
{
    #region Methods

    /// <summary>
    /// Disable an observed image
    /// </summary>
    /// <param name="observedImageId">Observed image identifier</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    Task DisableAsync(Guid observedImageId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Enable an observed image and scan it
    /// </summary>
    /// <param name="observedImageId">Observed image identifier</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    Task EnableAsync(Guid observedImageId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Delete a manual observed image or ignore a discovered one
    /// </summary>
    /// <param name="observedImageId">Observed image identifier</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    Task DeleteAsync(Guid observedImageId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Restore an ignored observed image and scan it
    /// </summary>
    /// <param name="observedImageId">Observed image identifier</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    Task RestoreAsync(Guid observedImageId, CancellationToken cancellationToken = default);

    #endregion // Methods
}