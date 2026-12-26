using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Layout;

/// <summary>
/// Ends a page that was resumed under another session
/// </summary>
public partial class SessionGuard
{
    #region Properties

    /// <summary>
    /// Raised when the page's session has ended
    /// </summary>
    [Parameter]
    public EventCallback OnEnded { get; set; }

    #endregion // Properties
}