using DockerUpdateGuard.Data;

using Microsoft.EntityFrameworkCore;

namespace DockerUpdateGuard.Tests.Data;

/// <summary>
/// Database context that records the entity types whose sets the code under test asks for
/// </summary>
internal sealed class SetRecordingDbContext : DockerUpdateGuardDbContext
{
    #region Fields

    /// <summary>
    /// Entity types whose sets were requested since the last reset
    /// </summary>
    private readonly HashSet<Type> _requestedEntityTypes = [];

    /// <summary>
    /// Guard of the recorded entity types
    /// </summary>
    private readonly Lock _lock = new();

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="options">Context options</param>
    public SetRecordingDbContext(DbContextOptions<DockerUpdateGuardDbContext> options)
        : base(options)
    {
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Entity types whose sets were requested since the last reset
    /// </summary>
    public IReadOnlyCollection<Type> RequestedEntityTypes
    {
        get
        {
            lock (_lock)
            {
                return [.. _requestedEntityTypes];
            }
        }
    }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Forget the entity types requested so far, for example after seeding the data
    /// </summary>
    public void ResetRequestedEntityTypes()
    {
        lock (_lock)
        {
            _requestedEntityTypes.Clear();
        }
    }

    #endregion // Methods

    #region DbContext

    /// <inheritdoc/>
    public override DbSet<TEntity> Set<TEntity>()
        where TEntity : class
    {
        lock (_lock)
        {
            _requestedEntityTypes.Add(typeof(TEntity));
        }

        return base.Set<TEntity>();
    }

    #endregion // DbContext
}