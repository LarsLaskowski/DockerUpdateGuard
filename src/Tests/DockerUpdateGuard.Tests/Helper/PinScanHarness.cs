using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Data.Repositories;
using DockerUpdateGuard.Docker;
using DockerUpdateGuard.DockerHub;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Tests.Data;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Runtime scans of one Docker instance over a SQLite database, with postgres and redis registry answers a test can change
/// </summary>
internal sealed class PinScanHarness : IDisposable
{
    #region Constants

    /// <summary>
    /// Repository of the database containers
    /// </summary>
    public const string Postgres = "library/postgres";

    /// <summary>
    /// Repository of the cache containers
    /// </summary>
    public const string Redis = "library/redis";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Database of the scans
    /// </summary>
    private readonly SqliteTestDatabase _database = new();

    /// <summary>
    /// Containers the next discovery reports
    /// </summary>
    private IReadOnlyList<RuntimeContainerDescriptor> _containers = [];

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    public PinScanHarness()
    {
        Listings[Postgres] = ExternalOperationResult.Succeeded<IReadOnlyList<DockerHubTagData>>([
                                                                                                    PinTestData.CreateTag("16.4", "sha256:run"),
                                                                                                    PinTestData.CreateTag("16.5", "sha256:165", 2),
                                                                                                ]);
        Listings[Redis] = ExternalOperationResult.Succeeded<IReadOnlyList<DockerHubTagData>>([PinTestData.CreateTag("7.0", "sha256:redis")]);
        SetTag(Postgres, "16.4", "sha256:run");
        SetTag(Postgres, "16.3", "sha256:163");
        SetTag(Postgres, "16.2", "sha256:162");
        SetTag(Redis, "7.0", "sha256:redis");
        SetTag(Redis, "6.0", "sha256:redis60");
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Interceptor of the scan's database commands
    /// </summary>
    public TagSelectionCommandInterceptor Interceptor { get; } = new();

    /// <summary>
    /// Tag listing per repository
    /// </summary>
    public Dictionary<string, ExternalOperationResult<IReadOnlyList<DockerHubTagData>>> Listings { get; } = [];

    /// <summary>
    /// Tag lookup answers by repository and tag; a missing entry answers not found
    /// </summary>
    public Dictionary<string, ExternalOperationResult<DockerHubTagData>> TagResults { get; } = [];

    /// <summary>
    /// Actions run while a tag is looked up, by repository and tag
    /// </summary>
    public Dictionary<string, Func<Task>> LookupActions { get; } = [];

    /// <summary>
    /// Answer of every image inspection
    /// </summary>
    public ExternalOperationResult<DockerImageInspectData> Inspection { get; set; } = ExternalOperationResult.Succeeded(new DockerImageInspectData
                                                                                                                        {
                                                                                                                            OperatingSystem = "linux",
                                                                                                                            Architecture = "arm64",
                                                                                                                        });

    /// <summary>
    /// Tag lookups as repository, tag, operating system and architecture
    /// </summary>
    public List<string> Lookups { get; } = [];

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Create a discovered container
    /// </summary>
    /// <param name="containerId">Container identifier</param>
    /// <param name="name">Container name</param>
    /// <param name="repository">Repository</param>
    /// <param name="tag">Running tag</param>
    /// <param name="digest">Running digest</param>
    /// <returns>Container descriptor</returns>
    public static RuntimeContainerDescriptor CreateContainer(string containerId,
                                                             string name,
                                                             string repository = Postgres,
                                                             string tag = "16.4",
                                                             string digest = "sha256:run")
    {
        return new RuntimeContainerDescriptor
               {
                   ContainerId = containerId,
                   Name = name,
                   ImageReference = $"docker.io/{repository}:{tag}@{digest}",
                   RuntimeStatus = ContainerRuntimeStatus.Running,
                   IsRunning = true,
               };
    }

    /// <summary>
    /// Create a lookup answer of a status other than succeeded
    /// </summary>
    /// <typeparam name="T">Data type</typeparam>
    /// <param name="status">Status</param>
    /// <param name="message">Message</param>
    /// <returns>Result</returns>
    public static ExternalOperationResult<T> CreateFailure<T>(ExternalOperationStatus status, string message)
    {
        return status switch
               {
                   ExternalOperationStatus.NotFound => ExternalOperationResult.NotFound<T>(message),
                   ExternalOperationStatus.Unsupported => ExternalOperationResult.Unsupported<T>(message),
                   ExternalOperationStatus.NotConfigured => ExternalOperationResult.NotConfigured<T>(message),
                   ExternalOperationStatus.Unknown => ExternalOperationResult.Unknown<T>(message),
                   _ => ExternalOperationResult.Failed<T>(message),
               };
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Let the tag lookup find a tag
    /// </summary>
    /// <param name="repository">Repository</param>
    /// <param name="tag">Tag</param>
    /// <param name="digest">Registry digest</param>
    public void SetTag(string repository, string tag, string? digest)
    {
        TagResults[$"{repository}:{tag}"] = ExternalOperationResult.Succeeded(PinTestData.CreateTag(tag, digest));
    }

    /// <summary>
    /// Run a runtime scan that discovers the given containers
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <param name="containers">Discovered containers</param>
    /// <returns>Task</returns>
    public async Task ScanAsync(CancellationToken cancellationToken, params RuntimeContainerDescriptor[] containers)
    {
        _containers = containers;

        var dbContext = _database.CreateDbContext(Interceptor);

        await using (dbContext.ConfigureAwait(false))
        {
            var orchestrator = CreateOrchestrator(dbContext);

            await orchestrator.ScanAllAsync(ScanTriggerSource.Manual, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Store a pin as a user made it
    /// </summary>
    /// <param name="containerId">Container identifier</param>
    /// <param name="repository">Repository the pin was made for</param>
    /// <param name="tag">Pinned tag</param>
    /// <param name="digest">Pinned digest, empty without one</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    public async Task SeedPinAsync(string containerId,
                                   string repository,
                                   string tag,
                                   string digest,
                                   CancellationToken cancellationToken)
    {
        var dbContext = _database.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            await CreateDiscoveryService(dbContext).SynchronizeConfiguredInstancesAsync(cancellationToken)
                                                   .ConfigureAwait(false);

            var dockerInstance = await dbContext.DockerInstances.SingleAsync(cancellationToken).ConfigureAwait(false);
            var registryRepository = await new ImageCatalogRepository(dbContext).GetOrCreateRegistryRepositoryAsync("docker.io", repository, cancellationToken)
                                                                                .ConfigureAwait(false);

            dbContext.RuntimeContainerTagSelections.Add(new RuntimeContainerTagSelection
                                                        {
                                                            DockerInstanceId = dockerInstance.Id,
                                                            RegistryRepositoryId = registryRepository.Id,
                                                            ContainerId = containerId,
                                                            Tag = tag,
                                                            Digest = digest,
                                                            SelectedAtUtc = PinTestData.PinnedAtUtc,
                                                        });

            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Change the tag and digest of every pin, as the user does when pinning another tag
    /// </summary>
    /// <param name="tag">New tag</param>
    /// <param name="digest">New digest</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    public async Task ChangePinsAsync(string tag, string digest, CancellationToken cancellationToken)
    {
        var dbContext = _database.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var pins = await dbContext.RuntimeContainerTagSelections.ToListAsync(cancellationToken).ConfigureAwait(false);

            pins.ForEach(pin =>
                         {
                             pin.Tag = tag;
                             pin.Digest = digest;
                         });

            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Delete the pin of a container
    /// </summary>
    /// <param name="containerId">Container identifier</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    public async Task ClearPinAsync(string containerId, CancellationToken cancellationToken)
    {
        var dbContext = _database.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            await dbContext.RuntimeContainerTagSelections.Where(pin => pin.ContainerId == containerId)
                                                         .ExecuteDeleteAsync(cancellationToken)
                                                         .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Read the stored pins
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Pins ordered by container identifier</returns>
    public async Task<List<RuntimeContainerTagSelection>> ReadPinsAsync(CancellationToken cancellationToken)
    {
        var dbContext = _database.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var pins = await dbContext.RuntimeContainerTagSelections.ToListAsync(cancellationToken).ConfigureAwait(false);

            return [.. pins.OrderBy(pin => pin.ContainerId, StringComparer.Ordinal)];
        }
    }

    /// <summary>
    /// Read the latest snapshot of a container
    /// </summary>
    /// <param name="containerId">Container identifier</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Snapshot</returns>
    public async Task<ContainerSnapshot> ReadSnapshotAsync(string containerId, CancellationToken cancellationToken)
    {
        var dbContext = _database.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var snapshots = await dbContext.ContainerSnapshots.Where(snapshot => snapshot.ContainerId == containerId)
                                                              .ToListAsync(cancellationToken)
                                                              .ConfigureAwait(false);

            return snapshots.OrderByDescending(snapshot => snapshot.RecordedAtUtc).First();
        }
    }

    /// <summary>
    /// Read the active findings of the containers of the given identifier
    /// </summary>
    /// <param name="containerId">Container identifier</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Active findings with candidates and recommended version</returns>
    public async Task<List<UpdateFinding>> ReadFindingsAsync(string containerId, CancellationToken cancellationToken)
    {
        var dbContext = _database.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            return await dbContext.UpdateFindings.Include(finding => finding.TagCandidates)
                                                 .Include(finding => finding.RecommendedImageVersion)
                                                 .Include(finding => finding.ContainerSnapshot)
                                                 .Where(finding => finding.IsActive && finding.ContainerSnapshot!.ContainerId == containerId)
                                                 .ToListAsync(cancellationToken)
                                                 .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Read the latest scan run
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Scan run</returns>
    public async Task<ScanRun> ReadScanRunAsync(CancellationToken cancellationToken)
    {
        var dbContext = _database.CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var scanRuns = await dbContext.ScanRuns.ToListAsync(cancellationToken).ConfigureAwait(false);

            return scanRuns.OrderByDescending(scanRun => scanRun.StartedAtUtc).First();
        }
    }

    /// <summary>
    /// Create the discovery service of the only configured instance
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <returns>Instance discovery service</returns>
    private static InstanceDiscoveryService CreateDiscoveryService(DockerUpdateGuardDbContext dbContext)
    {
        return new InstanceDiscoveryService(dbContext, new TestLogger<InstanceDiscoveryService>(), CreateOptionsMonitor());
    }

    /// <summary>
    /// Create the options of one configured instance
    /// </summary>
    /// <returns>Options monitor</returns>
    private static TestOptionsMonitor<DockerUpdateGuardOptions> CreateOptionsMonitor()
    {
        return new TestOptionsMonitor<DockerUpdateGuardOptions>(new DockerUpdateGuardOptions
                                                                {
                                                                    DockerInstances = [
                                                                                          new DockerInstanceOptions
                                                                                          {
                                                                                              Name = "Production",
                                                                                              BaseUrl = "https://docker.example.test",
                                                                                              Enabled = true,
                                                                                          },
                                                                                      ],
                                                                });
    }

    /// <summary>
    /// Create the Docker instance client of the scans
    /// </summary>
    /// <returns>Docker instance client</returns>
    private IDockerInstanceClient CreateDockerInstanceClient()
    {
        var client = Substitute.For<IDockerInstanceClient>();

        client.DiscoverContainersAsync(Arg.Any<DockerInstanceOptions>(), Arg.Any<CancellationToken>())
              .Returns(_ => ExternalOperationResult.Succeeded(_containers));
        client.InspectImageAsync(Arg.Any<DockerInstanceOptions>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
              .Returns(_ => Inspection);
        client.GetImageHistoryAsync(Arg.Any<DockerInstanceOptions>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
              .Returns(ExternalOperationResult.NotFound<IReadOnlyList<DockerImageHistoryEntryData>>("No history"));

        return client;
    }

    /// <summary>
    /// Create the registry of the scans
    /// </summary>
    /// <returns>Registry metadata service</returns>
    private IRegistryMetadataService CreateRegistry()
    {
        var registry = Substitute.For<IRegistryMetadataService>();

        registry.GetTagsAsync(Arg.Any<string>(),
                              Arg.Any<string>(),
                              Arg.Any<string?>(),
                              Arg.Any<string?>(),
                              Arg.Any<RegistryTagQueryOptions?>(),
                              Arg.Any<CancellationToken>())
                .Returns(call => Listings[call.ArgAt<string>(1)]);
        registry.GetTagAsync(Arg.Any<ImageReference>(),
                             Arg.Any<string?>(),
                             Arg.Any<string?>(),
                             Arg.Any<CancellationToken>())
                .Returns(call => LookUpAsync(call.ArgAt<ImageReference>(0), call.ArgAt<string?>(1), call.ArgAt<string?>(2)));

        return registry;
    }

    /// <summary>
    /// Answer a tag lookup, running the action of the tag first
    /// </summary>
    /// <param name="image">Looked up reference</param>
    /// <param name="operatingSystem">Operating system</param>
    /// <param name="architecture">Architecture</param>
    /// <returns>Lookup result</returns>
    private async Task<ExternalOperationResult<DockerHubTagData>> LookUpAsync(ImageReference image, string? operatingSystem, string? architecture)
    {
        var key = $"{image.Repository}:{image.Tag}";

        Lookups.Add($"{key}|{operatingSystem}|{architecture}");

        if (LookupActions.TryGetValue(key, out var action))
        {
            await action().ConfigureAwait(false);
        }

        return TagResults.TryGetValue(key, out var result)
                   ? result
                   : ExternalOperationResult.NotFound<DockerHubTagData>("Tag not found");
    }

    /// <summary>
    /// Create an orchestrator over a database context
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <returns>Orchestrator</returns>
    private RuntimeContainerScanOrchestrator CreateOrchestrator(DockerUpdateGuardDbContext dbContext)
    {
        return new RuntimeContainerScanOrchestrator(new ApplicationTelemetry(),
                                                    dbContext,
                                                    CreateDockerInstanceClient(),
                                                    Substitute.For<IDerivedBaseRuntimeDetector>(),
                                                    Substitute.For<IDotNetReleaseMetadataService>(),
                                                    Substitute.For<INginxReleaseMetadataService>(),
                                                    new ImageCatalogRepository(dbContext),
                                                    new ImageReferenceParser(),
                                                    CreateDiscoveryService(dbContext),
                                                    new TestLogger<RuntimeContainerScanOrchestrator>(),
                                                    CreateOptionsMonitor(),
                                                    CreateRegistry(),
                                                    PinTestData.CreateService());
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _database.Dispose();
    }

    #endregion // IDisposable
}