using DockerUpdateGuard.Data;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace DockerUpdateGuard.Tests.Data;

/// <summary>
/// Database context that stores timestamps as numbers, so SQLite can order by them as PostgreSQL does
/// </summary>
internal sealed class SortableTimestampDbContext : DockerUpdateGuardDbContext
{
    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="options">Context options</param>
    public SortableTimestampDbContext(DbContextOptions<DockerUpdateGuardDbContext> options)
        : base(options)
    {
    }

    #endregion // Constructors

    #region DbContext

    /// <inheritdoc/>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        configurationBuilder.Properties<DateTimeOffset>()
                            .HaveConversion<DateTimeOffsetToBinaryConverter>();
    }

    #endregion // DbContext
}