namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// What the UserInfo endpoint of an <see cref="OpenIdProviderStub"/> answers
/// </summary>
internal enum UserInfoAnswer
{
    /// <summary>
    /// The claims of the signed-in user
    /// </summary>
    Claims = 0,

    /// <summary>
    /// The metadata names no UserInfo endpoint
    /// </summary>
    NoEndpoint,

    /// <summary>
    /// Status 500
    /// </summary>
    ServerError,

    /// <summary>
    /// The claims of another subject
    /// </summary>
    OtherSubject,

    /// <summary>
    /// A web page instead of claims
    /// </summary>
    WebPage,

    /// <summary>
    /// JSON that is no object
    /// </summary>
    JsonArray,

    /// <summary>
    /// No answer at all
    /// </summary>
    Silent
}