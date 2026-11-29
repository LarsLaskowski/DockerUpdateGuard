using System.Security.Cryptography;

using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.Extensions.Options;

using MudBlazor;

namespace DockerUpdateGuard.Components.Layout;

/// <summary>
/// Main application layout
/// </summary>
public sealed partial class MainLayout : LayoutComponentBase, IAsyncDisposable
{
    #region Constants

#pragma warning disable S1144 // Skeleton: removed with the implementation
    /// <summary>
    /// Persistent-state key for the prerendered navigation state
    /// </summary>
    private const string NavigationStateKey = "MainLayout.Navigation";
#pragma warning restore S1144 // Skeleton: removed with the implementation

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
    /// Navigation state
    /// </summary>
    private readonly NavigationViewData _navigation = new();

    /// <summary>
    /// Navigation-drawer state
    /// </summary>
    private bool _drawerOpen = true;

    /// <summary>
    /// Dark-mode state
    /// </summary>
    private bool _isDarkMode;

    /// <summary>
    /// Theme provider instance, used to detect the system dark-mode preference
    /// </summary>
    private MudThemeProvider _themeProvider = null!;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Application view service
    /// </summary>
    [Inject]
    public IApplicationViewService ViewService { get; set; } = null!;

    /// <summary>
    /// Persistent component state used to reuse the prerendered summary on the interactive render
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

    #region Methods

    /// <summary>
    /// Toggle the navigation drawer state
    /// </summary>
    private void ToggleDrawer()
    {
        _drawerOpen = _drawerOpen == false;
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
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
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
    }

    #endregion // ComponentBase

    #region IAsyncDisposable

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    #endregion // IAsyncDisposable
}