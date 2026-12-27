using System.Globalization;

using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="UnixFileOwner"/>
/// </summary>
[TestClass]
public class UnixFileOwnerTests
{
    #region Properties

    /// <summary>
    /// Test context providing information about and functionality for the current test run
    /// </summary>
    public TestContext TestContext { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Verify the owner of an own directory and of the process's own directory in /proc is the user of the process
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [OSCondition(OperatingSystems.Linux)]
    public async Task UnixFileOwnerGetDirectoryOwnerReturnsUserOfProcessAsync()
    {
        using (var scope = new TemporaryDirectoryScope())
        {
            var idResult = await new ProcessRunner().RunAsync("id",
                                                              ["-u"],
                                                              new Dictionary<string, string>(),
                                                              TimeSpan.FromSeconds(30),
                                                              TestContext.CancellationToken)
                                                    .ConfigureAwait(false);
            var expectedUserId = int.Parse(idResult.StandardOutput.Trim(), CultureInfo.InvariantCulture);

            var directoryOwner = UnixFileOwner.GetDirectoryOwner(scope.CreateDirectory("own"));
            var processOwner = UnixFileOwner.GetDirectoryOwner("/proc/self/task");

            Assert.AreEqual(expectedUserId, directoryOwner, "A directory the process created must belong to the user of the process");
            Assert.AreEqual(expectedUserId, processOwner, "The process's directory in /proc must give the user of the process");
        }
    }

    /// <summary>
    /// Verify a symbolic link to an own directory has no directory owner
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    [OSCondition(OperatingSystems.Linux)]
    public void UnixFileOwnerGetDirectoryOwnerForLinkReturnsNull()
    {
        using (var scope = new TemporaryDirectoryScope())
        {
            var link = Path.Combine(scope.FullPath, "link");

            Directory.CreateSymbolicLink(link, scope.CreateDirectory("target"));

            var owner = UnixFileOwner.GetDirectoryOwner(link);

            Assert.IsNull(owner, "A link must not be followed, so it is no directory with an owner");
        }
    }

    /// <summary>
    /// Verify a path that does not exist has no owner and raises no exception
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    [OSCondition(OperatingSystems.Linux)]
    public void UnixFileOwnerGetDirectoryOwnerForMissingPathReturnsNull()
    {
        using (var scope = new TemporaryDirectoryScope())
        {
            var owner = UnixFileOwner.GetDirectoryOwner(Path.Combine(scope.FullPath, "missing"));

            Assert.IsNull(owner, "An owner that cannot be read must be reported as unknown");
        }
    }

    /// <summary>
    /// Verify a large file has no directory owner and its content is not read into memory
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    [OSCondition(OperatingSystems.Linux)]
    public void UnixFileOwnerGetDirectoryOwnerForLargeFileReturnsNullWithoutReadingIt()
    {
        using (var scope = new TemporaryDirectoryScope())
        {
            var file = Path.Combine(scope.FullPath, "large");

            using (var stream = File.Create(file))
            {
                stream.SetLength(64L * 1024 * 1024);
            }

            var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            var owner = UnixFileOwner.GetDirectoryOwner(file);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

            Assert.IsNull(owner, "A file is no directory with an owner");
            Assert.IsLessThan(1024L * 1024, allocated, "The content of a file another user can put there must not be read into memory");
        }
    }

    #endregion // Methods
}