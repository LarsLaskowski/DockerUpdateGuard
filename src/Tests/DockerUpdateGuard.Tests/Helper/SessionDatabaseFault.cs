namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// How the database treats the commands on stored sessions
/// </summary>
internal enum SessionDatabaseFault
{
    /// <summary>
    /// Every command runs
    /// </summary>
    None = 0,

    /// <summary>
    /// Reading a session fails
    /// </summary>
    ReadFails,

    /// <summary>
    /// Reading a session gets no answer until it is cancelled
    /// </summary>
    ReadHangs,

    /// <summary>
    /// Removing a session fails
    /// </summary>
    RemovalFails
}