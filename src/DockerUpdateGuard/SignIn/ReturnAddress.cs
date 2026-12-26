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
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Methods
}