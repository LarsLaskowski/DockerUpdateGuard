namespace DockerUpdateGuard.SignIn;

/// <summary>
/// Address a user returns to after the sign-in
/// </summary>
public static class ReturnAddress
{
    #region Methods

    /// <summary>
    /// Keep an address only when it stays within the application
    /// </summary>
    /// <param name="address">Requested return address</param>
    /// <returns>The address, or the root when it could lead elsewhere</returns>
    public static string Normalize(string? address)
    {
        // Browsers read a backslash as a slash and drop tabs and line breaks, so each of them can turn a path into another site
        if (address is null
            || address.StartsWith('/') == false
            || address is [_, '/' or '\\', ..]
            || address.Any(char.IsControl))
        {
            return "/";
        }

        return address;
    }

    #endregion // Methods
}