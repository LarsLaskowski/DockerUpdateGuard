namespace DockerUpdateGuard.Vulnerabilities;

/// <summary>
/// Removes the temporary directories that earlier Trivy scans left behind
/// </summary>
internal static class TrivyScanDirectoryCleanup
{
    #region Static methods

    /// <summary>
    /// Remove the leftover scan directories of the application's own user that no running scan holds
    /// </summary>
    /// <param name="temporaryDirectory">Temporary directory to search</param>
    /// <param name="logger">Logger</param>
    public static void RemoveLeftovers(string temporaryDirectory, ILogger logger)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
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
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Static methods
}