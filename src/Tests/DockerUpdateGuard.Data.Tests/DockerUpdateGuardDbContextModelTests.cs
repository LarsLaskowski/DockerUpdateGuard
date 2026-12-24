using DockerUpdateGuard.Data.Design;

using Microsoft.EntityFrameworkCore;

namespace DockerUpdateGuard.Data.Tests;

/// <summary>
/// Tests for the model of <see cref="DockerUpdateGuardDbContext"/>
/// </summary>
[TestClass]
public class DockerUpdateGuardDbContextModelTests
{
    #region Methods

    /// <summary>
    /// Verify the model matches the snapshot of the latest migration
    /// </summary>
    [TestMethod]
    [TestCategory("AC17")]
    public void DockerUpdateGuardDbContextModelHasNoPendingChanges()
    {
        var factory = new DockerUpdateGuardDbContextFactory();

        using (var dbContext = factory.CreateDbContext([]))
        {
            Assert.IsFalse(dbContext.Database.HasPendingModelChanges(), "An existing selection is read as a pin without a migration");
        }
    }

    #endregion // Methods
}