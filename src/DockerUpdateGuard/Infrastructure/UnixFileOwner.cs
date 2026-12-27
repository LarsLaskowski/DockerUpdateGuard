namespace DockerUpdateGuard.Infrastructure;

/// <summary>
/// Reads the owner of a directory on Unix
/// </summary>
internal static class UnixFileOwner
{
    #region Static methods

    /// <summary>
    /// Get the user id that owns a real directory, without following a symbolic link
    /// </summary>
    /// <param name="path">Full path of the directory</param>
    /// <returns>User id of the owner, or null when the path is no real directory or its owner cannot be read</returns>
    public static int? GetDirectoryOwner(string path)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Static methods
}