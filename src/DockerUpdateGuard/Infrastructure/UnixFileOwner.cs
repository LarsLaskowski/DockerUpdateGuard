using System.Formats.Tar;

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
        try
        {
            // The fixed size keeps a regular file that took the directory's place from being copied into memory: the write
            // then throws and the owner counts as unknown
            using (var stream = new MemoryStream(new byte[16384]))
            {
                // .NET exposes no owner of a path, but a tar entry records it and describes a link instead of its target
                using (var writer = new TarWriter(stream, TarEntryFormat.Pax, true))
                {
                    writer.WriteEntry(path, "entry");
                }

                stream.Position = 0;

                using (var reader = new TarReader(stream))
                {
                    return reader.GetNextEntry() is PosixTarEntry { EntryType: TarEntryType.Directory } entry ? entry.Uid : null;
                }
            }
        }
        catch (Exception)
        {
            // Another user can own the path and chooses its name and times, so every failure means the owner is unknown
            return null;
        }
    }

    #endregion // Static methods
}