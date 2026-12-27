using Microsoft.AspNetCore.Components.Forms;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Anti-forgery token of a page, with a fixed value
/// </summary>
internal sealed class StubAntiforgeryStateProvider : AntiforgeryStateProvider
{
    #region Constants

    /// <summary>
    /// Value of the token
    /// </summary>
    public const string TokenValue = "token-of-the-page";

    #endregion // Constants

    #region AntiforgeryStateProvider

    /// <inheritdoc/>
    public override AntiforgeryRequestToken GetAntiforgeryToken()
    {
        return new AntiforgeryRequestToken(TokenValue, SignInHarness.FormTokenField);
    }

    #endregion // AntiforgeryStateProvider
}