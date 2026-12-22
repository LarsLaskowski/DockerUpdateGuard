using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Layout;

/// <summary>
/// Notice shown when the circuit ends on an unhandled error
/// </summary>
public partial class CircuitErrorNotice : ComponentBase
{
    #region Constants

    /// <summary>
    /// Text of the notice before the link
    /// </summary>
    private const string NoticeText = "An unexpected error has ended the connection to the server. Controls on this page may no longer react until it is reloaded.";

    /// <summary>
    /// Text of the link
    /// </summary>
    private const string LinkText = "Reload page";

    #endregion // Constants
}