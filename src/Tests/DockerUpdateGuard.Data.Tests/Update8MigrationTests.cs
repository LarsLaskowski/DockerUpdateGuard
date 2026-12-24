using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Data.Migrations;
using DockerUpdateGuard.Data.Repositories;
using DockerUpdateGuard.Data.Tests.Data;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace DockerUpdateGuard.Data.Tests;

/// <summary>
/// Tests for <see cref="Update8"/>
/// </summary>
[TestClass]
public class Update8MigrationTests
{
    #region Const fields

    /// <summary>
    /// Provider the migration operations are built for
    /// </summary>
    private const string ActiveProvider = "Npgsql.EntityFrameworkCore.PostgreSQL";

    #endregion // Const fields

    #region Properties

    /// <summary>
    /// Context for the tests
    /// </summary>
    public TestContext TestContext { get; set; }

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Create the migration under test with the active provider applied
    /// </summary>
    /// <returns>Migration under test</returns>
    private static Update8 CreateMigration()
    {
        return new Update8
               {
                   ActiveProvider = ActiveProvider,
               };
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify the migration adds the reason column defaulting to none and the nullable change time
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void Update8UpAddsStateColumns()
    {
        var columns = CreateMigration().UpOperations
                                       .OfType<AddColumnOperation>()
                                       .Where(operation => operation.Table == "ObservedImages")
                                       .ToDictionary(operation => operation.Name, StringComparer.Ordinal);

        Assert.HasCount(2, columns, "The migration must add the two state columns");
        Assert.AreEqual("integer", columns["StateReason"].ColumnType, "The reason must be stored as an integer enum value");
        Assert.IsFalse(columns["StateReason"].IsNullable, "The reason must be non-nullable");
        Assert.AreEqual(0, columns["StateReason"].DefaultValue, "Existing rows must default to none");
        Assert.AreEqual("timestamp with time zone", columns["StateChangedAtUtc"].ColumnType, "The change time must be a timestamp with time zone");
        Assert.IsTrue(columns["StateChangedAtUtc"].IsNullable, "The change time must be nullable for existing rows");
    }

    /// <summary>
    /// Verify the migration's statement gives rows that are not enabled a reason by their source and leaves enabled rows alone
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task Update8UpMapsExistingRowsToReasons()
    {
        var statement = CreateMigration().UpOperations
                                         .OfType<SqlOperation>()
                                         .Single()
                                         .Sql;

        using (var database = new SqliteTestDatabase())
        {
            var dbContext = database.CreateDbContext();

            await using (dbContext.ConfigureAwait(false))
            {
                var imageVersion = await new ImageCatalogRepository(dbContext).GetOrCreateImageVersionAsync("docker.io", "company/api", "1.0.0", null, cancellationToken: TestContext.CancellationToken)
                                                                              .ConfigureAwait(false);
                (string Name, RegistrationSource Source, bool IsEnabled)[] rows = [
                                                                                      ("discovered-on", RegistrationSource.Discovery, true),
                                                                                      ("discovered-off", RegistrationSource.Discovery, false),
                                                                                      ("manual-on", RegistrationSource.Manual, true),
                                                                                      ("manual-off", RegistrationSource.Manual, false),
                                                                                  ];

                dbContext.ObservedImages.AddRange(rows.Select(row => new ObservedImage
                                                                     {
                                                                         Name = row.Name,
                                                                         Source = row.Source,
                                                                         IsEnabled = row.IsEnabled,
                                                                         CurrentImageVersionId = imageVersion.Id,
                                                                     }));
                await dbContext.SaveChangesAsync(TestContext.CancellationToken).ConfigureAwait(false);

                await dbContext.Database.ExecuteSqlRawAsync(statement, TestContext.CancellationToken).ConfigureAwait(false);

                var reasons = await dbContext.ObservedImages.AsNoTracking()
                                                            .OrderBy(entity => entity.Name)
                                                            .Select(entity => $"{entity.Name}:{entity.StateReason}")
                                                            .ToListAsync(TestContext.CancellationToken)
                                                            .ConfigureAwait(false);

                Assert.AreSequenceEqual(["discovered-off:MissingFromAccount", "discovered-on:None", "manual-off:DisabledByUser", "manual-on:None"],
                                        reasons,
                                        "Every existing row must get the reason of its source and enabled flag");
            }
        }
    }

    /// <summary>
    /// Verify the migration reverts the columns it adds
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    public void Update8DownRemovesTheAddedColumns()
    {
        var operations = CreateMigration().DownOperations;
        var droppedColumns = operations.OfType<DropColumnOperation>()
                                       .Select(operation => $"{operation.Table}.{operation.Name}")
                                       .OrderBy(name => name, StringComparer.Ordinal)
                                       .ToList();

        Assert.HasCount(2, operations, "The rollback must only drop the two added columns");
        Assert.AreSequenceEqual(["ObservedImages.StateChangedAtUtc", "ObservedImages.StateReason"],
                                droppedColumns,
                                "The rollback must drop every column added by the migration");
    }

    #endregion // Methods
}