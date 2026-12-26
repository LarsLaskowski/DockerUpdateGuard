using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Layout;

/// <summary>
/// Name of the signed-in user with the sign-out
/// </summary>
public partial class UserMenu
{
    #region Properties

    /// <summary>
    /// Name of the signed-in user
    /// </summary>
    [Parameter]
    public string UserName { get; set; } = string.Empty;

    #endregion // Properties
}