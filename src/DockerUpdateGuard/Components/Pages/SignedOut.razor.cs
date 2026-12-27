using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace DockerUpdateGuard.Components.Pages;

/// <summary>
/// Page shown after the sign-out
/// </summary>
public partial class SignedOut
{
    #region Properties

    /// <summary>
    /// Authentication state, present only when the sign-in is enabled
    /// </summary>
    [CascadingParameter]
    public Task<AuthenticationState>? AuthenticationState { get; set; }

    /// <summary>
    /// Navigation manager
    /// </summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = null!;

    #endregion // Properties

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        if (AuthenticationState is null)
        {
            NavigationManager.NotFound();
        }
    }

    #endregion // ComponentBase
}