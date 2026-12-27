using DockerUpdateGuard.Data;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DockerUpdateGuard.Tests.Data;

/// <summary>
/// SQLite-backed test database helper
/// </summary>
internal sealed class SqliteTestDatabase : IDisposable
{
    #region Fields

    private readonly SqliteConnection _connection;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    public SqliteTestDatabase()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
    }

    #endregion // Constructors

    #region Methods

    /// <summary>
    /// Create a database context
    /// </summary>
    /// <returns>Configured database context</returns>
    public DockerUpdateGuardDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<DockerUpdateGuardDbContext>().UseSqlite(_connection)
                                                                               .EnableSensitiveDataLogging()
                                                                               .Options;
        var dbContext = new DockerUpdateGuardDbContext(options);

        dbContext.Database.EnsureCreated();

        return dbContext;
    }

    /// <summary>
    /// Create a database context whose commands the given interceptors see
    /// </summary>
    /// <param name="interceptors">Interceptors of the context</param>
    /// <returns>Database context sharing the same database</returns>
    public DockerUpdateGuardDbContext CreateDbContext(params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<DockerUpdateGuardDbContext>().UseSqlite(_connection)
                                                                               .EnableSensitiveDataLogging()
                                                                               .AddInterceptors(interceptors)
                                                                               .Options;
        var dbContext = new DockerUpdateGuardDbContext(options);

        dbContext.Database.EnsureCreated();

        return dbContext;
    }

    /// <summary>
    /// Create a database context that can order by timestamps; every context of the database must then be of this kind
    /// </summary>
    /// <param name="interceptors">Interceptors that see the commands of the context</param>
    /// <returns>Database context sharing the same database</returns>
    public SortableTimestampDbContext CreateSortableTimestampDbContext(params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<DockerUpdateGuardDbContext>().UseSqlite(_connection)
                                                                               .EnableSensitiveDataLogging()
                                                                               .AddInterceptors(interceptors)
                                                                               .Options;
        var dbContext = new SortableTimestampDbContext(options);

        dbContext.Database.EnsureCreated();

        return dbContext;
    }

    /// <summary>
    /// Create a database context that can be forced to fail when persisting changes
    /// </summary>
    /// <returns>Fault-injecting database context sharing the same database</returns>
    public SaveChangesFailingDbContext CreateSaveChangesFailingDbContext()
    {
        var options = new DbContextOptionsBuilder<DockerUpdateGuardDbContext>().UseSqlite(_connection)
                                                                               .EnableSensitiveDataLogging()
                                                                               .Options;
        var dbContext = new SaveChangesFailingDbContext(options);

        dbContext.Database.EnsureCreated();

        return dbContext;
    }

    /// <summary>
    /// Create a database context that holds the first persistence of an added vulnerability finding until released
    /// </summary>
    /// <returns>Gated database context sharing the same database</returns>
    public GatedSaveChangesDbContext CreateGatedSaveChangesDbContext()
    {
        var options = new DbContextOptionsBuilder<DockerUpdateGuardDbContext>().UseSqlite(_connection)
                                                                               .EnableSensitiveDataLogging()
                                                                               .Options;
        var dbContext = new GatedSaveChangesDbContext(options);

        dbContext.Database.EnsureCreated();

        return dbContext;
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _connection.Dispose();
    }

    #endregion // IDisposable
}