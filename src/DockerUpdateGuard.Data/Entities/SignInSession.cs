namespace DockerUpdateGuard.Data.Entities;

/// <summary>
/// Stored session of a signed-in user
/// </summary>
public class SignInSession
{
    #region Properties

    /// <summary>
    /// Random session key, the only value the session cookie carries
    /// </summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>
    /// Protected, serialized authentication ticket
    /// </summary>
    public byte[] ProtectedTicket { get; set; } = [];

    /// <summary>
    /// Time the session expires
    /// </summary>
    public DateTimeOffset ExpiresAtUtc { get; set; }

    #endregion // Properties
}