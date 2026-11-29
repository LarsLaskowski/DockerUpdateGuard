using System.Reflection;

using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.Components.Layout;

/// <summary>
/// Application navigation menu
/// </summary>
public sealed partial class NavMenu : IDisposable
{
    #region Fields

    /// <summary>
    /// Displayed application version
    /// </summary>
    private string _displayVersion = "unknown";

    /// <summary>
    /// Whether the My Images navigation entry should be shown
    /// </summary>
    private bool _showMyImages;

    /// <summary>
    /// Whether the Shared Base Images navigation entry should be shown
    /// </summary>
    private bool _showBaseImages;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Application configuration
    /// </summary>
    [Inject]
    public IConfiguration Configuration { get; set; } = null!;

    /// <summary>
    /// Application options
    /// </summary>
    [Inject]
    public IOptions<DockerUpdateGuardOptions> AppOptions { get; set; } = null!;

    /// <summary>
    /// Application view service
    /// </summary>
    [Inject]
    public IApplicationViewService ViewService { get; set; } = null!;

    /// <summary>
    /// Logger
    /// </summary>
    [Inject]
    public ILogger<NavMenu> Logger { get; set; } = null!;

    /// <summary>
    /// Navigation state to render
    /// </summary>
    [Parameter]
    [EditorRequired]
    public NavigationViewData Navigation { get; set; } = null!;

    /// <summary>
    /// Callback invoked when a navigation entry is selected
    /// </summary>
    [Parameter]
    public EventCallback OnEntrySelected { get; set; }

    /// <summary>
    /// Navigation manager
    /// </summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = null!;

    #endregion // Properties

    #region Static methods

#pragma warning disable S1172 // Skeleton: removed with the implementation
    /// <summary>
    /// Determine whether the navigation entry with the given link target is the active one
    /// </summary>
    /// <param name="href">Link target of the entry, relative to the base address</param>
    /// <param name="relativePath">Current location relative to the base address</param>
    /// <returns>True when the entry is the active one</returns>
    internal static bool IsActive(string href, string relativePath)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }
#pragma warning restore S1172 // Skeleton: removed with the implementation

    /// <summary>
    /// Determine whether Docker Hub account discovery is configured for the given options
    /// </summary>
    /// <param name="dockerHub">Docker Hub options to evaluate</param>
    /// <returns>True when both UserName and Pat are non-empty</returns>
    private static bool IsDockerHubAccountConfigured(DockerHubOptions dockerHub)
    {
        return string.IsNullOrWhiteSpace(dockerHub.UserName) == false
               && string.IsNullOrWhiteSpace(dockerHub.Pat) == false;
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Determine whether Docker Hub account discovery is configured
    /// </summary>
    /// <returns>True when both UserName and Pat are non-empty</returns>
    private bool IsDockerHubAccountConfigured()
    {
        return IsDockerHubAccountConfigured(AppOptions.Value.DockerHub);
    }

    /// <summary>
    /// Load whether the Shared Base Images navigation entry should be shown
    /// </summary>
    /// <returns>Task</returns>
    private async Task LoadBaseImagesEntryAsync()
    {
        var hasBaseImages = await ViewService.HasBaseImagesAsync().ConfigureAwait(false);

        await InvokeAsync(() => _showBaseImages = hasBaseImages).ConfigureAwait(false);
    }

    /// <summary>
    /// Resolve the version to display in the navigation footer
    /// </summary>
    /// <returns>Display version</returns>
    private string ResolveDisplayVersion()
    {
        var configuredVersion = Configuration["DockerUpdateGuard:DisplayVersion"];

        if (string.IsNullOrWhiteSpace(configuredVersion) == false)
        {
            return configuredVersion;
        }

        var environmentVersion = Environment.GetEnvironmentVariable("DockerUpdateGuard__DisplayVersion");

        if (string.IsNullOrWhiteSpace(environmentVersion) == false)
        {
            return environmentVersion;
        }

        var entryAssembly = Assembly.GetEntryAssembly() ?? typeof(NavMenu).Assembly;
        var informationalVersion = entryAssembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        if (string.IsNullOrWhiteSpace(informationalVersion) == false)
        {
            return informationalVersion;
        }

        var fileVersion = entryAssembly.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version;

        if (string.IsNullOrWhiteSpace(fileVersion) == false)
        {
            return fileVersion;
        }

        var assemblyVersion = entryAssembly.GetName().Version;

        if (assemblyVersion is not null)
        {
            return assemblyVersion.ToString(3);
        }

        return "unknown";
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        _displayVersion = ResolveDisplayVersion();
        _showMyImages = IsDockerHubAccountConfigured();
        _ = await PageLoader.LoadAsync(LoadBaseImagesEntryAsync, Logger, "LoadNavigation", "Loading the navigation failed").ConfigureAwait(false);
    }

    #endregion // ComponentBase

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
    }

    #endregion // IDisposable
}