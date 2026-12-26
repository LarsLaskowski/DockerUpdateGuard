using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;

namespace DockerUpdateGuard.Components;

/// <summary>
/// Document of the application
/// </summary>
public partial class App
{
    #region Fields

    /// <summary>
    /// Render mode of the page: interactive, or none without a session, since its connection would be refused
    /// </summary>
    private IComponentRenderMode? _renderMode = RenderMode.InteractiveServer;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Authentication state, present only when the sign-in is enabled
    /// </summary>
    [CascadingParameter]
    public Task<AuthenticationState>? AuthenticationState { get; set; }

    #endregion // Properties

    #region ComponentBase

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        if (AuthenticationState is null)
        {
            return;
        }

        var state = await AuthenticationState.ConfigureAwait(false);

        if (state.User.Identity?.IsAuthenticated != true)
        {
            _renderMode = null;
        }
    }

    #endregion // ComponentBase
}