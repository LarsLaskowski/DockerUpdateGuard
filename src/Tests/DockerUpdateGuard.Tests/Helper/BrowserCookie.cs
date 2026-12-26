namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Cookie a <see cref="SignInBrowser"/> keeps
/// </summary>
/// <param name="Value">Value</param>
/// <param name="Path">Path the cookie is sent to</param>
/// <param name="ExpiresAtUtc">Time the browser discards the cookie, or null for a cookie of the browser session</param>
internal sealed record BrowserCookie(string Value, string Path, DateTimeOffset? ExpiresAtUtc);