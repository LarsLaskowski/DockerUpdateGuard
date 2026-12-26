namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Reasons a sign-in fails after the provider was reached
/// </summary>
internal enum CallbackFailure
{
    /// <summary>
    /// The user cancelled at the provider
    /// </summary>
    Denied = 0,

    /// <summary>
    /// The state of the callback was not issued by the application
    /// </summary>
    ForgedState,

    /// <summary>
    /// The callback was used before
    /// </summary>
    Replayed,

    /// <summary>
    /// The provider rejects the client secret
    /// </summary>
    RejectedSecret,

    /// <summary>
    /// The user took too long at the provider
    /// </summary>
    Expired,

    /// <summary>
    /// The application was restarted meanwhile and cannot load the provider's metadata
    /// </summary>
    MetadataUnloadable
}