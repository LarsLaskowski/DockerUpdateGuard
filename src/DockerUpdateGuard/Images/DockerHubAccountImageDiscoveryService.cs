using System.Text.Json;

using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Data.Repositories;
using DockerUpdateGuard.DockerHub;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Infrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.Images;

/// <summary>
/// Synchronizes Docker Hub account repositories into observed images
/// </summary>
public class DockerHubAccountImageDiscoveryService : IDockerHubAccountImageDiscoveryService
{
    #region Const fields

    /// <summary>
    /// Maximum stored length of an observed image name
    /// </summary>
    private const int MaxObservedImageNameLength = 200;

    #endregion // Const fields

    #region Fields

    /// <summary>
    /// Database context
    /// </summary>
    private readonly DockerUpdateGuardDbContext _dbContext;

    /// <summary>
    /// Docker Hub client
    /// </summary>
    private readonly IDockerHubClient _dockerHubClient;

    /// <summary>
    /// Image-catalog repository
    /// </summary>
    private readonly IImageCatalogRepository _imageCatalogRepository;

    /// <summary>
    /// Logger
    /// </summary>
    private readonly ILogger<DockerHubAccountImageDiscoveryService> _logger;

    /// <summary>
    /// Options monitor
    /// </summary>
    private readonly IOptionsMonitor<DockerUpdateGuardOptions> _optionsMonitor;

    // Skeleton: removed with the implementation
#pragma warning disable S4487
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
    /// <param name="dockerHubClient">Docker Hub client</param>
    /// <param name="imageCatalogRepository">Image catalog repository</param>
    /// <param name="logger">Logger</param>
    /// <param name="optionsMonitor">Options monitor</param>
    /// <param name="timeProvider">Time provider</param>
    public DockerHubAccountImageDiscoveryService(DockerUpdateGuardDbContext dbContext,
                                                 IDockerHubClient dockerHubClient,
                                                 IImageCatalogRepository imageCatalogRepository,
                                                 ILogger<DockerHubAccountImageDiscoveryService> logger,
                                                 IOptionsMonitor<DockerUpdateGuardOptions> optionsMonitor,
                                                 TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _dockerHubClient = dockerHubClient;
        _imageCatalogRepository = imageCatalogRepository;
        _logger = logger;
        _optionsMonitor = optionsMonitor;
        _timeProvider = timeProvider;
    }

    #endregion // Constructors

    #region Static methods

    /// <summary>
    /// Determine whether an observed image matches one of the currently discovered repositories
    /// </summary>
    /// <param name="observedImage">Observed image</param>
    /// <param name="repositories">Discovered repository paths</param>
    /// <returns>True when the observed image belongs to a discovered repository</returns>
    private static bool MatchesRepository(ObservedImage observedImage, HashSet<string> repositories)
    {
        ArgumentNullException.ThrowIfNull(observedImage);
        ArgumentNullException.ThrowIfNull(repositories);

        var repository = observedImage.CurrentImageVersion?.RegistryRepository?.Repository;

        return string.IsNullOrWhiteSpace(repository) == false
               && repositories.Contains(repository);
    }

    /// <summary>
    /// Determine whether an observed image matches the supplied repository coordinates
    /// </summary>
    /// <param name="observedImage">Observed image</param>
    /// <param name="registry">Registry name</param>
    /// <param name="repository">Repository path</param>
    /// <returns>True when the observed image belongs to the repository</returns>
    private static bool MatchesRepository(ObservedImage observedImage,
                                          string registry,
                                          string repository)
    {
        ArgumentNullException.ThrowIfNull(observedImage);
        ArgumentException.ThrowIfNullOrWhiteSpace(registry);
        ArgumentException.ThrowIfNullOrWhiteSpace(repository);

        var existingRegistry = observedImage.CurrentImageVersion?.RegistryRepository?.Registry;
        var existingRepository = observedImage.CurrentImageVersion?.RegistryRepository?.Repository;

        return string.Equals(existingRegistry,
                             registry,
                             StringComparison.OrdinalIgnoreCase)
               && string.Equals(existingRepository,
                                repository,
                                StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Select the most recently updated repository of every repository path
    /// </summary>
    /// <param name="repositories">Repositories returned by Docker Hub</param>
    /// <returns>Latest repository per path</returns>
    private static List<DockerHubRepositoryData> SelectLatestRepositories(IEnumerable<DockerHubRepositoryData> repositories)
    {
        return [
                   .. repositories.Where(entity => string.IsNullOrWhiteSpace(entity.Repository) == false)
                                  .GroupBy(entity => entity.Repository, StringComparer.OrdinalIgnoreCase)
                                  .Select(group => group.OrderByDescending(entity => entity.LastUpdatedAtUtc)
                                                        .First())
               ];
    }

    /// <summary>
    /// Disable the discovered observed images that no longer match a discovered repository
    /// </summary>
    /// <param name="existingObservedImages">Existing discovered observed images</param>
    /// <param name="discoveredRepositories">Discovered repository paths</param>
    /// <returns>Number of observed images that were enabled before</returns>
    private static int DisableObsoleteObservedImages(List<ObservedImage> existingObservedImages, HashSet<string> discoveredRepositories)
    {
        var obsoleteObservedImages = existingObservedImages.Where(entity => MatchesRepository(entity, discoveredRepositories) == false)
                                                           .ToList();
        var disabledImageCount = obsoleteObservedImages.Count(entity => entity.IsEnabled);

        foreach (var obsoleteObservedImage in obsoleteObservedImages)
        {
            obsoleteObservedImage.IsEnabled = false;
            obsoleteObservedImage.UpdatedAtUtc = DateTimeOffset.UtcNow;
        }

        return disabledImageCount;
    }

    /// <summary>
    /// Select the tag that should be tracked for a repository
    /// </summary>
    /// <param name="tags">Available repository tags</param>
    /// <returns>Selected tag data or null</returns>
    private static DockerHubTagData? SelectTrackedTag(IEnumerable<DockerHubTagData> tags)
    {
        ArgumentNullException.ThrowIfNull(tags);

        var candidates = tags.Where(entity => string.IsNullOrWhiteSpace(entity.Tag) == false)
                             .GroupBy(entity => entity.Tag, StringComparer.OrdinalIgnoreCase)
                             .Select(group => group.OrderByDescending(entity => entity.PublishedAtUtc)
                                                   .First())
                             .ToList();

        if (candidates.Count == 0)
        {
            return null;
        }

        return candidates.OrderByDescending(entity => entity.PublishedAtUtc)
                         .ThenByDescending(entity => string.Equals(entity.Tag,
                                                                   "latest",
                                                                   StringComparison.OrdinalIgnoreCase))
                         .ThenBy(entity => entity.Tag, StringComparer.OrdinalIgnoreCase)
                         .First();
    }

    /// <summary>
    /// Normalize an optional repository description
    /// </summary>
    /// <param name="description">Raw description</param>
    /// <returns>Normalized description</returns>
    private static string? NormalizeDescription(string? description)
    {
        return string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Create or update the observed image of a discovered Docker Hub repository
    /// </summary>
    /// <param name="repository">Discovered Docker Hub repository</param>
    /// <param name="existingObservedImages">Observed images, extended when a new image is created</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>True when the repository was synchronized, false when it was skipped</returns>
    private async Task<bool> SynchronizeRepositoryAsync(DockerHubRepositoryData repository,
                                                        List<ObservedImage> existingObservedImages,
                                                        CancellationToken cancellationToken)
    {
        var tagsResult = await _dockerHubClient.GetTagsAsync(repository.Registry,
                                                             repository.Repository,
                                                             cancellationToken: cancellationToken)
                                               .ConfigureAwait(false);

        if (tagsResult.Status != ExternalOperationStatus.Succeeded
            || tagsResult.Data is null)
        {
            _logger.DockerHubAccountSynchronizationRepositorySkipped(repository.Repository,
                                                                     tagsResult.Status,
                                                                     tagsResult.Message);

            return false;
        }

        var selectedTag = SelectTrackedTag(tagsResult.Data);

        if (selectedTag is null)
        {
            _logger.DockerHubAccountSynchronizationRepositorySkipped(repository.Repository,
                                                                     ExternalOperationStatus.Unknown,
                                                                     "No non-empty repository tags were returned");

            return false;
        }

        var imageVersionTask = _imageCatalogRepository.GetOrCreateImageVersionAsync(repository.Registry,
                                                                                    repository.Repository,
                                                                                    selectedTag.Tag,
                                                                                    selectedTag.Digest,
                                                                                    selectedTag.PublishedAtUtc,
                                                                                    JsonSerializer.Serialize(selectedTag),
                                                                                    cancellationToken);
        var imageVersion = await imageVersionTask.ConfigureAwait(false);
        var existingObservedImage = existingObservedImages.SingleOrDefault(entity => MatchesRepository(entity,
                                                                                                       repository.Registry,
                                                                                                       repository.Repository));

        imageVersion.Source = ImageVersionSource.ObservedImage;

        if (existingObservedImage is null)
        {
            existingObservedImage = new ObservedImage
                                    {
                                        Name = ResponseBodyExcerpt.CutToLength(repository.Repository, MaxObservedImageNameLength) ?? string.Empty,
                                        Description = NormalizeDescription(repository.Description),
                                        CurrentImageVersionId = imageVersion.Id,
                                        IsEnabled = true,
                                        Source = RegistrationSource.Discovery,
                                    };

            existingObservedImages.Add(existingObservedImage);

            _dbContext.ObservedImages.Add(existingObservedImage);

            return true;
        }

        existingObservedImage.Name = ResponseBodyExcerpt.CutToLength(repository.Repository, MaxObservedImageNameLength) ?? string.Empty;
        existingObservedImage.Description = NormalizeDescription(repository.Description);
        existingObservedImage.CurrentImageVersionId = imageVersion.Id;
        existingObservedImage.IsEnabled = true;
        existingObservedImage.Source = RegistrationSource.Discovery;
        existingObservedImage.UpdatedAtUtc = DateTimeOffset.UtcNow;

        return true;
    }

    #endregion // Methods

    #region IDockerHubAccountImageDiscoveryService

    /// <inheritdoc/>
    public async Task SynchronizeAccountImagesAsync(CancellationToken cancellationToken = default)
    {
        var dockerHubOptions = _optionsMonitor.CurrentValue.DockerHub;

        if (string.IsNullOrWhiteSpace(dockerHubOptions.Pat))
        {
            _logger.DockerHubAccountSynchronizationSkippedPatMissing();

            return;
        }

        if (string.IsNullOrWhiteSpace(dockerHubOptions.UserName))
        {
            _logger.DockerHubAccountSynchronizationSkippedUserNameMissing();

            return;
        }

        var accountName = dockerHubOptions.UserName.Trim();

        _logger.DockerHubAccountSynchronizationStarted(accountName);

        var repositoriesResult = await _dockerHubClient.GetRepositoriesAsync(accountName, cancellationToken)
                                                       .ConfigureAwait(false);

        if (repositoriesResult.Status != ExternalOperationStatus.Succeeded
            || repositoriesResult.Data is null)
        {
            _logger.DockerHubAccountSynchronizationAccountUnavailable(repositoriesResult.Status, repositoriesResult.Message);

            return;
        }

        var repositories = SelectLatestRepositories(repositoriesResult.Data);
        var discoveredRepositories = repositories.Select(entity => entity.Repository)
                                                 .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingObservedImages = await _dbContext.ObservedImages
                                                     .Include(entity => entity.CurrentImageVersion.RegistryRepository)
                                                     .Where(entity => entity.Source == RegistrationSource.Discovery)
                                                     .ToListAsync(cancellationToken)
                                                     .ConfigureAwait(false);

        var disabledImageCount = DisableObsoleteObservedImages(existingObservedImages, discoveredRepositories);
        var synchronizedImageCount = 0;
        var skippedRepositoryCount = 0;

        foreach (var repository in repositories)
        {
            var synchronized = await SynchronizeRepositoryAsync(repository,
                                                                existingObservedImages,
                                                                cancellationToken).ConfigureAwait(false);

            if (synchronized)
            {
                synchronizedImageCount++;
            }
            else
            {
                skippedRepositoryCount++;
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken)
                        .ConfigureAwait(false);

        _logger.DockerHubAccountSynchronizationCompleted(accountName,
                                                         repositories.Count,
                                                         synchronizedImageCount,
                                                         disabledImageCount,
                                                         skippedRepositoryCount,
                                                         0);
    }

    #endregion // IDockerHubAccountImageDiscoveryService
}