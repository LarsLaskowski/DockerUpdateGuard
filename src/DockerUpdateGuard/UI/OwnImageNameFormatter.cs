namespace DockerUpdateGuard.UI;

/// <summary>
/// Formats the name of the own image a runtime container links to
/// </summary>
internal static class OwnImageNameFormatter
{
    #region Methods

    /// <summary>
    /// Formats the linked own image name, falling back to a generic text for a blank name
    /// </summary>
    /// <param name="name">Linked observed image name</param>
    /// <returns>Display name</returns>
    public static string Format(string? name)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Methods
}