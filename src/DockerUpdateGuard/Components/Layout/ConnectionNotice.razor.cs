using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Layout;

/// <summary>
/// Notice shown while the interactive connection to the server has not been established
/// </summary>
public partial class ConnectionNotice : ComponentBase
{
    #region Properties

    /// <summary>
    /// HTTP context of the request, available during static rendering
    /// </summary>
    [CascadingParameter]
    public HttpContext? HttpContext { get; set; }

    #endregion // Properties
}