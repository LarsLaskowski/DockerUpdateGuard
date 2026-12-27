using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.Vulnerabilities;

using Microsoft.Extensions.Logging;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="TrivyScanDirectoryCleanup"/>
/// </summary>
[TestClass]
public class TrivyScanDirectoryCleanupTests
{
    #region Constants

    /// <summary>
    /// Name of a directory a scan left behind
    /// </summary>
    private const string LeftoverName = "dockerupdateguard-trivy-abc123";

    /// <summary>
    /// Name of the lock file of a scan
    /// </summary>
    private const string LockFileName = "in-use.lock";

    /// <summary>
    /// The lock file is a directory, so it cannot be opened
    /// </summary>
    private const string LockIsDirectoryObstacle = "lockIsDirectory";

    /// <summary>
    /// The lock file is a link to itself, so opening it fails with another error than a held lock
    /// </summary>
    private const string LockIsLinkToItselfObstacle = "lockIsLinkToItself";

    /// <summary>
    /// A subdirectory has a name that is no valid UTF-8, so .NET cannot remove it
    /// </summary>
    private const string UndecodableNameObstacle = "undecodableName";

    #endregion // Constants

    #region Static methods

    /// <summary>
    /// Get the user id of the test process
    /// </summary>
    /// <param name="scope">Temporary directory, created by the process</param>
    /// <returns>User id</returns>
    private static int GetOwnUserId(TemporaryDirectoryScope scope)
    {
        return UnixFileOwner.GetDirectoryOwner(scope.FullPath) ?? throw new InvalidOperationException("The owner of the test's own directory must be readable");
    }

    /// <summary>
    /// Bring a leftover into a state in which it cannot be removed, also by root
    /// </summary>
    /// <param name="directory">Leftover</param>
    /// <param name="obstacle">What keeps the directory from being removed</param>
    private static void BlockRemoval(string directory, string obstacle)
    {
        var lockFile = Path.Combine(directory, LockFileName);

        switch (obstacle)
        {
            case LockIsDirectoryObstacle:
                {
                    Directory.CreateDirectory(lockFile);
                }
                break;

            case LockIsLinkToItselfObstacle:
                {
                    File.CreateSymbolicLink(lockFile, lockFile);
                }
                break;

            case UndecodableNameObstacle:
                {
                    TemporaryDirectoryScope.RunShell("""mkdir -- "$1/$(printf 'sub\377')" """, directory);
                }
                break;

            default:
                {
                    throw new ArgumentOutOfRangeException(nameof(obstacle), obstacle, "Unknown obstacle");
                }
        }
    }

    /// <summary>
    /// Assert that the number of removed directories is the only log entry
    /// </summary>
    /// <param name="logger">Logger of the clean-up</param>
    /// <param name="expectedCount">Expected number of removed directories</param>
    private static void AssertOnlyRemovedCountLogged(TestLogger<TrivyScanDirectory> logger, int expectedCount)
    {
        var entry = Assert.ContainsSingle(logger.Entries, "The number of removed directories must be the only entry");

        Assert.AreEqual(3429, entry.EventId.Id, "The removed directories must be logged with their own event");
        Assert.AreEqual(LogLevel.Information, entry.LogLevel, "Removed directories are no failure");
        Assert.AreEqual($"Removed {expectedCount} leftover temporary directories of Trivy scans",
                        entry.Message,
                        "The entry must carry the number of removed directories");
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify leftovers with and without a lock file are removed and counted, and directories with another name stay
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    [OSCondition(OperatingSystems.Linux)]
    public void TrivyScanDirectoryCleanupRemoveLeftoversRemovesLeftoversAndLogsCount()
    {
        using (var scope = new TemporaryDirectoryScope())
        {
            var lockedBefore = scope.CreateDirectory("dockerupdateguard-trivy-2exLjR");
            var withoutLock = scope.CreateDirectoryWithFile("dockerupdateguard-trivy-aB3dE9");
            string[] otherDirectories = [
                                            scope.CreateDirectoryWithFile("dockerupdateguard-trivy-cache"),
                                            scope.CreateDirectoryWithFile("dockerupdateguard-trivy-abcdefg"),
                                            scope.CreateDirectoryWithFile("dockerupdateguard-trivy-abc-ef"),
                                            scope.CreateDirectoryWithFile($"dockerupdateguard-trivy-abcde{char.ConvertFromUtf32(0xE9)}"),
                                            scope.CreateDirectoryWithFile("dockerupdateguard-trivy-abcdef\n"),
                                        ];
            var logger = new TestLogger<TrivyScanDirectory>();

            File.WriteAllText(Path.Combine(lockedBefore, LockFileName), string.Empty);
            Directory.CreateDirectory(Path.Combine(lockedBefore, "docker"));
            File.WriteAllText(Path.Combine(lockedBefore, "docker", "config.json"), "{}");

            TrivyScanDirectoryCleanup.RemoveLeftovers(scope.FullPath, logger);

            Assert.IsFalse(Directory.Exists(lockedBefore), "A leftover whose lock is free must be removed with its registry credentials");
            Assert.IsFalse(Directory.Exists(withoutLock), "A leftover without a lock file must be removed");
            Assert.AreSequenceEqual(otherDirectories.Order(StringComparer.Ordinal),
                                    Directory.GetDirectories(scope.FullPath).Order(StringComparer.Ordinal),
                                    "A directory whose name is not the prefix plus exactly six ASCII letters or digits must stay");
            AssertOnlyRemovedCountLogged(logger, 2);
        }
    }

    /// <summary>
    /// Verify a temporary directory without leftovers logs nothing
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    [OSCondition(OperatingSystems.Linux)]
    public void TrivyScanDirectoryCleanupRemoveLeftoversWithoutLeftoversLogsNothing()
    {
        using (var scope = new TemporaryDirectoryScope())
        {
            var logger = new TestLogger<TrivyScanDirectory>();

            scope.CreateDirectoryWithFile("other");

            TrivyScanDirectoryCleanup.RemoveLeftovers(scope.FullPath, logger);

            Assert.IsEmpty(logger.Entries, "A start without leftovers must not log a count");
        }
    }

    /// <summary>
    /// Verify the directory of a scan that still runs is kept with its contents and logged
    /// </summary>
    [TestMethod]
    [TestCategory("AC2")]
    [OSCondition(OperatingSystems.Linux)]
    public void TrivyScanDirectoryCleanupRemoveLeftoversKeepsDirectoryOfRunningScan()
    {
        using (var scope = new TemporaryDirectoryScope())
        {
            var logger = new TestLogger<TrivyScanDirectory>();

            using (var scanDirectory = TrivyScanDirectory.Create(logger))
            {
                var credential = new TrivyRegistryCredentialOptions
                                 {
                                     Registry = "registry.example.com",
                                     Username = "svc-scan",
                                     Password = "pull-only-token",
                                 };
                var configurationDirectory = scanDirectory.WriteDockerConfiguration("registry.example.com", credential);

                TrivyScanDirectoryCleanup.RemoveLeftovers(scope.FullPath, logger);

                Assert.IsTrue(File.Exists(Path.Combine(configurationDirectory, "config.json")), "The credentials of a running scan must stay");
                Assert.IsTrue(File.Exists(Path.Combine(scanDirectory.FullPath, LockFileName)), "The lock file of a running scan must stay");

                var entry = Assert.ContainsSingle(logger.Entries, "Only the kept directory must be logged");

                Assert.AreEqual(3438, entry.EventId.Id, "A directory in use must be logged with its own event");
                Assert.AreEqual(LogLevel.Information, entry.LogLevel, "A directory in use is no failure");
                Assert.AreEqual($"The temporary directory {scanDirectory.FullPath} of a Trivy scan is kept because the scan is still running",
                                entry.Message,
                                "The entry must name the directory and why it is kept");
            }
        }
    }

    /// <summary>
    /// Verify an empty directory is kept and not logged
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    [OSCondition(OperatingSystems.Linux)]
    public void TrivyScanDirectoryCleanupRemoveLeftoversKeepsEmptyDirectory()
    {
        using (var scope = new TemporaryDirectoryScope())
        {
            var directory = scope.CreateDirectory(LeftoverName);
            var logger = new TestLogger<TrivyScanDirectory>();

            TrivyScanDirectoryCleanup.RemoveLeftovers(scope.FullPath, logger);

            Assert.IsTrue(Directory.Exists(directory), "An empty directory can belong to a scan that has not created its lock file yet");
            Assert.IsEmpty(logger.Entries, "An empty directory must not be logged");
        }
    }

    /// <summary>
    /// Verify a leftover that cannot be removed is logged and does not keep another one
    /// </summary>
    /// <param name="obstacle">What keeps the directory from being removed</param>
    [TestMethod]
    [TestCategory("AC4")]
    [OSCondition(OperatingSystems.Linux)]
    [DataRow(LockIsDirectoryObstacle)]
    [DataRow(LockIsLinkToItselfObstacle)]
    [DataRow(UndecodableNameObstacle)]
    public void TrivyScanDirectoryCleanupRemoveLeftoversWhenDirectoryCannotBeRemovedLogsWarningAndContinues(string obstacle)
    {
        using (var scope = new TemporaryDirectoryScope())
        {
            var blocked = scope.CreateDirectoryWithFile("dockerupdateguard-trivy-block1");
            var leftover = scope.CreateDirectoryWithFile(LeftoverName);
            var logger = new TestLogger<TrivyScanDirectory>();

            BlockRemoval(blocked, obstacle);

            TrivyScanDirectoryCleanup.RemoveLeftovers(scope.FullPath, logger);

            Assert.IsTrue(Directory.Exists(blocked), "The test needs a directory that cannot be removed");
            Assert.IsFalse(Directory.Exists(leftover), "The other leftover must still be removed");
            Assert.HasCount(2, logger.Entries, "Only the failure and the removed directory must be logged");

            var warning = Assert.ContainsSingle(entry => entry.EventId.Id == 3427, logger.Entries, "The failed removal must be logged once as warning 3427");
            var removed = Assert.ContainsSingle(entry => entry.EventId.Id == 3429, logger.Entries, "The removal of the other leftover must be logged once");

            Assert.AreEqual(LogLevel.Warning, warning.LogLevel, "A directory that could not be removed must be a warning");
            Assert.AreEqual($"The temporary directory {blocked} of a Trivy scan could not be removed", warning.Message, "The warning must name the directory left behind");
            Assert.IsNotNull(warning.Exception, "The warning must carry the exception");
            Assert.AreEqual("Removed 1 leftover temporary directories of Trivy scans", removed.Message, "Only the removed directory must be counted");
        }
    }

    /// <summary>
    /// Verify a temporary directory that cannot be searched is logged and raises no exception
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    [OSCondition(OperatingSystems.Linux)]
    public void TrivyScanDirectoryCleanupRemoveLeftoversWhenSearchFailsLogsWarning()
    {
        using (var scope = new TemporaryDirectoryScope())
        {
            var missing = Path.Combine(scope.FullPath, "missing");
            var logger = new TestLogger<TrivyScanDirectory>();

            TrivyScanDirectoryCleanup.RemoveLeftovers(missing, logger);

            var entry = Assert.ContainsSingle(logger.Entries, "The failed search must be the only entry");

            Assert.AreEqual(3439, entry.EventId.Id, "A failed search must be logged with its own event");
            Assert.AreEqual(LogLevel.Warning, entry.LogLevel, "A failed search must be a warning");
            Assert.AreEqual($"Leftover temporary directories of Trivy scans in {missing} could not be searched",
                            entry.Message,
                            "The warning must name the directory that was to be searched");
            Assert.IsNotNull(entry.Exception, "The warning must carry the exception");
        }
    }

    /// <summary>
    /// Verify a directory that is gone by the time it is removed is not logged
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    [OSCondition(OperatingSystems.Linux)]
    public void TrivyScanDirectoryCleanupTryRemoveWhenDirectoryIsGoneLogsNothing()
    {
        using (var scope = new TemporaryDirectoryScope())
        {
            var logger = new TestLogger<TrivyScanDirectory>();

            var isRemoved = TrivyScanDirectoryCleanup.TryRemove(Path.Combine(scope.FullPath, LeftoverName), GetOwnUserId(scope), logger);

            Assert.IsFalse(isRemoved, "A directory that is already gone must not be counted");
            Assert.IsEmpty(logger.Entries, "A directory that is already gone is no failure");
        }
    }

    /// <summary>
    /// Verify a symbolic link with the name of a leftover is kept with its target
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    [OSCondition(OperatingSystems.Linux)]
    public void TrivyScanDirectoryCleanupRemoveLeftoversKeepsLinkAndItsTarget()
    {
        using (var scope = new TemporaryDirectoryScope())
        {
            var target = scope.CreateDirectoryWithFile("target");
            var link = Path.Combine(scope.FullPath, "dockerupdateguard-trivy-link01");
            var leftover = scope.CreateDirectoryWithFile(LeftoverName);
            var logger = new TestLogger<TrivyScanDirectory>();

            Directory.CreateSymbolicLink(link, target);

            TrivyScanDirectoryCleanup.RemoveLeftovers(scope.FullPath, logger);

            Assert.AreEqual(target, new DirectoryInfo(link).LinkTarget, "The link must be kept");
            Assert.HasCount(1, Directory.GetFiles(target), "The target of the link must keep its file");
            Assert.IsFalse(Directory.Exists(leftover), "The other leftover must still be removed");
            AssertOnlyRemovedCountLogged(logger, 1);
        }
    }

    /// <summary>
    /// Verify a link inside a leftover is removed without touching its target
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    [OSCondition(OperatingSystems.Linux)]
    public void TrivyScanDirectoryCleanupRemoveLeftoversKeepsTargetOfLinkInsideLeftover()
    {
        using (var scope = new TemporaryDirectoryScope())
        {
            var target = scope.CreateDirectoryWithFile("target");
            var leftover = scope.CreateDirectory(LeftoverName);
            var logger = new TestLogger<TrivyScanDirectory>();

            Directory.CreateSymbolicLink(Path.Combine(leftover, "link"), target);

            TrivyScanDirectoryCleanup.RemoveLeftovers(scope.FullPath, logger);

            Assert.IsFalse(Directory.Exists(leftover), "The leftover must be removed with the link in it");
            Assert.HasCount(1, Directory.GetFiles(target), "The target of the link must keep its file");
            AssertOnlyRemovedCountLogged(logger, 1);
        }
    }

    /// <summary>
    /// Verify a directory of another user is kept and not logged
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    [OSCondition(OperatingSystems.Linux)]
    public void TrivyScanDirectoryCleanupTryRemoveKeepsDirectoryOfOtherUser()
    {
        using (var scope = new TemporaryDirectoryScope())
        {
            var directory = scope.CreateDirectoryWithFile(LeftoverName);
            var logger = new TestLogger<TrivyScanDirectory>();

            var isRemoved = TrivyScanDirectoryCleanup.TryRemove(directory, GetOwnUserId(scope) + 1, logger);

            Assert.IsFalse(isRemoved, "A directory of another user must not be counted");
            Assert.HasCount(1, Directory.GetFiles(directory), "A directory of another user must keep its contents");
            Assert.IsEmpty(logger.Entries, "The name of another user's directory must stay out of the log");
        }
    }

    /// <summary>
    /// Verify a directory whose owner cannot be read is kept, not logged and does not keep another leftover
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    [OSCondition(OperatingSystems.Linux)]
    public void TrivyScanDirectoryCleanupRemoveLeftoversWithUnreadableOwnerLogsNothingAndContinues()
    {
        using (var scope = new TemporaryDirectoryScope())
        {
            TemporaryDirectoryScope.RunShell("""name=$(printf '%s/dockerupdateguard-trivy-\377\n.' "$1") && mkdir -- "${name%.}" && touch -- "${name%.}/file" """, scope.FullPath);

            var unreadable = Directory.GetDirectories(scope.FullPath).Single();
            var leftover = scope.CreateDirectoryWithFile(LeftoverName);
            var logger = new TestLogger<TrivyScanDirectory>();
            var directLogger = new TestLogger<TrivyScanDirectory>();

            TrivyScanDirectoryCleanup.RemoveLeftovers(scope.FullPath, logger);

            var isRemoved = TrivyScanDirectoryCleanup.TryRemove(unreadable, GetOwnUserId(scope), directLogger);

            Assert.IsFalse(Directory.Exists(leftover), "The other leftover must still be removed");
            AssertOnlyRemovedCountLogged(logger, 1);
            Assert.IsFalse(isRemoved, "A directory whose owner is unknown must not be removed");
            Assert.IsEmpty(directLogger.Entries, "The name of a directory whose owner is unknown must stay out of the log");
            Assert.AreSequenceEqual([unreadable], Directory.GetDirectories(scope.FullPath), "A directory whose owner is unknown must be kept");
        }
    }

    #endregion // Methods
}