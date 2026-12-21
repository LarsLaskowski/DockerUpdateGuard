using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Layout;

/// <summary>
/// Marks the page once an interactive render has reached it
/// </summary>
public partial class ConnectionReadyMarker : ComponentBase
{
    #region Fields

    /// <summary>
    /// Whether an interactive render has happened
    /// </summary>
    private bool _isInteractive;

    #endregion // Fields

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender)
        {
            _isInteractive = true;

            StateHasChanged();
        }
    }

    #endregion // ComponentBase
}