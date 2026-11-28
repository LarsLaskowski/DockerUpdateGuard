using Bunit;
using Bunit.TestDoubles;

using DockerUpdateGuard.Components.Layout;
using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using MudBlazor;
using MudBlazor.Utilities;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Rendering tests for <see cref="MainLayout"/>
/// </summary>
[TestClass]
public class MainLayoutRenderTests
{
    #region Fields

    /// <summary>
    /// Inter stack of the theme
    /// </summary>
    private static readonly string[] _interStack = ["Inter", "Segoe UI", "Arial", "Helvetica", "sans-serif"];

    /// <summary>
    /// Space Grotesk stack of the theme
    /// </summary>
    private static readonly string[] _spaceGroteskStack = ["Space Grotesk", "Inter", "Segoe UI", "Arial", "sans-serif"];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify the compact status pill and the full meta cards are rendered once the dashboard summary is available
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task MainLayoutWithDashboardSummaryRendersCompactPillAndFullMeta()
    {
        var testContext = CreateContext(new DashboardSummaryViewData
                                        {
                                            ObservedImageCount = 2,
                                            MyImageCount = 1,
                                            RuntimeContainerCount = 4,
                                        });

        await using (testContext)
        {
            var component = testContext.Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, string.Empty));
            var markup = component.Markup;

            Assert.Contains("app-topbar__meta--full", markup, "The full meta cards must render when the dashboard summary is available");
            Assert.Contains("app-topbar__meta--compact", markup, "The compact status pill must render when the dashboard summary is available");
            Assert.Contains("app-topbar__pill", markup, "The compact status pill chip must render when the dashboard summary is available");

            var menu = component.FindComponent<MudMenu>();

            await component.InvokeAsync(() => menu.Instance.OpenMenuAsync(EventArgs.Empty)).ConfigureAwait(false);

            Assert.Contains("app-topbar__meta-popover", component.Markup, "Opening the compact pill must reveal the popover exposing both metrics");
        }
    }

    /// <summary>
    /// Verify the last activity of the top bar is rendered as a UTC timestamp
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task MainLayoutWithLatestScanRendersLastActivityInUtc()
    {
        var testContext = CreateContext(new DashboardSummaryViewData
                                        {
                                            LatestScan = new ScanHistoryItemData
                                                         {
                                                             StartedAtUtc = new DateTimeOffset(2026, 11, 24, 0, 27, 0, TimeSpan.FromHours(2)),
                                                         },
                                        });

        await using (testContext)
        {
            var component = testContext.Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, string.Empty));

            Assert.Contains("2026-11-23 22:27 UTC", component.Markup, "The last activity must be rendered in UTC with the zone suffix");
        }
    }

    /// <summary>
    /// Verify a fixed-size skeleton is rendered while the dashboard summary is still loading
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task MainLayoutWithoutDashboardSummaryRendersLoadingSkeleton()
    {
        var testContext = CreateContext(dashboardSummary: null);

        await using (testContext)
        {
            var component = testContext.Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, string.Empty));

            Assert.Contains("app-topbar__status-skeleton", component.Markup, "A skeleton must render while the dashboard summary is loading to avoid a top-bar height jump");
        }
    }

    /// <summary>
    /// Verify toggling the dark-mode button applies the dark layout class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task MainLayoutTogglingDarkModeButtonAppliesDarkLayoutClass()
    {
        var testContext = CreateContext(dashboardSummary: null);

        await using (testContext)
        {
            var component = testContext.Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, string.Empty));

            Assert.DoesNotContain("dug-dark", component.Markup, "The layout must start in light mode when no preference is stored and the system reports light mode");

            await component.Find(".app-topbar__theme-toggle").ClickAsync().ConfigureAwait(false);

            Assert.Contains("dug-dark", component.Markup, "Toggling the dark-mode button must apply the dark layout class");
        }
    }

    /// <summary>
    /// Verify a failed first summary load renders the layout with its body, hides the summary and the skeleton, and logs the failure once
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task MainLayoutSummaryLoadFailureRendersBodyWithoutSummaryAndLogs()
    {
        var exception = new InvalidOperationException("secret text");
        var logger = new TestLogger<MainLayout>();
        var viewService = Substitute.For<IApplicationViewService>();

        viewService.GetDashboardSummaryAsync(Arg.Any<CancellationToken>())
                   .Returns(Task.FromException<DashboardSummaryViewData>(exception));
        viewService.HasBaseImagesAsync(Arg.Any<CancellationToken>())
                   .Returns(Task.FromResult(false));

        var testContext = CreateContext(viewService);

        await using (testContext)
        {
            testContext.Services.AddSingleton<ILogger<MainLayout>>(logger);

            var component = testContext.Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, "layout body marker"));

            await component.WaitForAssertionAsync(() => DetailPageAssert.AssertLoadLoggedOnce(logger, "LoadDashboardSummary", exception), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            Assert.Contains("layout body marker", component.Markup, "The layout must render its body");
            Assert.DoesNotContain("app-topbar__status-skeleton", component.Markup, "A failed load must not show the status skeleton");
            Assert.DoesNotContain("Protected assets", component.Markup, "A failed load must not show the summary values");
            Assert.DoesNotContain("Last activity", component.Markup, "A failed load must not show the summary values");
            Assert.DoesNotContain("secret text", component.Markup, "The layout must not show the exception's text");
        }
    }

    /// <summary>
    /// Verify a reload on navigation that fails keeps the top bar values and logs the failure once
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task MainLayoutFailedReloadOnNavigationKeepsSummaryAndLogs()
    {
        var exception = new InvalidOperationException("secret text");
        var logger = new TestLogger<MainLayout>();
        var viewService = Substitute.For<IApplicationViewService>();
        var summary = new DashboardSummaryViewData
                      {
                          LatestScan = new ScanHistoryItemData
                                       {
                                           StartedAtUtc = new DateTimeOffset(2026, 11, 24, 0, 27, 0, TimeSpan.FromHours(2)),
                                       },
                      };

        viewService.GetDashboardSummaryAsync(Arg.Any<CancellationToken>())
                   .Returns(Task.FromResult(summary), Task.FromException<DashboardSummaryViewData>(exception));
        viewService.HasBaseImagesAsync(Arg.Any<CancellationToken>())
                   .Returns(Task.FromResult(false));

        var testContext = CreateContext(viewService);

        await using (testContext)
        {
            testContext.Services.AddSingleton<ILogger<MainLayout>>(logger);

            var component = testContext.Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, string.Empty));
            var navigation = testContext.Services.GetRequiredService<NavigationManager>();

            Assert.Contains("2026-11-23 22:27 UTC", component.Markup, "The first load must show the summary");

            await component.InvokeAsync(() => navigation.NavigateTo("/elsewhere")).ConfigureAwait(false);
            await component.WaitForAssertionAsync(() => DetailPageAssert.AssertLoadLoggedOnce(logger, "LoadDashboardSummary", exception), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            Assert.Contains("2026-11-23 22:27 UTC", component.Markup, "A failed reload must keep the top bar values");
            Assert.DoesNotContain("app-topbar__status-skeleton", component.Markup, "A failed reload must not show the status skeleton");
            Assert.DoesNotContain("secret text", component.Markup, "The layout must not show the exception's text");
        }
    }

    /// <summary>
    /// Verify the theme sets Inter for text and Space Grotesk for headlines, with the sizes of the refresh
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task MainLayoutThemeUsesInterAndSpaceGroteskTypography()
    {
        var typography = (await RenderThemeAsync(false).ConfigureAwait(false)).Typography;

        var mismatches = FindTypographyMismatches("Default", typography.Default, _interStack, ".875rem", "1.45", "400").Concat(FindTypographyMismatches("Body1", typography.Body1, _interStack, ".875rem", "1.45", "400"))
                                                                                                                       .Concat(FindTypographyMismatches("H1", typography.H1, _spaceGroteskStack, null, null, null))
                                                                                                                       .Concat(FindTypographyMismatches("H2", typography.H2, _spaceGroteskStack, null, null, null))
                                                                                                                       .Concat(FindTypographyMismatches("H3", typography.H3, _spaceGroteskStack, "1.75rem", "1.2", "600"))
                                                                                                                       .Concat(FindTypographyMismatches("H4", typography.H4, _spaceGroteskStack, "1.25rem", "1.3", "600"))
                                                                                                                       .Concat(FindTypographyMismatches("H5", typography.H5, null, ".9375rem", "1.4", "600"))
                                                                                                                       .ToList();

        if (typography.H3.LetterSpacing != "-0.02em")
        {
            mismatches.Add($"H3 letter spacing is '{typography.H3.LetterSpacing}'");
        }

        if (typography.H5.FontFamily is { } h5Family && h5Family.SequenceEqual(_interStack) == false)
        {
            mismatches.Add($"H5 family is '{string.Join(",", h5Family)}' instead of Inter");
        }

        Assert.AreEqual(string.Empty, string.Join("; ", mismatches), "The typography must follow the flat refresh");
    }

    /// <summary>
    /// Verify the light theme carries the radius and the palette values of the refresh
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task MainLayoutThemeCarriesLightPaletteAndRadius()
    {
        var theme = await RenderThemeAsync(false).ConfigureAwait(false);
        var palette = theme.PaletteLight;

        var mismatches = FindPaletteMismatches([
                                                   ("Primary", palette.Primary, "#2563EB"),
                                                   ("Secondary", palette.Secondary, "#5B6471"),
                                                   ("Info", palette.Info, "#1D4ED8"),
                                                   ("Success", palette.Success, "#067647"),
                                                   ("Warning", palette.Warning, "#B54708"),
                                                   ("Error", palette.Error, "#B42318"),
                                                   ("Background", palette.Background, "#F6F7F9"),
                                                   ("Surface", palette.Surface, "#FFFFFF"),
                                                   ("AppbarBackground", palette.AppbarBackground, "#FFFFFF"),
                                                   ("DrawerBackground", palette.DrawerBackground, "#FFFFFF"),
                                                   ("DrawerText", palette.DrawerText, "#16191D"),
                                                   ("TextPrimary", palette.TextPrimary, "#16191D"),
                                                   ("TextSecondary", palette.TextSecondary, "#5B6471"),
                                                   ("Divider", palette.Divider, "#E3E6EB"),
                                                   ("LinesDefault", palette.LinesDefault, "#E3E6EB"),
                                                   ("TableLines", palette.TableLines, "#EEF0F3"),
                                                   ("LinesInputs", palette.LinesInputs, "#C9CED6"),
                                                   ("TableHover", palette.TableHover, "#FAFBFC"),
                                                   ("PrimaryContrastText", palette.PrimaryContrastText, "#FFFFFF"),
                                                   ("InfoContrastText", palette.InfoContrastText, "#FFFFFF"),
                                                   ("ErrorContrastText", palette.ErrorContrastText, "#FFFFFF"),
                                               ]);

        Assert.AreEqual("6px", theme.LayoutProperties.DefaultBorderRadius, "The default radius must be the control radius");
        Assert.AreEqual(string.Empty, string.Join("; ", mismatches), "The light palette must carry the refresh values");
    }

    /// <summary>
    /// Verify in dark mode the theme carries the dark palette, the radius and the dark contrast texts of the status colors
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task MainLayoutThemeInDarkModeCarriesDarkPaletteAndContrastTexts()
    {
        var theme = await RenderThemeAsync(true).ConfigureAwait(false);
        var palette = theme.PaletteDark;

        var mismatches = FindPaletteMismatches([
                                                   ("Primary", palette.Primary, "#7AA7FF"),
                                                   ("Secondary", palette.Secondary, "#9BA5B3"),
                                                   ("Info", palette.Info, "#9CC0FF"),
                                                   ("Success", palette.Success, "#5FD39A"),
                                                   ("Warning", palette.Warning, "#F2A54A"),
                                                   ("Error", palette.Error, "#FF8A80"),
                                                   ("Background", palette.Background, "#0F1216"),
                                                   ("Surface", palette.Surface, "#171B21"),
                                                   ("AppbarBackground", palette.AppbarBackground, "#171B21"),
                                                   ("DrawerBackground", palette.DrawerBackground, "#171B21"),
                                                   ("DrawerText", palette.DrawerText, "#E7EAEE"),
                                                   ("TextPrimary", palette.TextPrimary, "#E7EAEE"),
                                                   ("TextSecondary", palette.TextSecondary, "#9BA5B3"),
                                                   ("Divider", palette.Divider, "#272D36"),
                                                   ("LinesDefault", palette.LinesDefault, "#272D36"),
                                                   ("TableLines", palette.TableLines, "#20262E"),
                                                   ("LinesInputs", palette.LinesInputs, "#3A424E"),
                                                   ("TableHover", palette.TableHover, "#1B2027"),
                                                   ("PrimaryContrastText", palette.PrimaryContrastText, "#0F1216"),
                                                   ("SecondaryContrastText", palette.SecondaryContrastText, "#0F1216"),
                                                   ("InfoContrastText", palette.InfoContrastText, "#0F1216"),
                                                   ("SuccessContrastText", palette.SuccessContrastText, "#0F1216"),
                                                   ("WarningContrastText", palette.WarningContrastText, "#0F1216"),
                                                   ("ErrorContrastText", palette.ErrorContrastText, "#0F1216"),
                                               ]);

        Assert.AreEqual("6px", theme.LayoutProperties.DefaultBorderRadius, "The default radius must be the control radius in dark mode");
        Assert.AreEqual(string.Empty, string.Join("; ", mismatches), "The dark palette must carry the refresh values and contrast texts");
    }

    /// <summary>
    /// Verify each status color reaches 4.5:1 with its contrast text in both palettes
    /// </summary>
    /// <param name="isDarkMode">Whether the dark palette is checked</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow(false)]
    [DataRow(true)]
    public async Task MainLayoutThemeStatusColorsReachMinimumContrast(bool isDarkMode)
    {
        var theme = await RenderThemeAsync(isDarkMode).ConfigureAwait(false);
        var pairs = isDarkMode ? GetStatusPairs(theme.PaletteDark) : GetStatusPairs(theme.PaletteLight);

        var low = pairs.Select(pair => (pair.Name, Ratio: ContrastRatio.Calculate(ToHex(pair.Text), ToHex(pair.Background))))
                       .Where(pair => pair.Ratio < 4.5)
                       .Select(pair => $"{pair.Name} {pair.Ratio:0.00}:1")
                       .ToList();

        Assert.HasCount(6, pairs, "Primary, Secondary, Info, Success, Warning and Error must be checked");
        Assert.AreEqual(string.Empty, string.Join("; ", low), "Every status color must reach 4.5:1 with its contrast text");
    }

    /// <summary>
    /// Verify the theme switches off all 26 elevation shadows
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task MainLayoutThemeSwitchesOffElevationShadows()
    {
        var elevations = (await RenderThemeAsync(false).ConfigureAwait(false)).Shadows.Elevation;

        Assert.HasCount(26, elevations, "The theme must define all 26 elevations");
        Assert.AreEqual(string.Empty, string.Join(", ", elevations.Where(elevation => elevation != "none")), "Every elevation must be none");
    }

    /// <summary>
    /// Render the layout, optionally toggle dark mode, and read the theme handed to the theme provider
    /// </summary>
    /// <param name="toggleDarkMode">Whether to click the dark-mode toggle first</param>
    /// <returns>Theme of the provider</returns>
    private static async Task<MudTheme> RenderThemeAsync(bool toggleDarkMode)
    {
        var testContext = CreateContext(dashboardSummary: null);

        await using (testContext)
        {
            var component = testContext.Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, string.Empty));

            if (toggleDarkMode)
            {
                await component.Find(".app-topbar__theme-toggle").ClickAsync().ConfigureAwait(false);
            }

            var provider = component.FindComponent<MudThemeProvider>().Instance;

            Assert.AreEqual(toggleDarkMode, component.Markup.Contains("dug-dark", StringComparison.Ordinal), "The layout must be in the requested mode");
            Assert.IsNotNull(provider.Theme, "The theme provider must receive a theme");

            return provider.Theme;
        }
    }

    /// <summary>
    /// Compare a typography with the expected family, size, line height and weight; null expectations are not checked
    /// </summary>
    /// <param name="name">Typography name</param>
    /// <param name="typography">Typography</param>
    /// <param name="family">Expected family</param>
    /// <param name="size">Expected size</param>
    /// <param name="lineHeight">Expected line height</param>
    /// <param name="weight">Expected weight</param>
    /// <returns>One text per difference</returns>
    private static IEnumerable<string> FindTypographyMismatches(string name, BaseTypography typography, string[]? family, string? size, string? lineHeight, string? weight)
    {
        if (family is not null && (typography.FontFamily?.SequenceEqual(family) ?? false) == false)
        {
            yield return $"{name} family is '{string.Join(",", typography.FontFamily ?? [])}'";
        }

        if (size is not null && typography.FontSize != size)
        {
            yield return $"{name} size is '{typography.FontSize}'";
        }

        if (lineHeight is not null && typography.LineHeight != lineHeight)
        {
            yield return $"{name} line height is '{typography.LineHeight}'";
        }

        if (weight is not null && typography.FontWeight != weight)
        {
            yield return $"{name} weight is '{typography.FontWeight}'";
        }
    }

    /// <summary>
    /// Compare palette colors with expected hexadecimal values
    /// </summary>
    /// <param name="colors">Name, actual color and expected #RRGGBB</param>
    /// <returns>One text per difference</returns>
    private static List<string> FindPaletteMismatches((string Name, MudColor Actual, string Expected)[] colors)
    {
        return colors.Where(color => string.Equals(ToHex(color.Actual), color.Expected, StringComparison.OrdinalIgnoreCase) == false)
                     .Select(color => $"{color.Name} is {ToHex(color.Actual)}, expected {color.Expected}")
                     .ToList();
    }

    /// <summary>
    /// Pair each status color with its contrast text
    /// </summary>
    /// <param name="palette">Palette</param>
    /// <returns>Name, text and background</returns>
    private static (string Name, MudColor Text, MudColor Background)[] GetStatusPairs(Palette palette)
    {
        return
        [
            ("Primary", palette.PrimaryContrastText, palette.Primary),
            ("Secondary", palette.SecondaryContrastText, palette.Secondary),
            ("Info", palette.InfoContrastText, palette.Info),
            ("Success", palette.SuccessContrastText, palette.Success),
            ("Warning", palette.WarningContrastText, palette.Warning),
            ("Error", palette.ErrorContrastText, palette.Error),
        ];
    }

    /// <summary>
    /// Write a color as #RRGGBB
    /// </summary>
    /// <param name="color">Color</param>
    /// <returns>Hexadecimal text</returns>
    private static string ToHex(MudColor color)
    {
        return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    /// <summary>
    /// Create a bUnit test context wired up with the services required to render the layout
    /// </summary>
    /// <param name="dashboardSummary">Dashboard summary returned by the view service, or null to keep the loading state</param>
    /// <returns>Configured test context</returns>
    private static Bunit.BunitContext CreateContext(DashboardSummaryViewData? dashboardSummary)
    {
        var viewService = Substitute.For<IApplicationViewService>();

        viewService.GetDashboardSummaryAsync(Arg.Any<CancellationToken>())
                   .Returns(Task.FromResult(dashboardSummary!));
        viewService.HasBaseImagesAsync(Arg.Any<CancellationToken>())
                   .Returns(Task.FromResult(false));

        return CreateContext(viewService);
    }

    /// <summary>
    /// Create a bUnit test context wired up with the services required to render the layout around a view service
    /// </summary>
    /// <param name="viewService">View service the layout reads</param>
    /// <returns>Configured test context</returns>
    private static Bunit.BunitContext CreateContext(IApplicationViewService viewService)
    {
        var testContext = BlazorTestContextFactory.Create();

        testContext.Services.AddSingleton(viewService);
        testContext.Services.AddSingleton(new DashboardRefreshState());
        testContext.Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        testContext.Services.AddSingleton<IOptions<DockerUpdateGuardOptions>>(Options.Create(new DockerUpdateGuardOptions()));
        testContext.Services.AddSingleton(new ResourceAssetCollection([]));
        testContext.AddBunitPersistentComponentState();

        return testContext;
    }

    #endregion // Methods
}