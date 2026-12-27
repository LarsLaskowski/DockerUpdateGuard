using DockerUpdateGuard.Infrastructure;

namespace DockerUpdateGuard.Vulnerabilities;

/// <summary>
/// Removes the temporary directories that earlier Trivy scans left behind
/// </summary>
internal static class TrivyScanDirectoryCleanup
{
    #region Constants

    /// <summary>
    /// Number of characters .NET appends to the prefix of a temporary directory
    /// </summary>
    private const int NameSuffixLength = 6;

    /// <summary>
    /// Error code of Linux for a file lock that another open file holds
    /// </summary>
    private const int LockHeldErrorCode = 11;

    /// <summary>
    /// Directory that belongs to the user of the application's process
    /// </summary>
    private const string OwnProcessDirectory = "/proc/self/task";

    #endregion // Constants

    #region Static methods

    /// <summary>
    /// Remove the leftover scan directories of the application's own user that no running scan holds
    /// </summary>
    /// <param name="temporaryDirectory">Temporary directory to search</param>
    /// <param name="logger">Logger</param>
    public static void RemoveLeftovers(string temporaryDirectory, ILogger logger)
    {
        if (OperatingSystem.IsLinux() == false)
        {
            return;
        }

        try
        {
            var directories = Directory.EnumerateDirectories(temporaryDirectory, $"{TrivyScanDirectory.DirectoryPrefix}*")
                                       .Where(directory => IsScanDirectoryName(Path.GetFileName(directory)))
                                       .ToArray();

            if (directories.Length == 0)
            {
                return;
            }

            var userId = UnixFileOwner.GetDirectoryOwner(OwnProcessDirectory)
                             ?? throw new InvalidOperationException("The user of the application could not be determined");
            var removedCount = directories.Count(directory => TryRemove(directory, userId, logger));

            if (removedCount > 0)
            {
                logger.LeftoverScanDirectoriesRemoved(removedCount);
            }
        }
        catch (Exception ex)
        {
            // The clean-up must never stop the startup
            logger.LeftoverScanDirectoriesNotSearched(temporaryDirectory, ex);
        }
    }

    /// <summary>
    /// Remove one scan directory when it belongs to the user, is not empty and no running scan holds it
    /// </summary>
    /// <param name="directory">Full path of the scan directory</param>
    /// <param name="userId">User id the directory has to belong to</param>
    /// <param name="logger">Logger</param>
    /// <returns>True when the directory was removed, otherwise false</returns>
    public static bool TryRemove(string directory, int userId, ILogger logger)
    {
        // Nothing is logged before the owner is confirmed, so the name of another user's directory stays out of the log
        if (UnixFileOwner.GetDirectoryOwner(directory) != userId)
        {
            return false;
        }

        try
        {
            // A scan creates its lock file first, so an empty directory can belong to one that has not done so yet
            if (Directory.EnumerateFileSystemEntries(directory).Any() == false)
            {
                return false;
            }

            if (TryLock(directory, out var lockFile) == false)
            {
                logger.ScanDirectoryInUse(directory);

                return false;
            }

            using (lockFile)
            {
                Directory.Delete(directory, true);
            }

            return true;
        }
        catch (DirectoryNotFoundException) when (Directory.Exists(directory) == false)
        {
            return false;
        }
        catch (Exception ex)
        {
            logger.TrivyScanDirectoryNotRemoved(directory, ex);

            return false;
        }
    }

    /// <summary>
    /// Determine whether a directory name has exactly the form of a scan directory
    /// </summary>
    /// <param name="name">Name of the directory, starting with the prefix of the scan directories</param>
    /// <returns>True when the prefix is followed by exactly six ASCII letters or digits</returns>
    private static bool IsScanDirectoryName(string name)
    {
        return name.Length == TrivyScanDirectory.DirectoryPrefix.Length + NameSuffixLength
               && name.Skip(TrivyScanDirectory.DirectoryPrefix.Length).All(char.IsAsciiLetterOrDigit);
    }

    /// <summary>
    /// Lock the lock file of a leftover directory
    /// </summary>
    /// <param name="directory">Full path of the scan directory</param>
    /// <param name="lockFile">Open lock file, or null when the directory has none or a running scan holds it</param>
    /// <returns>False when a running scan holds the lock, otherwise true</returns>
    private static bool TryLock(string directory, out FileStream? lockFile)
    {
        lockFile = null;

        try
        {
            lockFile = new FileStream(Path.Combine(directory, TrivyScanDirectory.LockFileName), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        catch (FileNotFoundException)
        {
            // A removal that failed halfway can have deleted the lock file already
        }
        catch (IOException ex) when (ex.HResult == LockHeldErrorCode)
        {
            return false;
        }

        return true;
    }

    #endregion // Static methods
}