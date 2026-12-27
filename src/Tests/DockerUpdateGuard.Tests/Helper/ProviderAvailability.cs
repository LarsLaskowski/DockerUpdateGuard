namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// How an <see cref="OpenIdProviderStub"/> treats requests of the application
/// </summary>
internal enum ProviderAvailability
{
    /// <summary>
    /// Requests are answered
    /// </summary>
    Up = 0,

    /// <summary>
    /// Connections are refused
    /// </summary>
    Down,

    /// <summary>
    /// Requests get no answer, as when the host drops all packets
    /// </summary>
    Silent
}