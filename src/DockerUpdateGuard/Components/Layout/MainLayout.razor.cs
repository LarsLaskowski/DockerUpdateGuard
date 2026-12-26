using System.Reflection;
using System.Security.Cryptography;

using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.SignIn;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;

using MudBlazor;
using MudBlazor.Services;

namespace DockerUpdateGuard.Components.Layout;

/// <summary>
/// Main application layout
/// </summary>
public sealed partial class MainLayout : LayoutComponentBase, IAsyncDisposable
{
    #region Constants

    /// <summary>
    /// Element id of the navigation drawer, referenced by the menu button
    /// </summary>
    private const string DrawerId = "app-drawer";

    /// <summary>
    /// Persistent-state key for the prerendered navigation state
    /// </summary>
    private const string NavigationStateKey = "MainLayout.Navigation";

    /// <summary>
    /// Window width in pixels from which the navigation row replaces the drawer
    /// </summary>
    private const int WideLayoutMinWidth = 1360;

    /// <summary>
    /// Window width in pixels from which the row replaces the drawer while it also shows the user
    /// </summary>
    private const int WideLayoutWithUserMinWidth = 1600;

    /// <summary>
    /// Browser-storage key for the persisted dark-mode preference
    /// </summary>
    private const string DarkModeStorageKey = "dug-dark-mode";

    /// <summary>
    /// Contrast text of the dark status colors, the page ground color of the dark theme
    /// </summary>
    private const string DarkContrastText = "#0F1216";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Font stack of text, the same as <c>--dug-font-text</c> in <c>app.css</c>
    /// </summary>
    private static readonly string[] _textFonts = ["Inter", "Segoe UI", "Arial", "Helvetica", "sans-serif"];

    /// <summary>
    /// Font stack of titles and figures, the same as <c>--dug-font-display</c> in <c>app.css</c>
    /// </summary>
    private static readonly string[] _displayFonts = ["Space Grotesk", "Inter", "Segoe UI", "Arial", "sans-serif"];

    /// <summary>
    /// Application theme
    /// </summary>
    private readonly MudTheme _theme = new()
                                       {
                                           LayoutProperties = new LayoutProperties
                                                              {
                                                                  DefaultBorderRadius = "6px",
                                                              },
                                           Shadows = new Shadow
                                                     {
                                                         Elevation = [.. Enumerable.Repeat("none", 26)],
                                                     },
                                           Typography = new Typography
                                                        {
                                                            Default = new DefaultTypography
                                                                      {
                                                                          FontFamily = _textFonts,
                                                                          FontSize = ".875rem",
                                                                          LineHeight = "1.45",
                                                                          FontWeight = "400",
                                                                      },
                                                            Body1 = new Body1Typography
                                                                    {
                                                                        FontFamily = _textFonts,
                                                                        FontSize = ".875rem",
                                                                        LineHeight = "1.45",
                                                                        FontWeight = "400",
                                                                    },
                                                            H1 = new H1Typography
                                                                 {
                                                                     FontFamily = _displayFonts,
                                                                 },
                                                            H2 = new H2Typography
                                                                 {
                                                                     FontFamily = _displayFonts,
                                                                 },
                                                            H3 = new H3Typography
                                                                 {
                                                                     FontFamily = _displayFonts,
                                                                     FontSize = "1.75rem",
                                                                     FontWeight = "600",
                                                                     LetterSpacing = "-0.02em",
                                                                     LineHeight = "1.2",
                                                                 },
                                                            H4 = new H4Typography
                                                                 {
                                                                     FontFamily = _displayFonts,
                                                                     FontSize = "1.25rem",
                                                                     FontWeight = "600",
                                                                     LetterSpacing = "0",
                                                                     LineHeight = "1.3",
                                                                 },
                                                            H5 = new H5Typography
                                                                 {
                                                                     FontSize = ".9375rem",
                                                                     FontWeight = "600",
                                                                     LetterSpacing = "0",
                                                                     LineHeight = "1.4",
                                                                 },
                                                        },
                                           PaletteLight = new PaletteLight
                                                          {
                                                              Primary = "#2563EB",
                                                              Secondary = "#5B6471",
                                                              Info = "#1D4ED8",
                                                              Success = "#067647",
                                                              Warning = "#B54708",
                                                              Error = "#B42318",
                                                              Background = "#F6F7F9",
                                                              Surface = "#FFFFFF",
                                                              AppbarBackground = "#FFFFFF",
                                                              DrawerBackground = "#FFFFFF",
                                                              DrawerText = "#16191D",
                                                              TextPrimary = "#16191D",
                                                              TextSecondary = "#5B6471",
                                                              Divider = "#E3E6EB",
                                                              LinesDefault = "#E3E6EB",
                                                              TableLines = "#EEF0F3",
                                                              LinesInputs = "#C9CED6",
                                                              TableHover = "#FAFBFC",
                                                          },
                                           PaletteDark = new PaletteDark
                                                         {
                                                             Primary = "#7AA7FF",
                                                             Secondary = "#9BA5B3",
                                                             Info = "#9CC0FF",
                                                             Success = "#5FD39A",
                                                             Warning = "#F2A54A",
                                                             Error = "#FF8A80",
                                                             PrimaryContrastText = DarkContrastText,
                                                             SecondaryContrastText = DarkContrastText,
                                                             InfoContrastText = DarkContrastText,
                                                             SuccessContrastText = DarkContrastText,
                                                             WarningContrastText = DarkContrastText,
                                                             ErrorContrastText = DarkContrastText,
                                                             Background = "#0F1216",
                                                             Surface = "#171B21",
                                                             AppbarBackground = "#171B21",
                                                             DrawerBackground = "#171B21",
                                                             DrawerText = "#E7EAEE",
                                                             TextPrimary = "#E7EAEE",
                                                             TextSecondary = "#9BA5B3",
                                                             Divider = "#272D36",
                                                             LinesDefault = "#272D36",
                                                             TableLines = "#20262E",
                                                             LinesInputs = "#3A424E",
                                                             TableHover = "#1B2027",
                                                         },
                                       };

    /// <summary>
    /// Identifier under which the layout observes the browser viewport
    /// </summary>
    private readonly Guid _viewportObserverId = Guid.NewGuid();

    /// <summary>
    /// Navigation state
    /// </summary>
    private NavigationViewData _navigation = new();

    /// <summary>
    /// Whether the navigation state was loaded or restored, so it may be persisted
    /// </summary>
    private bool _navigationLoaded;

    /// <summary>
    /// Subscription that persists the navigation state for the interactive render
    /// </summary>
    private PersistingComponentStateSubscription _persistingSubscription;

    /// <summary>
    /// Whether the layout observes the browser viewport
    /// </summary>
    private bool _viewportSubscribed;

    /// <summary>
    /// Navigation-drawer state, closed when a page loads
    /// </summary>
    private bool _drawerOpen;

    /// <summary>
    /// Whether the menu button takes the keyboard focus after the next render
    /// </summary>
    private bool _focusMenuButton;

    /// <summary>
    /// Whether the first drawer entry takes the keyboard focus after the next render
    /// </summary>
    private bool _focusDrawerEntry;

    /// <summary>
    /// Menu button of the header
    /// </summary>
    private MudIconButton? _menuButton;

    /// <summary>
    /// Navigation list of the drawer
    /// </summary>
    private NavMenu? _drawerNavigation;

    /// <summary>
    /// Dark-mode state
    /// </summary>
    private bool _isDarkMode;

    /// <summary>
    /// Theme provider instance, used to detect the system dark-mode preference
    /// </summary>
    private MudThemeProvider _themeProvider = null!;

    /// <summary>
    /// Name of the signed-in user, null without one
    /// </summary>
    private string? _userName;

    /// <summary>
    /// Whether the sign-in is enabled and the page is shown without a session
    /// </summary>
    private bool _isAnonymous;

    /// <summary>
    /// Whether the session of the page has ended
    /// </summary>
    private bool _isSessionEnded;

    #endregion // Fields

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

    /// <summary>
    /// Application view service
    /// </summary>
    [Inject]
    public IApplicationViewService ViewService { get; set; } = null!;

    /// <summary>
    /// Persistent component state used to reuse the prerendered navigation state on the interactive render
    /// </summary>
    [Inject]
    public PersistentComponentState PersistentState { get; set; } = null!;

    /// <summary>
    /// Protected browser local storage used to persist the dark-mode preference
    /// </summary>
    [Inject]
    public ProtectedLocalStorage BrowserStorage { get; set; } = null!;

    /// <summary>
    /// Logger
    /// </summary>
    [Inject]
    public ILogger<MainLayout> Logger { get; set; } = null!;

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
    /// Browser viewport service used to close the drawer when the window widens
    /// </summary>
    [Inject]
    public IBrowserViewportService BrowserViewportService { get; set; } = null!;

    #endregion // Properties

    #region Static methods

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
    /// Resolve the version to display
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

        var entryAssembly = Assembly.GetEntryAssembly() ?? typeof(MainLayout).Assembly;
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

    /// <summary>
    /// Build the navigation state: the entries that depend on the configuration and the shared base images, and the version
    /// </summary>
    /// <returns>Task</returns>
    private async Task LoadNavigationAsync()
    {
        var showBaseImages = false;
        var showMyImages = IsDockerHubAccountConfigured();
        var displayVersion = ResolveDisplayVersion();

        _ = await PageLoader.LoadAsync(async () => showBaseImages = await ViewService.HasBaseImagesAsync().ConfigureAwait(false), Logger, "LoadNavigation", "Loading the navigation failed").ConfigureAwait(false);

        await InvokeAsync(() =>
                          {
                              _navigation = new NavigationViewData
                                            {
                                                ShowMyImages = showMyImages,
                                                ShowBaseImages = showBaseImages,
                                                DisplayVersion = displayVersion,
                                            };
                              _navigationLoaded = true;
                          }).ConfigureAwait(false);
    }

    /// <summary>
    /// Persist the navigation state so the interactive render can reuse the prerendered one
    /// </summary>
    /// <returns>Task</returns>
    private Task PersistNavigation()
    {
        if (_navigationLoaded)
        {
            PersistentState.PersistAsJson(NavigationStateKey, _navigation);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Get the address the link of an ended page leads to: the page itself, without its fragment
    /// </summary>
    /// <returns>Local address</returns>
    private string GetSignInAddress()
    {
        var address = new Uri(NavigationManager.Uri).PathAndQuery;

        return ReturnAddress.Normalize(address);
    }

    /// <summary>
    /// Replace the page once its session has ended
    /// </summary>
    private void OnSessionEnded()
    {
        _isSessionEnded = true;
        _drawerOpen = false;
    }

    /// <summary>
    /// Get the CSS class of the layout wrapper, which gives the row more room for a user
    /// </summary>
    /// <returns>CSS class</returns>
    private string GetShellClass()
    {
        return _userName is null ? "app-shell" : "app-shell app-shell--user";
    }

    /// <summary>
    /// Toggle the navigation drawer state
    /// </summary>
    private void ToggleDrawer()
    {
        _drawerOpen = _drawerOpen == false;
        _focusDrawerEntry = _drawerOpen;
    }

    /// <summary>
    /// Close the navigation drawer
    /// </summary>
    private void CloseDrawer()
    {
        _drawerOpen = false;
    }

    /// <summary>
    /// Get the attributes of the layout wrapper: the key-down handler that closes the drawer on Escape, only while the drawer is open
    /// </summary>
    /// <returns>Attributes of the wrapper</returns>
    private Dictionary<string, object> GetShellAttributes()
    {
        var attributes = new Dictionary<string, object>();

        if (_drawerOpen)
        {
            attributes["onkeydown"] = EventCallback.Factory.Create<KeyboardEventArgs>(this, OnShellKeyDown);
        }

        return attributes;
    }

    /// <summary>
    /// Close the open drawer on Escape
    /// </summary>
    /// <param name="args">Key-down event arguments</param>
    private void OnShellKeyDown(KeyboardEventArgs args)
    {
        if (args.Key == "Escape")
        {
            CloseDrawer();

            _focusMenuButton = true;
        }
    }

    /// <summary>
    /// Close the open drawer when the window reaches the width of the navigation row
    /// </summary>
    /// <param name="args">Viewport event arguments</param>
    private void OnViewportChanged(BrowserViewportEventArgs args)
    {
        var wideLayoutMinWidth = _userName is null ? WideLayoutMinWidth : WideLayoutWithUserMinWidth;

        if (args.BrowserWindowSize.Width < wideLayoutMinWidth)
        {
            return;
        }

        _ = InvokeAsync(() =>
                        {
                            if (_drawerOpen == false)
                            {
                                return;
                            }

                            CloseDrawer();
                            StateHasChanged();
                        });
    }

    /// <summary>
    /// Get the CSS class for the layout root, reflecting the current dark-mode state
    /// </summary>
    /// <returns>Layout root CSS class</returns>
    private string GetLayoutClass()
    {
        return _isDarkMode ? "app-layout dug-dark" : "app-layout";
    }

    /// <summary>
    /// Toggle the dark-mode state and persist the new preference
    /// </summary>
    /// <returns>Task</returns>
    private async Task ToggleDarkModeAsync()
    {
        _isDarkMode = _isDarkMode == false;

        await SetStoredDarkModePreferenceAsync(_isDarkMode).ConfigureAwait(false);
    }

    /// <summary>
    /// Read the persisted dark-mode preference from browser local storage
    /// </summary>
    /// <returns>Persisted preference, or null when not yet stored or the storage cannot be reached</returns>
    private async Task<bool?> GetStoredDarkModePreferenceAsync()
    {
        try
        {
            var result = await BrowserStorage.GetAsync<bool>(DarkModeStorageKey)
                                             .ConfigureAwait(false);

            return result.Success ? result.Value : null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or CryptographicException)
        {
            return null;
        }
    }

    /// <summary>
    /// Persist the dark-mode preference to browser local storage
    /// </summary>
    /// <param name="isDarkMode">Dark-mode preference to persist</param>
    /// <returns>Task</returns>
    private async Task SetStoredDarkModePreferenceAsync(bool isDarkMode)
    {
        try
        {
            await BrowserStorage.SetAsync(DarkModeStorageKey, isDarkMode)
                                .ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            // Storage cannot be reached before the interactive circuit is attached; the preference is re-derived on the next render.
        }
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        if (AuthenticationState is not null)
        {
            var state = await AuthenticationState.ConfigureAwait(false);

            _isAnonymous = state.User.Identity?.IsAuthenticated != true;
            _userName = _isAnonymous ? null : state.User.Identity?.Name;

            // Without a session the layout shows nothing that needs data
            if (_isAnonymous)
            {
                return;
            }
        }

        _persistingSubscription = PersistentState.RegisterOnPersisting(PersistNavigation);

        if (PersistentState.TryTakeFromJson<NavigationViewData>(NavigationStateKey, out var restoredNavigation)
            && restoredNavigation is not null)
        {
            _navigation = restoredNavigation;
            _navigationLoaded = true;

            return;
        }

        await LoadNavigationAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        var focusMenuButton = _focusMenuButton;
        var focusDrawerEntry = _focusDrawerEntry;

        _focusMenuButton = false;
        _focusDrawerEntry = false;

        if (focusMenuButton && _menuButton is not null)
        {
            await _menuButton.FocusAsync().ConfigureAwait(false);
        }

        if (focusDrawerEntry && _drawerNavigation is not null)
        {
            await _drawerNavigation.FocusFirstEntryAsync().ConfigureAwait(false);
        }

        if (firstRender == false)
        {
            return;
        }

        var storedPreference = await GetStoredDarkModePreferenceAsync().ConfigureAwait(false);
        var isDarkMode = storedPreference ?? await _themeProvider.GetSystemDarkModeAsync().ConfigureAwait(false);

        await InvokeAsync(() =>
                          {
                              _isDarkMode = isDarkMode;

                              StateHasChanged();
                          }).ConfigureAwait(false);

        await BrowserViewportService.SubscribeAsync(_viewportObserverId,
                                                    OnViewportChanged,
                                                    new ResizeOptions
                                                    {
                                                        NotifyOnBreakpointOnly = false
                                                    },
                                                    false).ConfigureAwait(false);

        _viewportSubscribed = true;
    }

    #endregion // ComponentBase

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        _persistingSubscription.Dispose();

        if (_viewportSubscribed == false)
        {
            return;
        }

        _viewportSubscribed = false;

        try
        {
            await BrowserViewportService.UnsubscribeAsync(_viewportObserverId).ConfigureAwait(false);
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, so the browser no longer observes the viewport.
        }
    }

    #endregion // IAsyncDisposable
}