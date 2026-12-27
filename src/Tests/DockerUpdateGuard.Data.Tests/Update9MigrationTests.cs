using DockerUpdateGuard.Data.Migrations;

using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace DockerUpdateGuard.Data.Tests;

/// <summary>
/// Tests for <see cref="Update9"/>
/// </summary>
[TestClass]
public class Update9MigrationTests
{
    #region Static methods

    /// <summary>
    /// Create the migration under test for PostgreSQL
    /// </summary>
    /// <returns>Migration under test</returns>
    private static Update9 CreateMigration()
    {
        return new Update9
               {
                   ActiveProvider = "Npgsql.EntityFrameworkCore.PostgreSQL",
               };
    }

    /// <summary>
    /// Describe the columns of a created table
    /// </summary>
    /// <param name="table">Operation that creates the table</param>
    /// <returns>Name, type and nullability of each column</returns>
    private static IEnumerable<string> DescribeColumns(CreateTableOperation table)
    {
        return table.Columns.Select(column => $"{column.Name}: {column.ColumnType}{(column.IsNullable ? " null" : string.Empty)}");
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify the migration only adds the tables of the sessions and of the keys that protect them
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void Update9UpCreatesSessionAndKeyTables()
    {
        var operations = CreateMigration().UpOperations;
        var tables = operations.OfType<CreateTableOperation>()
                               .ToDictionary(operation => operation.Name, StringComparer.Ordinal);
        var index = operations.OfType<CreateIndexOperation>()
                              .Single();

        Assert.HasCount(3, operations, "The migration must only add two tables and one index, so existing data stays untouched");
        Assert.AreSequenceEqual(["Key: character varying(64)", "ProtectedTicket: bytea", "ExpiresAtUtc: timestamp with time zone"],
                                DescribeColumns(tables["SignInSessions"]),
                                "A stored session must have its key, its protected ticket and its expiry");
        Assert.AreSequenceEqual(["Key"], tables["SignInSessions"].PrimaryKey?.Columns, "A session must be found by its key, which must be unique");
        Assert.AreSequenceEqual(["Id: integer", "FriendlyName: text null", "Xml: text null"],
                                DescribeColumns(tables["DataProtectionKeys"]),
                                "The key table must have the columns the platform's key store reads and writes");
        Assert.AreSequenceEqual(["Id"], tables["DataProtectionKeys"].PrimaryKey?.Columns, "A stored key must be identified by its id");
        Assert.AreEqual("SignInSessions", index.Table, "The index must be on the sessions");
        Assert.AreSequenceEqual(["ExpiresAtUtc"], index.Columns, "The cleanup of expired sessions must find them by an index");
    }

    /// <summary>
    /// Verify the rollback drops both tables and nothing else
    /// </summary>
    [TestMethod]
    [TestCategory("AC6")]
    public void Update9DownDropsSessionAndKeyTables()
    {
        var operations = CreateMigration().DownOperations;
        var droppedTables = operations.OfType<DropTableOperation>()
                                      .Select(operation => operation.Name);

        Assert.HasCount(2, operations, "The rollback must only drop the two added tables");
        Assert.AreSequenceEqual(["DataProtectionKeys", "SignInSessions"],
                                droppedTables,
                                SequenceOrder.InAnyOrder,
                                "The rollback must drop every table added by the migration");
    }

    #endregion // Methods
}