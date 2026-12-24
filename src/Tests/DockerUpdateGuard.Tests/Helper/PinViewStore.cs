using DockerUpdateGuard.Data;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Data.Repositories;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// EF Core InMemory database of the view and selection service tests with a running postgres 16.4 per container
/// </summary>
internal sealed class PinViewStore
{
    #region Fields

    /// <summary>
    /// Name of the database
    /// </summary>
    private readonly string _databaseName = Guid.NewGuid().ToString();

    #endregion // Fields

    #region Static properties

    /// <summary>
    /// Start of the scan run that recorded the snapshots
    /// </summary>
    public static DateTimeOffset ScanStartedAtUtc { get; } = new(2029, 12, 20, 12, 00, 00, TimeSpan.Zero);

    #endregion // Static properties

    #region Properties

    /// <summary>
    /// Docker instance of all containers
    /// </summary>
    public Guid DockerInstanceId { get; } = Guid.NewGuid();

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Create the finding that recommends the older tag 16.3
    /// </summary>
    /// <param name="scanRun">Scan run</param>
    /// <param name="snapshot">Snapshot</param>
    /// <param name="current">Running image version</param>
    /// <param name="target">Recommended image version</param>
    /// <param name="targetDigest">Digest of the candidate</param>
    /// <returns>Update finding</returns>
    private static UpdateFinding CreateFinding(ScanRun scanRun,
                                               ContainerSnapshot snapshot,
                                               ImageVersion current,
                                               ImageVersion target,
                                               string targetDigest)
    {
        var finding = new UpdateFinding
                      {
                          ScanRun = scanRun,
                          ContainerSnapshot = snapshot,
                          SubjectImageVersionId = current.Id,
                          RecommendedImageVersionId = target.Id,
                          Type = UpdateFindingType.RuntimeImageUpdate,
                          Summary = "Pinned tag '16.3' is the update target",
                          IsActive = true,
                      };

        finding.TagCandidates.Add(new TagCandidate
                                  {
                                      Tag = "16.3",
                                      Digest = targetDigest,
                                      PublishedAtUtc = new DateTimeOffset(2029, 12, 01, 12, 00, 00, TimeSpan.Zero),
                                      Reason = "Pinned tag '16.3' is the update target",
                                      IsRecommended = true,
                                      Rank = 1,
                                  });

        return finding;
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Create a context of the database
    /// </summary>
    /// <param name="interceptors">Interceptors of the context</param>
    /// <returns>Database context</returns>
    public DockerUpdateGuardDbContext CreateDbContext(params IInterceptor[] interceptors)
    {
        return new DockerUpdateGuardDbContext(new DbContextOptionsBuilder<DockerUpdateGuardDbContext>().UseInMemoryDatabase(_databaseName)
                                                                                                       .AddInterceptors(interceptors)
                                                                                                       .Options);
    }

    /// <summary>
    /// Store containers with their snapshot, finding and pin
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <param name="seeds">Containers</param>
    /// <returns>Task</returns>
    public async Task SeedAsync(CancellationToken cancellationToken, params PinViewSeed[] seeds)
    {
        var dbContext = CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var dockerInstance = new DockerInstance
                                 {
                                     Id = DockerInstanceId,
                                     Name = "Production",
                                     EndpointUri = "https://docker.example.test",
                                     ConnectionKind = DockerConnectionKind.Https,
                                 };
            var scanRun = new ScanRun
                          {
                              Type = ScanRunType.RuntimeContainer,
                              Status = ScanRunStatus.Succeeded,
                              TriggerSource = ScanTriggerSource.Manual,
                              DockerInstance = dockerInstance,
                              StartedAtUtc = ScanStartedAtUtc,
                          };

            dbContext.ScanRuns.Add(scanRun);

            foreach (var seed in seeds)
            {
                await AddAsync(dbContext, scanRun, seed, cancellationToken).ConfigureAwait(false);
            }

            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Read the stored pins
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Pins as container identifier and tag, ordered by container identifier</returns>
    public async Task<List<string>> ReadPinsAsync(CancellationToken cancellationToken)
    {
        var dbContext = CreateDbContext();

        await using (dbContext.ConfigureAwait(false))
        {
            var pins = await dbContext.RuntimeContainerTagSelections.ToListAsync(cancellationToken).ConfigureAwait(false);

            return [.. pins.Select(pin => $"{pin.ContainerId}={pin.Tag}").Order(StringComparer.Ordinal)];
        }
    }

    /// <summary>
    /// Add one container
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="scanRun">Scan run</param>
    /// <param name="seed">Container</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task</returns>
    private async Task AddAsync(DockerUpdateGuardDbContext dbContext, ScanRun scanRun, PinViewSeed seed, CancellationToken cancellationToken)
    {
        var catalog = new ImageCatalogRepository(dbContext);
        var current = await catalog.GetOrCreateImageVersionAsync("docker.io",
                                                                 "library/postgres",
                                                                 "16.4",
                                                                 seed.RunningDigest,
                                                                 new DateTimeOffset(2029, 12, 10, 12, 00, 00, TimeSpan.Zero),
                                                                 cancellationToken: cancellationToken)
                                   .ConfigureAwait(false);
        var target = await catalog.GetOrCreateImageVersionAsync("docker.io", "library/postgres", "16.3", seed.TargetDigest, cancellationToken: cancellationToken)
                                  .ConfigureAwait(false);
        var snapshot = new ContainerSnapshot
                       {
                           DockerInstanceId = DockerInstanceId,
                           ImageVersionId = current.Id,
                           ScanRun = scanRun,
                           ContainerId = seed.ContainerId,
                           Name = seed.ContainerId,
                           Status = ContainerRuntimeStatus.Running,
                           IsRunning = true,
                           UpdateAssessmentStatus = seed.Status,
                           UpdateAssessmentMessage = seed.Message,
                           AvailableUpdateVersionTag = seed.AvailableVersion,
                           RecordedAtUtc = ScanStartedAtUtc.AddMinutes(1),
                       };

        dbContext.ContainerSnapshots.Add(snapshot);

        if (seed.HasFinding)
        {
            dbContext.UpdateFindings.Add(CreateFinding(scanRun, snapshot, current, target, seed.TargetDigest));
        }

        if (seed.PinTag is not null)
        {
            var repository = await catalog.GetOrCreateRegistryRepositoryAsync("docker.io", seed.PinRepository, cancellationToken)
                                          .ConfigureAwait(false);

            dbContext.RuntimeContainerTagSelections.Add(new RuntimeContainerTagSelection
                                                        {
                                                            DockerInstanceId = DockerInstanceId,
                                                            RegistryRepositoryId = repository.Id,
                                                            ContainerId = seed.ContainerId,
                                                            Tag = seed.PinTag,
                                                            Digest = seed.PinDigest,
                                                            SelectedAtUtc = ScanStartedAtUtc + seed.PinnedAfterScanStart,
                                                        });
        }
    }

    #endregion // Methods
}