using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Data.Repositories;
using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace DockerUpdateGuard.Images;

/// <summary>
/// Observed image registration service
/// </summary>
public class ImageRegistrationService : IImageRegistrationService
{
    #region Constants

    /// <summary>
    /// Message of the error raised when the image reference does not name a repository
    /// </summary>
    internal const string ReferenceWithoutRepositoryMessage = "The image reference does not contain a repository name";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Database context
    /// </summary>
    private readonly DockerUpdateGuardDbContext _dbContext;

    /// <summary>
    /// Image-catalog repository
    /// </summary>
    private readonly IImageCatalogRepository _imageCatalogRepository;

    /// <summary>
    /// Image-reference parser
    /// </summary>
    private readonly IImageReferenceParser _imageReferenceParser;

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
    /// <param name="imageCatalogRepository">Image catalog repository</param>
    /// <param name="imageReferenceParser">Image reference parser</param>
    /// <param name="timeProvider">Time provider</param>
    public ImageRegistrationService(DockerUpdateGuardDbContext dbContext,
                                    IImageCatalogRepository imageCatalogRepository,
                                    IImageReferenceParser imageReferenceParser,
                                    TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _imageCatalogRepository = imageCatalogRepository;
        _imageReferenceParser = imageReferenceParser;
        _timeProvider = timeProvider;
    }

    #endregion // Constructors

    #region Static methods

    /// <summary>
    /// Parse the image reference of a registration request
    /// </summary>
    /// <param name="imageReferenceParser">Image reference parser</param>
    /// <param name="imageReference">Image reference as entered</param>
    /// <returns>Parsed image reference</returns>
    /// <exception cref="ReportableException">The reference does not name a repository</exception>
    private static ImageReference ParseReference(IImageReferenceParser imageReferenceParser, string imageReference)
    {
        try
        {
            return imageReferenceParser.Parse(imageReference);
        }
        catch (ArgumentException exception)
        {
            throw new ReportableException(ReferenceWithoutRepositoryMessage, exception);
        }
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Read the tracked images again, because the context of a page lives as long as its circuit and may hold values another context has changed since
    /// </summary>
    /// <param name="observedImages">Tracked images</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task ReloadAsync(List<ObservedImage> observedImages, CancellationToken cancellationToken)
    {
        foreach (var observedImage in observedImages)
        {
            await _dbContext.Entry(observedImage)
                            .ReloadAsync(cancellationToken)
                            .ConfigureAwait(false);
        }
    }

    #endregion // Methods

    #region IImageRegistrationService

    /// <inheritdoc/>
    public async Task<ObservedImage> RegisterAsync(ObservedImageRegistrationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ArgumentException.ThrowIfNullOrWhiteSpace(request.ImageReference);

        var nameError = ObservedImageRegistrationRules.GetNameError(request.Name);

        if (nameError is not null)
        {
            throw new ReportableException(nameError);
        }

        var name = request.Name.Trim();

        var parsedReference = ParseReference(_imageReferenceParser, request.ImageReference);

        var partsError = ObservedImageRegistrationRules.GetPartsError(parsedReference);

        if (partsError is not null)
        {
            throw new ReportableException(partsError);
        }

        var imageVersion = await _imageCatalogRepository.GetOrCreateImageVersionAsync(parsedReference.Registry,
                                                                                      parsedReference.Repository,
                                                                                      parsedReference.Tag,
                                                                                      parsedReference.Digest,
                                                                                      cancellationToken: cancellationToken)
                                                        .ConfigureAwait(false);

        var candidates = await _dbContext.ObservedImages.Where(entity => entity.CurrentImageVersionId == imageVersion.Id)
                                                        .ToListAsync(cancellationToken)
                                                        .ConfigureAwait(false);

        await ReloadAsync(candidates, cancellationToken).ConfigureAwait(false);

        candidates = [.. candidates.OrderBy(entity => entity.CreatedAtUtc).ThenBy(entity => entity.Id)];

        var ownImage = candidates.FirstOrDefault(entity => entity.Source == RegistrationSource.Discovery && entity.IsEnabled);

        if (ownImage is not null)
        {
            throw new OwnImageAlreadyTrackedException($"This image is already tracked as own image '{ResponseBodyExcerpt.ReplaceControlCharacters(ownImage.Name)}'.", ownImage.Id);
        }

        imageVersion.Source = ImageVersionSource.ObservedImage;

        var description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        var now = _timeProvider.GetUtcNow();
        var observedImage = candidates.FirstOrDefault(entity => entity.Source == RegistrationSource.Manual);

        if (observedImage is null)
        {
            observedImage = new ObservedImage
                            {
                                Name = name,
                                Description = description,
                                CurrentImageVersionId = imageVersion.Id,
                                Source = RegistrationSource.Manual,
                                CreatedAtUtc = now,
                                UpdatedAtUtc = now,
                            };

            _dbContext.ObservedImages.Add(observedImage);
        }
        else
        {
            observedImage.Name = name;
            observedImage.Description = description;
            observedImage.SetState(ObservedImageStateReason.None, now);
            observedImage.UpdatedAtUtc = now;
        }

        await _dbContext.SaveChangesAsync(cancellationToken)
                        .ConfigureAwait(false);

        return observedImage;
    }

    #endregion // IImageRegistrationService
}