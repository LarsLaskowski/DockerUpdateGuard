using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Layout;

/// <summary>
/// Marks the page once an interactive render has reached it
/// </summary>
public partial class ConnectionReadyMarker : ComponentBase
{
    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnAfterRender(bool firstRender)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // ComponentBase
}