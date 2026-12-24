using System.Diagnostics;

using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Data.Repositories;
using DockerUpdateGuard.Docker;
using DockerUpdateGuard.DockerHub;
using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Images.Enums;
using DockerUpdateGuard.Images.Helper;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Infrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.Images;

/// <summary>
/// Runtime container scan orchestrator
/// </summary>
public class RuntimeContainerScanOrchestrator : IRuntimeContainerScanOrchestrator
{
    #region Const fields

    /// <summary>
    /// Maximum number of repository tags to inspect during one runtime evaluation
    /// </summary>
    private const int MaxRepositoryTagScanCount = 250;

    #endregion // Const fields

    #region Fields

    /// <summary>
    /// Application telemetry
    /// </summary>
    private readonly ApplicationTelemetry _applicationTelemetry;

    /// <summary>
    /// Database context
    /// </summary>
    private readonly DockerUpdateGuardDbContext _dbContext;

    /// <summary>
    /// Docker-instance client
    /// </summary>
    private readonly IDockerInstanceClient _dockerInstanceClient;

    /// <summary>
    /// Derived base-runtime detector
    /// </summary>
    private readonly IDerivedBaseRuntimeDetector _derivedBaseRuntimeDetector;

    /// <summary>
    /// .NET release metadata service
    /// </summary>
    private readonly IDotNetReleaseMetadataService _dotNetReleaseMetadataService;

    /// <summary>
    /// NGINX release metadata service
    /// </summary>
    private readonly INginxReleaseMetadataService _nginxReleaseMetadataService;

    /// <summary>
    /// Image-catalog repository
    /// </summary>
    private readonly IImageCatalogRepository _imageCatalogRepository;

    /// <summary>
    /// Image-reference parser
    /// </summary>
    private readonly IImageReferenceParser _imageReferenceParser;

    /// <summary>
    /// Instance-discovery service
    /// </summary>
    private readonly IInstanceDiscoveryService _instanceDiscoveryService;

    /// <summary>
    /// Logger
    /// </summary>
    private readonly ILogger<RuntimeContainerScanOrchestrator> _logger;

    /// <summary>
    /// Options monitor
    /// </summary>
    private readonly IOptionsMonitor<DockerUpdateGuardOptions> _optionsMonitor;

    /// <summary>
    /// Registry-metadata service
    /// </summary>
    private readonly IRegistryMetadataService _registryMetadataService;

    /// <summary>
    /// Update-detection service
    /// </summary>
    private readonly IUpdateDetectionService _updateDetectionService;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="applicationTelemetry">Application telemetry</param>
    /// <param name="dbContext">Database context</param>
    /// <param name="dockerInstanceClient">Docker instance client</param>
    /// <param name="derivedBaseRuntimeDetector">Derived base-runtime detector</param>
    /// <param name="dotNetReleaseMetadataService">.NET release metadata service</param>
    /// <param name="nginxReleaseMetadataService">NGINX release metadata service</param>
    /// <param name="imageCatalogRepository">Image catalog repository</param>
    /// <param name="imageReferenceParser">Image reference parser</param>
    /// <param name="instanceDiscoveryService">Instance discovery service</param>
    /// <param name="logger">Logger</param>
    /// <param name="optionsMonitor">Application options monitor</param>
    /// <param name="registryMetadataService">Registry metadata service</param>
    /// <param name="updateDetectionService">Update detection service</param>
    public RuntimeContainerScanOrchestrator(ApplicationTelemetry applicationTelemetry,
                                            DockerUpdateGuardDbContext dbContext,
                                            IDockerInstanceClient dockerInstanceClient,
                                            IDerivedBaseRuntimeDetector derivedBaseRuntimeDetector,
                                            IDotNetReleaseMetadataService dotNetReleaseMetadataService,
                                            INginxReleaseMetadataService nginxReleaseMetadataService,
                                            IImageCatalogRepository imageCatalogRepository,
                                            IImageReferenceParser imageReferenceParser,
                                            IInstanceDiscoveryService instanceDiscoveryService,
                                            ILogger<RuntimeContainerScanOrchestrator> logger,
                                            IOptionsMonitor<DockerUpdateGuardOptions> optionsMonitor,
                                            IRegistryMetadataService registryMetadataService,
                                            IUpdateDetectionService updateDetectionService)
    {
        _applicationTelemetry = applicationTelemetry;
        _dbContext = dbContext;
        _dockerInstanceClient = dockerInstanceClient;
        _derivedBaseRuntimeDetector = derivedBaseRuntimeDetector;
        _dotNetReleaseMetadataService = dotNetReleaseMetadataService;
        _nginxReleaseMetadataService = nginxReleaseMetadataService;
        _imageCatalogRepository = imageCatalogRepository;
        _imageReferenceParser = imageReferenceParser;
        _instanceDiscoveryService = instanceDiscoveryService;
        _logger = logger;
        _optionsMonitor = optionsMonitor;
        _registryMetadataService = registryMetadataService;
        _updateDetectionService = updateDetectionService;
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Scan locks of the Docker instances
    /// </summary>
    internal static KeyedScanLock DockerInstanceScanLocks { get; } = new();

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Determine whether a running tag bounds the registry listing as its minimum version
    /// </summary>
    /// <param name="tag">Running tag</param>
    /// <returns>True when the tag is a specific version tag or a version line tag</returns>
    private static bool IsListingBoundTag(string tag)
    {
        return VersionTagResolutionHelper.IsDisplayableSpecificVersionTag(tag)
               || VersionTagResolutionHelper.TryParseVersionLineTag(tag, out _, out _);
    }

    /// <summary>
    /// Create the snapshot of a container, starting with the version tags of its latest earlier snapshot when that names the same image version and the running digest is known
    /// </summary>
    /// <param name="dockerInstance">Persisted Docker instance</param>
    /// <param name="scanRun">Owning scan run</param>
    /// <param name="container">Discovered runtime container</param>
    /// <param name="imageVersionId">Image version identifier</param>
    /// <param name="previous">Latest earlier snapshot of the container, or null, with the parsed running digest</param>
    /// <returns>Container snapshot</returns>
    private static ContainerSnapshot CreateSnapshot(DockerInstance dockerInstance,
                                                    ScanRun scanRun,
                                                    RuntimeContainerDescriptor container,
                                                    Guid imageVersionId,
                                                    (ContainerSnapshot? Snapshot, string? RunningDigest) previous)
    {
        var carryVersionTags = previous.Snapshot is not null
                               && previous.Snapshot.ImageVersionId == imageVersionId
                               && string.IsNullOrWhiteSpace(previous.RunningDigest) == false;

        return new ContainerSnapshot
               {
                   DockerInstanceId = dockerInstance.Id,
                   ImageVersionId = imageVersionId,
                   ScanRunId = scanRun.Id,
                   ContainerId = container.ContainerId,
                   Name = container.Name,
                   ComposeProject = container.ComposeProject,
                   StackName = container.StackName,
                   ServiceName = container.ServiceName,
                   Status = container.RuntimeStatus,
                   IsRunning = container.IsRunning,
                   UpdateAssessmentStatus = UpdateAssessmentStatus.NotEvaluated,
                   ResolvedVersionTag = carryVersionTags ? previous.Snapshot?.ResolvedVersionTag : null,
                   AvailableUpdateVersionTag = carryVersionTags ? previous.Snapshot?.AvailableUpdateVersionTag : null,
                   RecordedAtUtc = DateTimeOffset.UtcNow,
               };
    }

    /// <summary>
    /// Create the failure message of a container whose image reference is not valid
    /// </summary>
    /// <param name="container">Discovered runtime container</param>
    /// <returns>Failure message</returns>
    private static string CreateInvalidImageReferenceMessage(RuntimeContainerDescriptor container)
    {
        return $"Container '{container.Name}' could not be processed: invalid image reference";
    }

    /// <summary>
    /// Mark the supplied runtime findings as resolved and clear their tag candidates
    /// </summary>
    /// <param name="findings">Findings to deactivate</param>
    private static void DeactivateFindings(IReadOnlyList<UpdateFinding> findings)
    {
        foreach (var finding in findings)
        {
            finding.IsActive = false;
            finding.ResolvedAtUtc = DateTimeOffset.UtcNow;

            finding.TagCandidates.Clear();
        }
    }

    /// <summary>
    /// Keep the supplied findings active and move them to the current snapshot of their container
    /// </summary>
    /// <param name="findings">Findings to keep</param>
    /// <param name="snapshot">Current container snapshot</param>
    private static void KeepFindings(IReadOnlyList<UpdateFinding> findings, ContainerSnapshot snapshot)
    {
        foreach (var finding in findings)
        {
            finding.ContainerSnapshot = snapshot;
        }
    }

    /// <summary>
    /// Move the supplied findings that are still active to the current snapshot of their container
    /// </summary>
    /// <param name="findings">Findings loaded before the container was processed</param>
    /// <param name="snapshot">Current container snapshot</param>
    private static void KeepActiveFindings(IReadOnlyList<UpdateFinding> findings, ContainerSnapshot snapshot)
    {
        KeepFindings([.. findings.Where(finding => finding.IsActive)],
                     snapshot);
    }

    /// <summary>
    /// Map an update evaluation result to the persisted runtime assessment
    /// </summary>
    /// <param name="snapshot">Runtime snapshot</param>
    /// <param name="evaluation">Update evaluation</param>
    private static void ApplyUpdateAssessment(ContainerSnapshot snapshot, UpdateEvaluationResult evaluation)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(evaluation);

        snapshot.UpdateAssessmentStatus = evaluation.Status switch
                                          {
                                              UpdateEvaluationStatus.UpToDate => UpdateAssessmentStatus.UpToDate,
                                              UpdateEvaluationStatus.UpdateAvailable => UpdateAssessmentStatus.UpdateAvailable,
                                              UpdateEvaluationStatus.NeedsReview => UpdateAssessmentStatus.ManualReviewRequired,
                                              UpdateEvaluationStatus.Unknown => UpdateAssessmentStatus.NoTagData,
                                              _ => UpdateAssessmentStatus.NotEvaluated,
                                          };

        var message = string.IsNullOrWhiteSpace(evaluation.Details)
                          ? evaluation.Summary
                          : $"{evaluation.Summary} {evaluation.Details}";

        snapshot.UpdateAssessmentMessage = evaluation.IsPinned
                                               ? $"{ContainerPinAssessment.MessagePrefix}{message}"
                                               : message;
    }

    /// <summary>
    /// Populate resolved version tag fields on a runtime snapshot
    /// </summary>
    /// <param name="snapshot">Runtime snapshot</param>
    /// <param name="currentImage">Current image reference</param>
    /// <param name="evaluation">Update evaluation</param>
    /// <param name="availableTags">Available tags</param>
    /// <param name="carriedResolvedVersionTag">Resolved version tag carried over from an earlier snapshot of the same image version</param>
    private static void PopulateResolvedVersionTags(ContainerSnapshot snapshot,
                                                    ImageReference currentImage,
                                                    UpdateEvaluationResult evaluation,
                                                    IReadOnlyList<DockerHubTagData> availableTags,
                                                    string? carriedResolvedVersionTag)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(currentImage);
        ArgumentNullException.ThrowIfNull(evaluation);
        ArgumentNullException.ThrowIfNull(availableTags);

        var versionCandidates = availableTags.Where(entity => string.IsNullOrWhiteSpace(entity.Tag) == false)
                                             .Select(entity => new VersionTagCandidateData
                                                               {
                                                                   Tag = entity.Tag,
                                                                   Digest = entity.Digest,
                                                                   PublishedAtUtc = entity.PublishedAtUtc,
                                                               })
                                             .ToList();

        snapshot.ResolvedVersionTag = VersionTagResolutionHelper.ResolveAliasVersionTag(currentImage.Tag,
                                                                                        currentImage.Digest,
                                                                                        versionCandidates)
                                          ?? carriedResolvedVersionTag;

        var showsAvailableVersion = evaluation.IsPinned
                                    || evaluation.Status == UpdateEvaluationStatus.UpdateAvailable;

        if (showsAvailableVersion == false
            || string.IsNullOrWhiteSpace(evaluation.RecommendedTag))
        {
            snapshot.AvailableUpdateVersionTag = null;

            return;
        }

        var displayVersionTag = VersionTagResolutionHelper.ResolveDisplayVersionTag(evaluation.RecommendedTag,
                                                                                    evaluation.RecommendedDigest,
                                                                                    versionCandidates,
                                                                                    snapshot.ResolvedVersionTag ?? currentImage.Tag);

        // A pinned target without a resolvable version is shown as the pinned tag itself
        if (evaluation.IsPinned)
        {
            displayVersionTag ??= evaluation.RecommendedTag;
        }

        snapshot.AvailableUpdateVersionTag = displayVersionTag;
    }

    /// <summary>
    /// Build bounded tag-scan options for the current runtime image
    /// </summary>
    /// <param name="currentImage">Current image reference</param>
    /// <param name="currentTagData">Current tag metadata</param>
    /// <returns>Tag-query options</returns>
    private static RegistryTagQueryOptions CreateTagQueryOptions(ImageReference currentImage, DockerHubTagData? currentTagData)
    {
        ArgumentNullException.ThrowIfNull(currentImage);

        return new RegistryTagQueryOptions
               {
                   CurrentDigest = currentImage.Digest,
                   CurrentTag = currentImage.Tag,
                   MaximumTags = MaxRepositoryTagScanCount,
                   MinimumVersionTag = IsListingBoundTag(currentImage.Tag)
                                           ? currentImage.Tag
                                           : null,
                   PublishedSinceUtc = currentTagData?.PublishedAtUtc,
               };
    }

    /// <summary>
    /// Create a normalized repository key
    /// </summary>
    /// <param name="imageVersion">Image version</param>
    /// <returns>Repository key</returns>
    private static string CreateRepositoryKey(ImageVersion imageVersion)
    {
        ArgumentNullException.ThrowIfNull(imageVersion.RegistryRepository);

        return CreateRepositoryKey(imageVersion.RegistryRepository.Registry, imageVersion.RegistryRepository.Repository);
    }

    /// <summary>
    /// Create a normalized repository key
    /// </summary>
    /// <param name="registry">Registry host</param>
    /// <param name="repository">Repository path</param>
    /// <returns>Repository key</returns>
    private static string CreateRepositoryKey(string registry, string repository)
    {
        return $"{registry.Trim().ToLowerInvariant()}|{repository.Trim().ToLowerInvariant()}";
    }

    /// <summary>
    /// Format a runtime version
    /// </summary>
    /// <param name="version">Version value</param>
    /// <returns>Formatted version</returns>
    private static string FormatVersion(Version version)
    {
        return version.Build >= 0 ? version.ToString(3) : version.ToString();
    }

    /// <summary>
    /// Determine whether a newer patch exists in the same channel
    /// </summary>
    /// <param name="currentVersion">Current runtime version</param>
    /// <param name="latestVersion">Latest runtime version</param>
    /// <returns>True when a newer patch is available</returns>
    private static bool IsPatchBehind(Version currentVersion, Version latestVersion)
    {
        return latestVersion.Major == currentVersion.Major
               && latestVersion.Minor == currentVersion.Minor
               && latestVersion > currentVersion;
    }

    /// <summary>
    /// Filter available tags to the bounded candidate set relevant for evaluation
    /// </summary>
    /// <param name="currentImage">Current image reference</param>
    /// <param name="currentTagData">Current tag metadata</param>
    /// <param name="availableTags">Available tags</param>
    /// <returns>Filtered tag set</returns>
    private static List<DockerHubTagData> FilterAvailableTags(ImageReference currentImage,
                                                              DockerHubTagData? currentTagData,
                                                              IReadOnlyList<DockerHubTagData> availableTags)
    {
        ArgumentNullException.ThrowIfNull(currentImage);
        ArgumentNullException.ThrowIfNull(availableTags);

        var resolvedVersionTag = string.Equals(currentImage.Tag,
                                               "latest",
                                               StringComparison.OrdinalIgnoreCase)
                                     ? VersionTagResolutionHelper.ResolveAliasVersionTag(currentImage.Tag,
                                                                                         currentImage.Digest,
                                                                                         availableTags.Where(entity => string.IsNullOrWhiteSpace(entity.Tag) == false)
                                                                                                      .Select(entity => new VersionTagCandidateData
                                                                                                                        {
                                                                                                                            Tag = entity.Tag,
                                                                                                                            Digest = entity.Digest,
                                                                                                                            PublishedAtUtc = entity.PublishedAtUtc,
                                                                                                                        }))
                                     : null;
        var queryOptions = new RegistryTagQueryOptions
                           {
                               CurrentDigest = currentImage.Digest,
                               CurrentTag = currentImage.Tag,
                               MaximumTags = MaxRepositoryTagScanCount,
                               MinimumVersionTag = IsListingBoundTag(currentImage.Tag)
                                                       ? currentImage.Tag
                                                       : resolvedVersionTag,
                               PublishedSinceUtc = currentTagData?.PublishedAtUtc,
                           };

        return [.. availableTags.Where(entity => RegistryTagQueryHelper.ShouldKeepTag(entity, queryOptions))];
    }

    /// <summary>
    /// Merge the exact metadata for the current tag into the available tag set
    /// </summary>
    /// <param name="currentImage">Current image reference</param>
    /// <param name="availableTags">Available tags</param>
    /// <param name="currentTagData">Current tag metadata</param>
    /// <returns>Merged tag set</returns>
    private static IReadOnlyList<DockerHubTagData> MergeCurrentTagMetadata(ImageReference currentImage,
                                                                           IReadOnlyList<DockerHubTagData> availableTags,
                                                                           DockerHubTagData? currentTagData)
    {
        ArgumentNullException.ThrowIfNull(currentImage);
        ArgumentNullException.ThrowIfNull(availableTags);

        if (currentTagData is null)
        {
            return availableTags;
        }

        return [
                   .. availableTags.Where(tag => string.Equals(tag.Tag, currentImage.Tag, StringComparison.OrdinalIgnoreCase) == false),
                   currentTagData,
               ];
    }

    /// <summary>
    /// Build a derived base-runtime finding details string
    /// </summary>
    /// <param name="dockerInstanceName">Docker instance name</param>
    /// <param name="snapshot">Container snapshot</param>
    /// <param name="runtimeDescriptor">Derived runtime descriptor</param>
    /// <param name="channelRelease">Latest channel release</param>
    /// <param name="isOwnImage">Whether the image is owned</param>
    /// <returns>Details text</returns>
    private static string BuildDotNetDerivedBaseRuntimeDetails(string dockerInstanceName,
                                                               ContainerSnapshot snapshot,
                                                               DerivedBaseRuntimeDescriptor runtimeDescriptor,
                                                               DotNetChannelReleaseData channelRelease,
                                                               bool isOwnImage)
    {
        ArgumentNullException.ThrowIfNull(runtimeDescriptor.RuntimeVersion);

        var message = $"Container '{snapshot.Name}' on '{dockerInstanceName}' appears to use .NET {FormatVersion(runtimeDescriptor.RuntimeVersion)}. Latest .NET {channelRelease.ChannelVersion} runtime is {FormatVersion(channelRelease.LatestRuntimeVersion)}.";

        if (channelRelease.IsSecurityRelease)
        {
            message = $"{message} The latest channel release includes security fixes.";
        }

        if (string.Equals(channelRelease.SupportPhase, "eol", StringComparison.OrdinalIgnoreCase)
            || (channelRelease.EndOfLifeDateUtc is not null && channelRelease.EndOfLifeDateUtc <= DateTimeOffset.UtcNow))
        {
            message = $"{message} This channel is no longer supported.";
        }

        return isOwnImage
                   ? $"{message} Rebuild and republish the image to pick up the newer .NET base runtime."
                   : $"{message} This image must be refreshed by its upstream publisher before the newer .NET base runtime can be consumed.";
    }

    /// <summary>
    /// Build a derived NGINX base-runtime finding details string
    /// </summary>
    /// <param name="dockerInstanceName">Docker instance name</param>
    /// <param name="snapshot">Container snapshot</param>
    /// <param name="runtimeDescriptor">Derived runtime descriptor</param>
    /// <param name="channelRelease">Latest channel release</param>
    /// <param name="isOwnImage">Whether the image is owned</param>
    /// <returns>Details text</returns>
    private static string BuildNginxDerivedBaseRuntimeDetails(string dockerInstanceName,
                                                              ContainerSnapshot snapshot,
                                                              DerivedBaseRuntimeDescriptor runtimeDescriptor,
                                                              NginxChannelReleaseData channelRelease,
                                                              bool isOwnImage)
    {
        ArgumentNullException.ThrowIfNull(runtimeDescriptor.RuntimeVersion);

        var message = $"Container '{snapshot.Name}' on '{dockerInstanceName}' appears to use NGINX {FormatVersion(runtimeDescriptor.RuntimeVersion)}. Latest NGINX {channelRelease.ChannelVersion} release is {FormatVersion(channelRelease.LatestVersion)}.";

        return isOwnImage
                   ? $"{message} Rebuild and republish the image to pick up the newer NGINX base runtime."
                   : $"{message} This image must be refreshed by its upstream publisher before the newer NGINX base runtime can be consumed.";
    }

    /// <summary>
    /// Create the running scan run of a Docker instance
    /// </summary>
    /// <param name="dockerInstanceId">Docker instance identifier</param>
    /// <param name="triggerSource">Trigger source</param>
    /// <returns>Scan run</returns>
    private static ScanRun CreateScanRun(Guid dockerInstanceId, ScanTriggerSource triggerSource)
    {
        return new ScanRun
               {
                   Type = ScanRunType.RuntimeContainer,
                   Status = ScanRunStatus.Running,
                   TriggerSource = triggerSource,
                   DockerInstanceId = dockerInstanceId,
                   StartedAtUtc = DateTimeOffset.UtcNow,
               };
    }

    /// <summary>
    /// Create the context of a Docker instance scan
    /// </summary>
    /// <param name="dockerInstance">Persisted Docker instance</param>
    /// <param name="configuredInstance">Configured Docker instance options</param>
    /// <param name="scanRun">Scan run of the current pass</param>
    /// <param name="ownRepositoryKeys">Repository keys of the application's own images</param>
    /// <returns>Scan context</returns>
    private static RuntimeContainerScanContext CreateScanContext(DockerInstance dockerInstance,
                                                                 DockerInstanceOptions configuredInstance,
                                                                 ScanRun scanRun,
                                                                 IReadOnlySet<string> ownRepositoryKeys)
    {
        return new RuntimeContainerScanContext
               {
                   DockerInstance = dockerInstance,
                   ConfiguredInstance = configuredInstance,
                   ScanRun = scanRun,
                   OwnRepositoryKeys = ownRepositoryKeys,
               };
    }

    /// <summary>
    /// Take the digest the container runs when the image reference carries none
    /// </summary>
    /// <param name="parsedReference">Parsed runtime image reference</param>
    /// <param name="container">Discovered runtime container</param>
    private static void ApplyRunningDigest(ImageReference parsedReference, RuntimeContainerDescriptor container)
    {
        if (string.IsNullOrWhiteSpace(parsedReference.Digest)
            && string.IsNullOrWhiteSpace(container.ImageDigest) == false)
        {
            parsedReference.Digest = container.ImageDigest.Trim().ToLowerInvariant();
        }
    }

    /// <summary>
    /// Mark a snapshot as failed and keep the findings that were active before
    /// </summary>
    /// <param name="snapshot">Container snapshot</param>
    /// <param name="failureMessage">Failure message</param>
    /// <param name="previousFindings">Findings loaded before the container was processed</param>
    private static void MarkSnapshotFailed(ContainerSnapshot snapshot,
                                           string failureMessage,
                                           IReadOnlyList<UpdateFinding> previousFindings)
    {
        snapshot.UpdateAssessmentStatus = UpdateAssessmentStatus.Failed;
        snapshot.UpdateAssessmentMessage = failureMessage;

        // A failure inside DeactivateSupersededRuntimeFindingsAsync can leave the previous and the new update
        // finding both active here; the next evaluated scan deactivates both (accepted).
        KeepActiveFindings(previousFindings, snapshot);
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Scan a single Docker instance
    /// </summary>
    /// <param name="dockerInstance">Persisted Docker instance</param>
    /// <param name="configuredInstance">Configured Docker instance options</param>
    /// <param name="triggerSource">Trigger source</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task ScanInstanceAsync(DockerInstance dockerInstance,
                                         DockerInstanceOptions configuredInstance,
                                         ScanTriggerSource triggerSource,
                                         CancellationToken cancellationToken)
    {
        await DockerInstanceScanLocks.WaitAsync(dockerInstance.Id, cancellationToken).ConfigureAwait(false);

        try
        {
            await ScanLockedInstanceAsync(dockerInstance,
                                          configuredInstance,
                                          triggerSource,
                                          cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            DockerInstanceScanLocks.Release(dockerInstance.Id);
        }
    }

    /// <summary>
    /// Scan a single Docker instance while its scan lock is held
    /// </summary>
    /// <param name="dockerInstance">Persisted Docker instance</param>
    /// <param name="configuredInstance">Configured Docker instance options</param>
    /// <param name="triggerSource">Trigger source</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task ScanLockedInstanceAsync(DockerInstance dockerInstance,
                                               DockerInstanceOptions configuredInstance,
                                               ScanTriggerSource triggerSource,
                                               CancellationToken cancellationToken)
    {
        var processedContainerCount = 0;
        var scanRun = CreateScanRun(dockerInstance.Id, triggerSource);
        var stopwatch = Stopwatch.StartNew();
        var statusMessages = new List<string>();
        ScanRunStatus finalStatus;

        _logger.RuntimeContainerScanStarted(dockerInstance.Name, triggerSource);

        _dbContext.ScanRuns.Add(scanRun);

        await SaveScanRunAsync(scanRun,
                               false,
                               statusMessages,
                               dockerInstance.Name,
                               cancellationToken).ConfigureAwait(false);

        try
        {
            var ownRepositoryKeys = await LoadOwnRepositoryKeysAsync(cancellationToken).ConfigureAwait(false);
            var scanContext = CreateScanContext(dockerInstance,
                                                configuredInstance,
                                                scanRun,
                                                ownRepositoryKeys);
            var discoveryResult = await _dockerInstanceClient.DiscoverContainersAsync(configuredInstance, cancellationToken)
                                                             .ConfigureAwait(false);

            if (discoveryResult.Status != ExternalOperationStatus.Succeeded || discoveryResult.Data is null)
            {
                finalStatus = discoveryResult.Status == ExternalOperationStatus.Failed ? ScanRunStatus.Failed : ScanRunStatus.Partial;

                statusMessages.Add(discoveryResult.Message ?? $"Container discovery failed for '{dockerInstance.Name}'");

                _logger.RuntimeContainerDiscoveryIncomplete(dockerInstance.Name,
                                                            discoveryResult.Status,
                                                            discoveryResult.Message);
            }
            else
            {
                processedContainerCount = discoveryResult.Data.Count;

                if (processedContainerCount == 0)
                {
                    _logger.RuntimeContainerScanFoundNoContainers(dockerInstance.Name);
                }

                finalStatus = await ProcessDiscoveredContainersAsync(scanContext,
                                                                     discoveryResult.Data,
                                                                     statusMessages,
                                                                     cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            finalStatus = ScanRunStatus.Failed;

            statusMessages.Add($"Runtime container scan failed: {FailureReason.FromException(exception, null, cancellationToken)}");

            _logger.RuntimeContainerScanFailed(exception, dockerInstance.Name);
        }

        await CompleteScanRunAsync(scanRun,
                                   finalStatus,
                                   statusMessages,
                                   dockerInstance.Name,
                                   stopwatch,
                                   cancellationToken).ConfigureAwait(false);

        _logger.RuntimeContainerScanCompleted(dockerInstance.Name,
                                              finalStatus,
                                              processedContainerCount,
                                              statusMessages.Count,
                                              stopwatch.ElapsedMilliseconds);
    }

    /// <summary>
    /// Process a single discovered runtime container
    /// </summary>
    /// <param name="scanContext">Context of the instance scan</param>
    /// <param name="container">Discovered runtime container</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Failure message when the container could not be evaluated completely, otherwise null</returns>
    private async Task<string?> ProcessContainerAsync(RuntimeContainerScanContext scanContext,
                                                      RuntimeContainerDescriptor container,
                                                      CancellationToken cancellationToken)
    {
        var dockerInstance = scanContext.DockerInstance;
        ContainerSnapshot? snapshot = null;
        ContainerSnapshot? previousSnapshot = null;
        IReadOnlyList<UpdateFinding> previousFindings = [];
        ImageReference parsedReference;

        try
        {
            parsedReference = _imageReferenceParser.Parse(container.ImageReference);
        }
        catch (ArgumentException)
        {
            return CreateInvalidImageReferenceMessage(container);
        }

        try
        {
            ApplyRunningDigest(parsedReference, container);

            if (RegistryReferenceValidator.ValidReferenceOrNull(parsedReference) is null)
            {
                return CreateInvalidImageReferenceMessage(container);
            }

            previousFindings = await LoadActiveFindingsAsync(dockerInstance.Id,
                                                             container.ContainerId,
                                                             cancellationToken).ConfigureAwait(false);
            previousSnapshot = await LoadPreviousSnapshotAsync(dockerInstance.Id,
                                                               container.ContainerId,
                                                               cancellationToken).ConfigureAwait(false);

            var imageVersion = await GetOrCreateRuntimeImageVersionAsync(parsedReference, cancellationToken).ConfigureAwait(false);

            snapshot = CreateSnapshot(dockerInstance,
                                      scanContext.ScanRun,
                                      container,
                                      imageVersion.Id,
                                      (previousSnapshot, parsedReference.Digest));

            _dbContext.ContainerSnapshots.Add(snapshot);

            return await EvaluateContainerSnapshotAsync(scanContext,
                                                        container,
                                                        snapshot,
                                                        imageVersion,
                                                        parsedReference,
                                                        previousFindings,
                                                        cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            var failureMessage = $"Container '{container.Name}' could not be processed: {FailureReason.FromException(exception, null, cancellationToken)}";

            snapshot ??= CreateFallbackSnapshot(dockerInstance,
                                                scanContext.ScanRun,
                                                container,
                                                (previousSnapshot, parsedReference.Digest));

            if (snapshot is not null)
            {
                MarkSnapshotFailed(snapshot,
                                   failureMessage,
                                   previousFindings);
            }

            _logger.RuntimeContainerProcessingFailed(exception,
                                                     dockerInstance.Name,
                                                     container.Name,
                                                     container.ImageReference);

            return failureMessage;
        }
    }

    /// <summary>
    /// Complete the scan run, save it and record the scan telemetry
    /// </summary>
    /// <param name="scanRun">Scan run</param>
    /// <param name="finalStatus">Final status</param>
    /// <param name="statusMessages">Collected status messages</param>
    /// <param name="subjectName">Name of the scanned Docker instance for the log</param>
    /// <param name="stopwatch">Stopwatch of the scan</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task CompleteScanRunAsync(ScanRun scanRun,
                                            ScanRunStatus finalStatus,
                                            List<string> statusMessages,
                                            string subjectName,
                                            Stopwatch stopwatch,
                                            CancellationToken cancellationToken)
    {
        ScanRunCompletion.Complete(scanRun, finalStatus, statusMessages);

        await SaveScanRunAsync(scanRun,
                               true,
                               statusMessages,
                               subjectName,
                               cancellationToken).ConfigureAwait(false);

        await _applicationTelemetry.RefreshInventoryMetricsAsync(_dbContext, cancellationToken)
                                   .ConfigureAwait(false);

        _applicationTelemetry.RecordScanRun(ScanRunType.RuntimeContainer,
                                            finalStatus,
                                            stopwatch.Elapsed);
    }

    /// <summary>
    /// Process the discovered containers of an instance and deactivate the findings of removed containers
    /// </summary>
    /// <param name="scanContext">Context of the instance scan</param>
    /// <param name="containers">Discovered containers</param>
    /// <param name="statusMessages">Collected status messages</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Partial when a container could not be evaluated completely, otherwise succeeded</returns>
    private async Task<ScanRunStatus> ProcessDiscoveredContainersAsync(RuntimeContainerScanContext scanContext,
                                                                       IReadOnlyList<RuntimeContainerDescriptor> containers,
                                                                       List<string> statusMessages,
                                                                       CancellationToken cancellationToken)
    {
        var finalStatus = ScanRunStatus.Succeeded;

        scanContext.Pins = await ContainerPinLoader.LoadAsync(_dbContext,
                                                              scanContext.DockerInstance.Id,
                                                              containers,
                                                              cancellationToken).ConfigureAwait(false);

        foreach (var container in containers)
        {
            var containerFailureMessage = await ProcessContainerAsync(scanContext,
                                                                      container,
                                                                      cancellationToken).ConfigureAwait(false);

            if (containerFailureMessage is not null)
            {
                finalStatus = ScanRunStatus.Partial;

                statusMessages.Add(containerFailureMessage);
            }
        }

        var discoveredContainerIds = containers.Select(entity => entity.ContainerId)
                                               .ToHashSet(StringComparer.Ordinal);

        await DeactivateRemovedRuntimeFindingsAsync(scanContext.DockerInstance.Id,
                                                    discoveredContainerIds,
                                                    cancellationToken).ConfigureAwait(false);

        return finalStatus;
    }

    /// <summary>
    /// Get or create the image version of a runtime container
    /// </summary>
    /// <param name="parsedReference">Parsed runtime image reference</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Image version marked as runtime container source</returns>
    private async Task<ImageVersion> GetOrCreateRuntimeImageVersionAsync(ImageReference parsedReference, CancellationToken cancellationToken)
    {
        var imageVersion = await _imageCatalogRepository.GetOrCreateImageVersionAsync(parsedReference.Registry,
                                                                                      parsedReference.Repository,
                                                                                      parsedReference.Tag,
                                                                                      parsedReference.Digest,
                                                                                      cancellationToken: cancellationToken)
                                                        .ConfigureAwait(false);

        imageVersion.Source = ImageVersionSource.RuntimeContainer;

        return imageVersion;
    }

    /// <summary>
    /// Load the tag metadata of the running image and the repository tags of its repository
    /// </summary>
    /// <param name="parsedReference">Parsed runtime image reference</param>
    /// <param name="inspectData">Inspect data of the running image</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Lookup result of the running tag and the repository tags result</returns>
    private async Task<RuntimeContainerTagData> LoadContainerTagDataAsync(ImageReference parsedReference,
                                                                          DockerImageInspectData? inspectData,
                                                                          CancellationToken cancellationToken)
    {
        var currentTagResult = await _registryMetadataService.GetTagAsync(parsedReference,
                                                                          inspectData?.OperatingSystem,
                                                                          inspectData?.Architecture,
                                                                          cancellationToken)
                                                             .ConfigureAwait(false);
        var currentTagData = currentTagResult.Status == ExternalOperationStatus.Succeeded
                                 ? currentTagResult.Data
                                 : null;
        var tagsResult = await _registryMetadataService.GetTagsAsync(parsedReference.Registry,
                                                                     parsedReference.Repository,
                                                                     inspectData?.OperatingSystem,
                                                                     inspectData?.Architecture,
                                                                     CreateTagQueryOptions(parsedReference, currentTagData),
                                                                     cancellationToken)
                                                       .ConfigureAwait(false);

        return new RuntimeContainerTagData
               {
                   CurrentTagResult = currentTagResult,
                   TagsResult = tagsResult,
               };
    }

    /// <summary>
    /// Look up the pinned tag of a container and add the pin to the tag data
    /// </summary>
    /// <param name="pin">Pin that applies to the container</param>
    /// <param name="parsedReference">Parsed runtime image reference</param>
    /// <param name="inspectData">Inspect data of the running image</param>
    /// <param name="tagData">Tag data of the container</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Lookup result when the lookup failed, otherwise null</returns>
    private async Task<ExternalOperationResult<DockerHubTagData>?> LoadPinDataAsync(RuntimeContainerTagSelection pin,
                                                                                    ImageReference parsedReference,
                                                                                    DockerImageInspectData? inspectData,
                                                                                    RuntimeContainerTagData tagData,
                                                                                    CancellationToken cancellationToken)
    {
        var pinnedTagResult = tagData.CurrentTagResult;

        if (string.Equals(pin.Tag, parsedReference.Tag, StringComparison.Ordinal) == false)
        {
            var pinnedReference = new ImageReference
                                  {
                                      Registry = parsedReference.Registry,
                                      Repository = parsedReference.Repository,
                                      Tag = pin.Tag,
                                  };

            pinnedTagResult = await _registryMetadataService.GetTagAsync(pinnedReference,
                                                                         inspectData?.OperatingSystem,
                                                                         inspectData?.Architecture,
                                                                         cancellationToken)
                                                            .ConfigureAwait(false);
        }

        var registryTag = pinnedTagResult.Status == ExternalOperationStatus.Succeeded
                              ? pinnedTagResult.Data
                              : null;

        if (registryTag is null
            && pinnedTagResult.Status != ExternalOperationStatus.NotFound)
        {
            return pinnedTagResult;
        }

        tagData.Pin = new UpdatePinData
                      {
                          Tag = pin.Tag,
                          Digest = pin.Digest,
                          PinnedAtUtc = pin.SelectedAtUtc,
                          RegistryTag = registryTag,
                      };

        return null;
    }

    /// <summary>
    /// Apply the assessment of a runtime container whose pinned tag could not be looked up
    /// </summary>
    /// <param name="snapshot">Container snapshot</param>
    /// <param name="dockerInstanceName">Docker instance name</param>
    /// <param name="imageReference">Runtime image reference</param>
    /// <param name="pinnedTagResult">Result of the pinned tag lookup</param>
    /// <returns>Failure message describing why the container could not be evaluated</returns>
    private string ApplyFailedPinLookup(ContainerSnapshot snapshot,
                                        string dockerInstanceName,
                                        string imageReference,
                                        ExternalOperationResult<DockerHubTagData> pinnedTagResult)
    {
        var failureMessage = $"{ContainerPinAssessment.MessagePrefix}{pinnedTagResult.Message ?? $"Unable to evaluate runtime image '{imageReference}'"}";

        snapshot.UpdateAssessmentStatus = UpdateAssessmentStatus.Failed;
        snapshot.UpdateAssessmentMessage = failureMessage;

        _logger.RuntimeContainerRegistryEvaluationIncomplete(dockerInstanceName,
                                                             imageReference,
                                                             pinnedTagResult.Status,
                                                             failureMessage);

        return failureMessage;
    }

    /// <summary>
    /// Evaluate the registry tags of a runtime container and persist the resulting findings
    /// </summary>
    /// <param name="scanContext">Context of the instance scan</param>
    /// <param name="container">Discovered runtime container</param>
    /// <param name="snapshot">Container snapshot</param>
    /// <param name="imageVersion">Current image version</param>
    /// <param name="parsedReference">Parsed runtime image reference</param>
    /// <param name="previousFindings">Findings loaded before the container was processed</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Failure message when the container could not be evaluated completely, otherwise null</returns>
    private async Task<string?> EvaluateContainerSnapshotAsync(RuntimeContainerScanContext scanContext,
                                                               RuntimeContainerDescriptor container,
                                                               ContainerSnapshot snapshot,
                                                               ImageVersion imageVersion,
                                                               ImageReference parsedReference,
                                                               IReadOnlyList<UpdateFinding> previousFindings,
                                                               CancellationToken cancellationToken)
    {
        var dockerInstance = scanContext.DockerInstance;
        var inspectData = await GetCurrentImageInspectDataAsync(scanContext.ConfiguredInstance,
                                                                container,
                                                                cancellationToken).ConfigureAwait(false);
        var tagData = await LoadContainerTagDataAsync(parsedReference,
                                                      inspectData,
                                                      cancellationToken).ConfigureAwait(false);
        var tagsResult = tagData.TagsResult;

        var repositoryTags = tagsResult.Status == ExternalOperationStatus.Succeeded
                                 ? tagsResult.Data
                                 : null;
        var evaluated = false;
        string? failureMessage = null;

        if (repositoryTags is not null)
        {
            failureMessage = await EvaluateListedTagsAsync(scanContext,
                                                           snapshot,
                                                           imageVersion,
                                                           parsedReference,
                                                           inspectData,
                                                           tagData,
                                                           cancellationToken).ConfigureAwait(false);
            evaluated = failureMessage is null;
        }
        else
        {
            failureMessage = ApplyUnevaluatedTagResult(snapshot,
                                                       dockerInstance.Name,
                                                       parsedReference.FullReference,
                                                       tagsResult,
                                                       out evaluated);
        }

        if (evaluated == false)
        {
            KeepActiveFindings(previousFindings, snapshot);
        }

        if (evaluated)
        {
            await DeactivateSupersededRuntimeFindingsAsync(dockerInstance.Id,
                                                           container.ContainerId,
                                                           cancellationToken).ConfigureAwait(false);

            var findingContext = new RuntimeFindingContext
                                 {
                                     ScanRun = scanContext.ScanRun,
                                     Snapshot = snapshot,
                                     SubjectImageVersion = imageVersion,
                                     DockerInstanceName = dockerInstance.Name,
                                 };

            await CreateDerivedBaseRuntimeFindingAsync(findingContext,
                                                       container,
                                                       inspectData,
                                                       scanContext.ConfiguredInstance,
                                                       scanContext.OwnRepositoryKeys,
                                                       cancellationToken).ConfigureAwait(false);
        }

        return failureMessage;
    }

    /// <summary>
    /// Evaluate a runtime container whose repository listed its tags, with its pin when one applies
    /// </summary>
    /// <param name="scanContext">Context of the instance scan</param>
    /// <param name="snapshot">Container snapshot</param>
    /// <param name="imageVersion">Current image version</param>
    /// <param name="parsedReference">Parsed runtime image reference</param>
    /// <param name="inspectData">Inspect data of the running image</param>
    /// <param name="tagData">Tag data of the container</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Failure message when the pinned tag could not be looked up, otherwise null</returns>
    private async Task<string?> EvaluateListedTagsAsync(RuntimeContainerScanContext scanContext,
                                                        ContainerSnapshot snapshot,
                                                        ImageVersion imageVersion,
                                                        ImageReference parsedReference,
                                                        DockerImageInspectData? inspectData,
                                                        RuntimeContainerTagData tagData,
                                                        CancellationToken cancellationToken)
    {
        if (scanContext.Pins.TryGetValue(snapshot.ContainerId, out var pin)
            && pin.RegistryRepositoryId == imageVersion.RegistryRepositoryId)
        {
            var failedPinLookup = await LoadPinDataAsync(pin,
                                                         parsedReference,
                                                         inspectData,
                                                         tagData,
                                                         cancellationToken).ConfigureAwait(false);

            if (failedPinLookup is not null)
            {
                return ApplyFailedPinLookup(snapshot,
                                            scanContext.DockerInstance.Name,
                                            parsedReference.FullReference,
                                            failedPinLookup);
            }
        }

        await EvaluateContainerUpdateAsync(scanContext.ScanRun,
                                           snapshot,
                                           imageVersion,
                                           parsedReference,
                                           tagData,
                                           cancellationToken).ConfigureAwait(false);

        return null;
    }

    /// <summary>
    /// Evaluate the available repository tags of a runtime container and persist the resulting finding
    /// </summary>
    /// <param name="scanRun">Owning scan run</param>
    /// <param name="snapshot">Container snapshot</param>
    /// <param name="imageVersion">Current image version</param>
    /// <param name="parsedReference">Parsed runtime image reference</param>
    /// <param name="tagData">Tag data and pin of the container, with a successful repository listing</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task EvaluateContainerUpdateAsync(ScanRun scanRun,
                                                    ContainerSnapshot snapshot,
                                                    ImageVersion imageVersion,
                                                    ImageReference parsedReference,
                                                    RuntimeContainerTagData tagData,
                                                    CancellationToken cancellationToken)
    {
        var currentTagData = tagData.CurrentTagData;
        var availableTags = MergeCurrentTagMetadata(parsedReference,
                                                    tagData.TagsResult.Data ?? [],
                                                    currentTagData);

        availableTags = FilterAvailableTags(parsedReference,
                                            currentTagData,
                                            availableTags);
        currentTagData ??= availableTags.FirstOrDefault(tag => string.Equals(tag.Tag,
                                                                             parsedReference.Tag,
                                                                             StringComparison.OrdinalIgnoreCase));

        if (currentTagData?.PublishedAtUtc is not null)
        {
            imageVersion.PublishedAtUtc = currentTagData.PublishedAtUtc;
        }

        var evaluation = _updateDetectionService.Evaluate(parsedReference, availableTags, tagData.Pin);
        var carriedResolvedVersionTag = await GetPreviousResolvedVersionTagAsync(snapshot.DockerInstanceId,
                                                                                 snapshot.ContainerId,
                                                                                 imageVersion.Id,
                                                                                 parsedReference.Digest,
                                                                                 cancellationToken).ConfigureAwait(false);

        ApplyUpdateAssessment(snapshot, evaluation);
        PopulateResolvedVersionTags(snapshot,
                                    parsedReference,
                                    evaluation,
                                    availableTags,
                                    carriedResolvedVersionTag);

        if (evaluation.Status == UpdateEvaluationStatus.UpdateAvailable
            || evaluation.Status == UpdateEvaluationStatus.NeedsReview)
        {
            await CreateRuntimeFindingAsync(scanRun,
                                            snapshot,
                                            imageVersion,
                                            evaluation,
                                            cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Apply the assessment of a runtime container whose repository tags could not be evaluated
    /// </summary>
    /// <param name="snapshot">Container snapshot</param>
    /// <param name="dockerInstanceName">Docker instance name</param>
    /// <param name="imageReference">Runtime image reference</param>
    /// <param name="tagsResult">Registry tag lookup result</param>
    /// <param name="evaluated">True when the container counts as re-evaluated despite the missing tag data</param>
    /// <returns>Failure message describing why the container could not be evaluated</returns>
    private string ApplyUnevaluatedTagResult(ContainerSnapshot snapshot,
                                             string dockerInstanceName,
                                             string imageReference,
                                             ExternalOperationResult<IReadOnlyList<DockerHubTagData>> tagsResult,
                                             out bool evaluated)
    {
        if (tagsResult.Status != ExternalOperationStatus.NotFound
            && tagsResult.Status != ExternalOperationStatus.Unsupported)
        {
            evaluated = false;

            var incompleteMessage = tagsResult.Message ?? $"Unable to evaluate runtime image '{imageReference}'";

            snapshot.UpdateAssessmentStatus = UpdateAssessmentStatus.Failed;
            snapshot.UpdateAssessmentMessage = incompleteMessage;

            _logger.RuntimeContainerRegistryEvaluationIncomplete(dockerInstanceName,
                                                                 imageReference,
                                                                 tagsResult.Status,
                                                                 tagsResult.Message);

            return incompleteMessage;
        }

        evaluated = true;

        var unsupportedMessage = tagsResult.Message ?? $"Runtime image '{imageReference}' cannot be evaluated by the current registry adapters";

        snapshot.UpdateAssessmentStatus = tagsResult.Status == ExternalOperationStatus.NotFound
                                              ? UpdateAssessmentStatus.NoTagData
                                              : UpdateAssessmentStatus.Unsupported;
        snapshot.UpdateAssessmentMessage = unsupportedMessage;
        snapshot.ResolvedVersionTag = null;
        snapshot.AvailableUpdateVersionTag = null;

        _logger.RuntimeContainerRegistryEvaluationUnsupported(dockerInstanceName,
                                                              imageReference,
                                                              tagsResult.Status,
                                                              tagsResult.Message);

        return unsupportedMessage;
    }

    /// <summary>
    /// Create and add the snapshot of a container whose image version could not be determined, from its latest earlier snapshot
    /// </summary>
    /// <param name="dockerInstance">Persisted Docker instance</param>
    /// <param name="scanRun">Owning scan run</param>
    /// <param name="container">Discovered runtime container</param>
    /// <param name="previous">Latest earlier snapshot of the container, or null, with the parsed running digest</param>
    /// <returns>Container snapshot, or null when the container has no earlier snapshot</returns>
    private ContainerSnapshot? CreateFallbackSnapshot(DockerInstance dockerInstance,
                                                      ScanRun scanRun,
                                                      RuntimeContainerDescriptor container,
                                                      (ContainerSnapshot? Snapshot, string? RunningDigest) previous)
    {
        if (previous.Snapshot is null)
        {
            return null;
        }

        var snapshot = CreateSnapshot(dockerInstance,
                                      scanRun,
                                      container,
                                      previous.Snapshot.ImageVersionId,
                                      previous);

        _dbContext.ContainerSnapshots.Add(snapshot);

        return snapshot;
    }

    /// <summary>
    /// Deactivate the previous active runtime findings of a re-evaluated container
    /// </summary>
    /// <param name="dockerInstanceId">Docker instance identifier</param>
    /// <param name="containerId">Container identifier</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task DeactivateSupersededRuntimeFindingsAsync(Guid dockerInstanceId,
                                                                string containerId,
                                                                CancellationToken cancellationToken)
    {
        var supersededFindings = await _dbContext.UpdateFindings.Include(entity => entity.TagCandidates)
                                                                .Include(entity => entity.ContainerSnapshot)
                                                                .Where(entity => entity.ContainerSnapshot != null
                                                                                 && entity.ContainerSnapshot.DockerInstanceId == dockerInstanceId
                                                                                 && entity.ContainerSnapshot.ContainerId == containerId
                                                                                 && entity.IsActive
                                                                                 && entity.Type != UpdateFindingType.DerivedBaseRuntimeUpdate)
                                                                .ToListAsync(cancellationToken)
                                                                .ConfigureAwait(false);

        DeactivateFindings(supersededFindings);
    }

    /// <summary>
    /// Load the active findings of every type of the container of a snapshot
    /// </summary>
    /// <param name="dockerInstanceId">Docker instance identifier</param>
    /// <param name="containerId">Container identifier</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Active findings</returns>
    private async Task<IReadOnlyList<UpdateFinding>> LoadActiveFindingsAsync(Guid dockerInstanceId,
                                                                             string containerId,
                                                                             CancellationToken cancellationToken)
    {
        return await _dbContext.UpdateFindings.Include(entity => entity.TagCandidates)
                                              .Include(entity => entity.ContainerSnapshot)
                                              .Where(entity => entity.ContainerSnapshot != null
                                                               && entity.ContainerSnapshot.DockerInstanceId == dockerInstanceId
                                                               && entity.ContainerSnapshot.ContainerId == containerId
                                                               && entity.IsActive)
                                              .ToListAsync(cancellationToken)
                                              .ConfigureAwait(false);
    }

    /// <summary>
    /// Load the image version and version tags of the latest earlier snapshot of a container
    /// </summary>
    /// <param name="dockerInstanceId">Docker instance identifier</param>
    /// <param name="containerId">Container identifier</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Untracked snapshot with the image version, version tags and recording time, or null</returns>
    private async Task<ContainerSnapshot?> LoadPreviousSnapshotAsync(Guid dockerInstanceId,
                                                                     string containerId,
                                                                     CancellationToken cancellationToken)
    {
        var previousSnapshots = await _dbContext.ContainerSnapshots.Where(entity => entity.DockerInstanceId == dockerInstanceId
                                                                                    && entity.ContainerId == containerId)
                                                                   .Select(entity => new ContainerSnapshot
                                                                                     {
                                                                                         ImageVersionId = entity.ImageVersionId,
                                                                                         ResolvedVersionTag = entity.ResolvedVersionTag,
                                                                                         AvailableUpdateVersionTag = entity.AvailableUpdateVersionTag,
                                                                                         RecordedAtUtc = entity.RecordedAtUtc,
                                                                                     })
                                                                   .ToListAsync(cancellationToken)
                                                                   .ConfigureAwait(false);

        return previousSnapshots.OrderByDescending(entity => entity.RecordedAtUtc)
                                .FirstOrDefault();
    }

    /// <summary>
    /// Load the active derived base-runtime findings of the container of a snapshot
    /// </summary>
    /// <param name="snapshot">Current container snapshot</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Active derived findings</returns>
    private async Task<IReadOnlyList<UpdateFinding>> LoadActiveDerivedFindingsAsync(ContainerSnapshot snapshot,
                                                                                    CancellationToken cancellationToken)
    {
        var dockerInstanceId = snapshot.DockerInstanceId;
        var containerId = snapshot.ContainerId;

        return await _dbContext.UpdateFindings.Include(entity => entity.TagCandidates)
                                              .Include(entity => entity.ContainerSnapshot)
                                              .Where(entity => entity.ContainerSnapshot != null
                                                               && entity.ContainerSnapshot.DockerInstanceId == dockerInstanceId
                                                               && entity.ContainerSnapshot.ContainerId == containerId
                                                               && entity.IsActive
                                                               && entity.Type == UpdateFindingType.DerivedBaseRuntimeUpdate)
                                              .ToListAsync(cancellationToken)
                                              .ConfigureAwait(false);
    }

    /// <summary>
    /// Deactivate active runtime findings of containers that are no longer present on the instance
    /// </summary>
    /// <param name="dockerInstanceId">Docker instance identifier</param>
    /// <param name="discoveredContainerIds">Container identifiers observed in the current discovery</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task DeactivateRemovedRuntimeFindingsAsync(Guid dockerInstanceId,
                                                             IReadOnlyCollection<string> discoveredContainerIds,
                                                             CancellationToken cancellationToken)
    {
        var supersededFindings = await _dbContext.UpdateFindings.Include(entity => entity.TagCandidates)
                                                                .Include(entity => entity.ContainerSnapshot)
                                                                .Where(entity => entity.ContainerSnapshot != null
                                                                                 && entity.ContainerSnapshot.DockerInstanceId == dockerInstanceId
                                                                                 && entity.IsActive
                                                                                 && discoveredContainerIds.Contains(entity.ContainerSnapshot.ContainerId) == false)
                                                                .ToListAsync(cancellationToken)
                                                                .ConfigureAwait(false);

        DeactivateFindings(supersededFindings);
    }

    /// <summary>
    /// Create a runtime update finding
    /// </summary>
    /// <param name="scanRun">Scan run</param>
    /// <param name="snapshot">Container snapshot</param>
    /// <param name="subjectImageVersion">Subject image version</param>
    /// <param name="evaluation">Update evaluation</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task CreateRuntimeFindingAsync(ScanRun scanRun,
                                                 ContainerSnapshot snapshot,
                                                 ImageVersion subjectImageVersion,
                                                 UpdateEvaluationResult evaluation,
                                                 CancellationToken cancellationToken)
    {
        await EnsureRegistryRepositoryLoadedAsync(subjectImageVersion, cancellationToken).ConfigureAwait(false);

        Guid? recommendedImageVersionId = null;

        if (string.IsNullOrWhiteSpace(evaluation.RecommendedTag) == false)
        {
            var recommendedVersion = await _imageCatalogRepository.GetOrCreateImageVersionAsync(subjectImageVersion.RegistryRepository.Registry,
                                                                                                subjectImageVersion.RegistryRepository.Repository,
                                                                                                evaluation.RecommendedTag,
                                                                                                evaluation.RecommendedDigest,
                                                                                                cancellationToken: cancellationToken)
                                                                  .ConfigureAwait(false);
            recommendedImageVersionId = recommendedVersion.Id;
        }

        var finding = new UpdateFinding
                      {
                          ScanRunId = scanRun.Id,
                          ContainerSnapshotId = snapshot.Id,
                          SubjectImageVersionId = subjectImageVersion.Id,
                          RecommendedImageVersionId = recommendedImageVersionId,
                          Type = evaluation.Status == UpdateEvaluationStatus.UpdateAvailable
                                     ? UpdateFindingType.RuntimeImageUpdate
                                     : UpdateFindingType.TagRecommendation,
                          Summary = evaluation.Summary,
                          Details = evaluation.Details,
                      };

        foreach (var candidate in evaluation.Candidates.Select((value, index) => new
                                                                                 {
                                                                                     Value = value,
                                                                                     Index = index
                                                                                 }))
        {
            if (UpdateFindingPersistenceHelper.HasPersistableDigest(candidate.Value.Digest) == false)
            {
                continue;
            }

            finding.TagCandidates.Add(new TagCandidate
                                      {
                                          Tag = candidate.Value.Tag,
                                          Digest = UpdateFindingPersistenceHelper.NormalizeCandidateDigest(candidate.Value.Digest),
                                          Rank = candidate.Index + 1,
                                          IsRecommended = string.Equals(candidate.Value.Tag,
                                                                        evaluation.RecommendedTag,
                                                                        evaluation.IsPinned
                                                                            ? StringComparison.Ordinal
                                                                            : StringComparison.OrdinalIgnoreCase),
                                          PublishedAtUtc = candidate.Value.PublishedAtUtc,
                                          Reason = candidate.Value.Reason ?? evaluation.Summary,
                                      });
        }

        _dbContext.UpdateFindings.Add(finding);
    }

    /// <summary>
    /// Create a derived base-runtime finding when the local image uses an outdated .NET runtime
    /// </summary>
    /// <param name="findingContext">Subject of the finding</param>
    /// <param name="container">Runtime container descriptor</param>
    /// <param name="inspectData">Current image inspect data</param>
    /// <param name="configuredInstance">Configured Docker instance</param>
    /// <param name="ownRepositoryKeys">Known own repository keys</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task CreateDerivedBaseRuntimeFindingAsync(RuntimeFindingContext findingContext,
                                                            RuntimeContainerDescriptor container,
                                                            DockerImageInspectData? inspectData,
                                                            DockerInstanceOptions configuredInstance,
                                                            IReadOnlySet<string> ownRepositoryKeys,
                                                            CancellationToken cancellationToken)
    {
        await EnsureRegistryRepositoryLoadedAsync(findingContext.SubjectImageVersion, cancellationToken).ConfigureAwait(false);

        var previousFindings = await LoadActiveDerivedFindingsAsync(findingContext.Snapshot, cancellationToken).ConfigureAwait(false);

        if (inspectData is null)
        {
            KeepFindings(previousFindings, findingContext.Snapshot);

            return;
        }

        var imageReferenceOrId = string.IsNullOrWhiteSpace(container.LocalImageId)
                                     ? container.ImageReference
                                     : container.LocalImageId;
        var historyResult = await _dockerInstanceClient.GetImageHistoryAsync(configuredInstance,
                                                                             imageReferenceOrId,
                                                                             cancellationToken)
                                                       .ConfigureAwait(false);

        if (historyResult.Status != ExternalOperationStatus.Succeeded || historyResult.Data is null)
        {
            KeepFindings(previousFindings, findingContext.Snapshot);

            return;
        }

        var runtimeDescriptor = _derivedBaseRuntimeDetector.Detect(inspectData, historyResult.Data);

        if (runtimeDescriptor?.RuntimeVersion is null
            || string.IsNullOrWhiteSpace(runtimeDescriptor.ChannelVersion))
        {
            DeactivateFindings(previousFindings);

            return;
        }

        findingContext.IsOwnImage = ownRepositoryKeys.Contains(CreateRepositoryKey(findingContext.SubjectImageVersion));

        switch (runtimeDescriptor.Kind)
        {
            case DerivedBaseRuntimeKind.DotNet:
                {
                    await CreateDotNetRuntimeFindingAsync(findingContext,
                                                          runtimeDescriptor,
                                                          runtimeDescriptor.RuntimeVersion,
                                                          runtimeDescriptor.ChannelVersion,
                                                          previousFindings,
                                                          cancellationToken).ConfigureAwait(false);
                }
                break;

            case DerivedBaseRuntimeKind.Nginx:
                {
                    await CreateNginxRuntimeFindingAsync(findingContext,
                                                         runtimeDescriptor,
                                                         runtimeDescriptor.RuntimeVersion,
                                                         runtimeDescriptor.ChannelVersion,
                                                         previousFindings,
                                                         cancellationToken).ConfigureAwait(false);
                }
                break;
        }
    }

    /// <summary>
    /// Create a derived base-runtime finding for a runtime container running an outdated .NET runtime
    /// </summary>
    /// <param name="findingContext">Subject of the finding</param>
    /// <param name="runtimeDescriptor">Detected runtime descriptor</param>
    /// <param name="runtimeVersion">Detected runtime version</param>
    /// <param name="channelVersion">Detected runtime channel version</param>
    /// <param name="previousFindings">Active derived findings of the container from earlier scans</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task CreateDotNetRuntimeFindingAsync(RuntimeFindingContext findingContext,
                                                       DerivedBaseRuntimeDescriptor runtimeDescriptor,
                                                       Version runtimeVersion,
                                                       string channelVersion,
                                                       IReadOnlyList<UpdateFinding> previousFindings,
                                                       CancellationToken cancellationToken)
    {
        var releaseResult = await _dotNetReleaseMetadataService.GetChannelReleaseAsync(channelVersion, cancellationToken)
                                                               .ConfigureAwait(false);

        if (releaseResult.Status != ExternalOperationStatus.Succeeded || releaseResult.Data is null)
        {
            KeepFindings(previousFindings, findingContext.Snapshot);

            return;
        }

        DeactivateFindings(previousFindings);

        if (IsPatchBehind(runtimeVersion, releaseResult.Data.LatestRuntimeVersion) == false)
        {
            return;
        }

        _dbContext.UpdateFindings.Add(new UpdateFinding
                                      {
                                          ScanRunId = findingContext.ScanRun.Id,
                                          ContainerSnapshotId = findingContext.Snapshot.Id,
                                          SubjectImageVersionId = findingContext.SubjectImageVersion.Id,
                                          Type = UpdateFindingType.DerivedBaseRuntimeUpdate,
                                          Summary = findingContext.IsOwnImage
                                                        ? "Own image uses an outdated .NET base runtime"
                                                        : "A linked image uses an outdated .NET base runtime",
                                          Details = BuildDotNetDerivedBaseRuntimeDetails(findingContext.DockerInstanceName,
                                                                                         findingContext.Snapshot,
                                                                                         runtimeDescriptor,
                                                                                         releaseResult.Data,
                                                                                         findingContext.IsOwnImage),
                                      });
    }

    /// <summary>
    /// Create a derived base-runtime finding for a runtime container running an outdated NGINX runtime
    /// </summary>
    /// <param name="findingContext">Subject of the finding</param>
    /// <param name="runtimeDescriptor">Detected runtime descriptor</param>
    /// <param name="runtimeVersion">Detected runtime version</param>
    /// <param name="channelVersion">Detected runtime channel version</param>
    /// <param name="previousFindings">Active derived findings of the container from earlier scans</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task CreateNginxRuntimeFindingAsync(RuntimeFindingContext findingContext,
                                                      DerivedBaseRuntimeDescriptor runtimeDescriptor,
                                                      Version runtimeVersion,
                                                      string channelVersion,
                                                      IReadOnlyList<UpdateFinding> previousFindings,
                                                      CancellationToken cancellationToken)
    {
        var releaseResult = await _nginxReleaseMetadataService.GetChannelReleaseAsync(channelVersion, cancellationToken)
                                                              .ConfigureAwait(false);

        if (releaseResult.Status != ExternalOperationStatus.Succeeded || releaseResult.Data is null)
        {
            KeepFindings(previousFindings, findingContext.Snapshot);

            return;
        }

        DeactivateFindings(previousFindings);

        if (IsPatchBehind(runtimeVersion, releaseResult.Data.LatestVersion) == false)
        {
            return;
        }

        _dbContext.UpdateFindings.Add(new UpdateFinding
                                      {
                                          ScanRunId = findingContext.ScanRun.Id,
                                          ContainerSnapshotId = findingContext.Snapshot.Id,
                                          SubjectImageVersionId = findingContext.SubjectImageVersion.Id,
                                          Type = UpdateFindingType.DerivedBaseRuntimeUpdate,
                                          Summary = findingContext.IsOwnImage
                                                        ? "Own image uses an outdated NGINX base runtime"
                                                        : "A linked image uses an outdated NGINX base runtime",
                                          Details = BuildNginxDerivedBaseRuntimeDetails(findingContext.DockerInstanceName,
                                                                                        findingContext.Snapshot,
                                                                                        runtimeDescriptor,
                                                                                        releaseResult.Data,
                                                                                        findingContext.IsOwnImage),
                                      });
    }

    /// <summary>
    /// Inspect the current local image when possible
    /// </summary>
    /// <param name="configuredInstance">Configured Docker instance</param>
    /// <param name="container">Runtime container descriptor</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Inspect payload or null</returns>
    private async Task<DockerImageInspectData?> GetCurrentImageInspectDataAsync(DockerInstanceOptions configuredInstance,
                                                                                RuntimeContainerDescriptor container,
                                                                                CancellationToken cancellationToken)
    {
        var imageReferenceOrId = string.IsNullOrWhiteSpace(container.LocalImageId)
                                     ? container.ImageReference
                                     : container.LocalImageId;
        var inspectResult = await _dockerInstanceClient.InspectImageAsync(configuredInstance,
                                                                          imageReferenceOrId,
                                                                          cancellationToken)
                                                       .ConfigureAwait(false);

        return inspectResult.Status == ExternalOperationStatus.Succeeded
                   ? inspectResult.Data
                   : null;
    }

    /// <summary>
    /// Load the resolved version tag of the latest earlier snapshot with the same image version
    /// </summary>
    /// <param name="dockerInstanceId">Docker instance identifier</param>
    /// <param name="containerId">Container identifier</param>
    /// <param name="imageVersionId">Image version identifier</param>
    /// <param name="currentDigest">Current running digest</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Previously resolved version tag or null</returns>
    private async Task<string?> GetPreviousResolvedVersionTagAsync(Guid dockerInstanceId,
                                                                   string containerId,
                                                                   Guid imageVersionId,
                                                                   string? currentDigest,
                                                                   CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentDigest))
        {
            return null;
        }

        var previousSnapshots = await _dbContext.ContainerSnapshots.Where(entity => entity.DockerInstanceId == dockerInstanceId
                                                                                    && entity.ContainerId == containerId
                                                                                    && entity.ImageVersionId == imageVersionId
                                                                                    && entity.ResolvedVersionTag != null
                                                                                    && entity.ResolvedVersionTag != string.Empty)
                                                                   .Select(entity => new
                                                                                     {
                                                                                         entity.RecordedAtUtc,
                                                                                         entity.ResolvedVersionTag,
                                                                                     })
                                                                   .ToListAsync(cancellationToken)
                                                                   .ConfigureAwait(false);

        return previousSnapshots.OrderByDescending(entity => entity.RecordedAtUtc)
                                .Select(entity => entity.ResolvedVersionTag)
                                .FirstOrDefault();
    }

    /// <summary>
    /// Ensure the registry repository navigation is available on an image version
    /// </summary>
    /// <param name="imageVersion">Image version</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task EnsureRegistryRepositoryLoadedAsync(ImageVersion imageVersion, CancellationToken cancellationToken)
    {
        if (imageVersion.RegistryRepository is not null)
        {
            return;
        }

        var registryRepository = await _dbContext.RegistryRepositories
                                                 .SingleOrDefaultAsync(entity => entity.Id == imageVersion.RegistryRepositoryId, cancellationToken)
                                                 .ConfigureAwait(false) ?? throw new InvalidOperationException($"Registry repository '{imageVersion.RegistryRepositoryId}' was not found for image version '{imageVersion.Id}'");

        imageVersion.RegistryRepository = registryRepository;
    }

    /// <summary>
    /// Load normalized repository keys for own observed images
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Own repository keys</returns>
    private async Task<IReadOnlySet<string>> LoadOwnRepositoryKeysAsync(CancellationToken cancellationToken)
    {
        var observedImages = await _dbContext.ObservedImages.Include(entity => entity.CurrentImageVersion.RegistryRepository)
                                                            .Where(entity => entity.Source == RegistrationSource.Discovery
                                                                             && entity.StateReason != ObservedImageStateReason.Ignored)
                                                            .ToListAsync(cancellationToken)
                                                            .ConfigureAwait(false);
        var repositoryKeys = observedImages.Select(entity => CreateRepositoryKey(entity.CurrentImageVersion.RegistryRepository.Registry,
                                                                                 entity.CurrentImageVersion.RegistryRepository.Repository))
                                           .ToList();

        return repositoryKeys.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Save the pending changes of the scan and, when that fails, the scan run alone as failed
    /// </summary>
    /// <param name="scanRun">Scan run</param>
    /// <param name="isRunStored">Is the run already stored?</param>
    /// <param name="statusMessages">Status messages gathered so far</param>
    /// <param name="subjectName">Name of the scanned Docker instance for the log</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private Task SaveScanRunAsync(ScanRun scanRun,
                                  bool isRunStored,
                                  List<string> statusMessages,
                                  string subjectName,
                                  CancellationToken cancellationToken)
    {
        return ScanRunSaver.SaveAsync(_dbContext,
                                      scanRun,
                                      isRunStored,
                                      statusMessages,
                                      "Runtime container scan could not be saved",
                                      exception => _logger.RuntimeContainerScanRunSaveFailed(exception, subjectName),
                                      cancellationToken);
    }

    #endregion // Methods

    #region IRuntimeContainerScanOrchestrator

    /// <inheritdoc/>
    public async Task ScanAllAsync(ScanTriggerSource triggerSource, CancellationToken cancellationToken = default)
    {
        await _instanceDiscoveryService.SynchronizeConfiguredInstancesAsync(cancellationToken)
                                       .ConfigureAwait(false);

        var optionsByName = _optionsMonitor.CurrentValue.DockerInstances.ToDictionary(entity => entity.Name, StringComparer.OrdinalIgnoreCase);
        var dockerInstances = await _dbContext.DockerInstances.Where(entity => entity.IsEnabled)
                                                              .ToListAsync(cancellationToken)
                                                              .ConfigureAwait(false);

        var skippedInstanceCount = 0;

        if (dockerInstances.Count == 0)
        {
            _logger.RuntimeContainerScanBatchSkipped(triggerSource);

            return;
        }

        _logger.RuntimeContainerScanBatchStarted(triggerSource, dockerInstances.Count);

        foreach (var dockerInstance in dockerInstances)
        {
            if (optionsByName.TryGetValue(dockerInstance.Name, out var configuredInstance) == false)
            {
                skippedInstanceCount++;

                _logger.RuntimeContainerScanSkippedConfigurationMissing(dockerInstance.Name);

                continue;
            }

            if (configuredInstance.Enabled == false)
            {
                skippedInstanceCount++;

                _logger.RuntimeContainerScanSkippedConfigurationDisabled(dockerInstance.Name);

                continue;
            }

            try
            {
                await ScanInstanceAsync(dockerInstance,
                                        configuredInstance,
                                        triggerSource,
                                        cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                _dbContext.ChangeTracker.Clear();

                _logger.RuntimeContainerScanBatchItemFailed(exception, dockerInstance.Name);
            }
        }

        _logger.RuntimeContainerScanBatchCompleted(triggerSource,
                                                   dockerInstances.Count - skippedInstanceCount,
                                                   skippedInstanceCount);
    }

    #endregion // IRuntimeContainerScanOrchestrator
}