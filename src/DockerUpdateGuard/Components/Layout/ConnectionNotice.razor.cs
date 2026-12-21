using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Diagnostics;

namespace DockerUpdateGuard.Components.Layout;

/// <summary>
/// Notice shown while the interactive connection to the server has not been established
/// </summary>
public partial class ConnectionNotice : ComponentBase
{
    #region Constants

    /// <summary>
    /// Text of the notice before the link
    /// </summary>
    private const string NoticeText = "Interactive features are unavailable: the connection to the server could not be established. A reverse proxy in front of DockerUpdateGuard must forward WebSocket connections.";

    /// <summary>
    /// Text of the link
    /// </summary>
    private const string LinkText = "Reverse proxy requirements";

    /// <summary>
    /// Reverse proxy section of the hosting document
    /// </summary>
    private const string LinkTarget = "https://github.com/LarsLaskowski/DockerUpdateGuard/blob/main/docs/areas/hosting.md#reverse-proxy";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// HTTP context of the request, available during static rendering
    /// </summary>
    [CascadingParameter]
    public HttpContext? HttpContext { get; set; }

    /// <summary>
    /// Whether the notice is rendered, which it is not on a request re-executed for an error page
    /// </summary>
    private bool IsShown => HttpContext?.Features.Get<IExceptionHandlerFeature>() is null
                            && HttpContext?.Features.Get<IStatusCodeReExecuteFeature>() is null;

    #endregion // Properties
}