using System.Runtime.CompilerServices;

using Bunit;
using Bunit.TestDoubles;

using DockerUpdateGuard.Components.Layout;
using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;

using MudBlazor;
using MudBlazor.Services;
using MudBlazor.Utilities;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Rendering tests for <see cref="MainLayout"/>
/// </summary>
[TestClass]
public class MainLayoutRenderTests
{
    #region Constants

    /// <summary>
    /// Selector of the main navigation, in the header row and in the drawer
    /// </summary>
    private const string MainNavigation = "nav[aria-label=\"Main\"]";

    /// <summary>
    /// Selector of the navigation row in the header
    /// </summary>
    private const string HeaderNavigation = "header.app-header " + MainNavigation;

    /// <summary>
    /// Selector of the navigation in the drawer
    /// </summary>
    private const string DrawerNavigation = ".app-drawer " + MainNavigation;

    /// <summary>
    /// Selector of the menu button
    /// </summary>
    private const string MenuButton = ".app-header__menu-button";

    /// <summary>
    /// Selector of the drawer
    /// </summary>
    private const string Drawer = ".app-drawer";

    /// <summary>
    /// Name of the attribute bUnit writes for an element reference captured with <c>@ref</c>
    /// </summary>
    private const string ElementReferenceAttribute = "blazor:elementReference";

    /// <summary>
    /// Name of the attribute that makes an element and its content unreachable
    /// </summary>
    private const string InertAttribute = "inert";

    /// <summary>
    /// Name of the attribute bUnit writes for a key-down handler
    /// </summary>
    private const string KeyDownAttribute = "blazor:onkeydown";

    /// <summary>
    /// Entries of the navigation with every optional entry shown, as label and link target
    /// </summary>
    private const string AllEntries = "Dashboard|;My Images|my-images;Observed Images|observed-images;Runtime Containers|runtime-containers;Docker Instances|docker-instances;Base Images|base-images;Vulnerabilities|vulnerabilities;Scan History|scan-history";

    /// <summary>
    /// Entries of the navigation without the optional entries, as label and link target
    /// </summary>
    private const string MandatoryEntries = "Dashboard|;Observed Images|observed-images;Runtime Containers|runtime-containers;Docker Instances|docker-instances;Vulnerabilities|vulnerabilities;Scan History|scan-history";

    /// <summary>
    /// Outer shield of the brand assets
    /// </summary>
    private const string ShieldPath = "M64 8c20 14 37 18 52 20v34c0 28-18 47-52 58C30 109 12 90 12 62V28c15-2 32-6 52-20Z";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Link targets that lead to the dashboard
    /// </summary>
    private static readonly string[] _brandTargets = [string.Empty, "/"];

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
    /// Verify the header holds, in this order, the menu button, the brand link with the shield mark and the product name, the navigation row and the dark-mode toggle
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task MainLayoutRendersHeaderWithBrandNavigationAndThemeToggle()
    {
        var testContext = CreateContext();

        await using (testContext)
        {
            var component = RenderLayout(testContext, "body marker");
            var header = component.Find("header.app-header");
            var inner = header.QuerySelector(".app-header__inner");

            Assert.IsNotNull(inner, "The header must hold the inner row that centers its content");

            var children = inner.Children.ToList();
            var menuIndex = children.FindIndex(child => child.ClassList.Contains("app-header__menu-button"));
            var brandIndex = children.FindIndex(child => child.ClassList.Contains("app-brand"));
            var navigationIndex = children.FindIndex(child => child.ClassList.Contains("app-nav"));
            var toggleIndex = children.FindIndex(child => child.ClassList.Contains("app-topbar__theme-toggle"));

            Assert.IsGreaterThanOrEqualTo(0, menuIndex, "The header row must hold the menu button");
            Assert.IsGreaterThan(menuIndex, brandIndex, "The brand must follow the menu button");
            Assert.IsGreaterThan(brandIndex, navigationIndex, "The navigation row must follow the brand");
            Assert.IsGreaterThan(navigationIndex, toggleIndex, "The dark-mode toggle must follow the navigation row");
            Assert.AreEqual("Toggle navigation", children[menuIndex].GetAttribute("aria-label"), "The menu button must be named for assistive technology");
            Assert.AreEqual("Toggle dark mode", children[toggleIndex].GetAttribute("aria-label"), "The dark-mode toggle must keep its name");
            Assert.AreEqual("A", children[brandIndex].TagName, "The brand must be a link");
            Assert.Contains(children[brandIndex].GetAttribute("href") ?? "?", _brandTargets, "The brand must link to the dashboard");
            Assert.AreEqual("DockerUpdateGuard", children[brandIndex].QuerySelector(".app-brand__title")?.TextContent.Trim(), "The brand must show the product name");
            Assert.IsNotNull(header.QuerySelector(MainNavigation), "The navigation row must be inside the header");
            Assert.IsNull(component.Find("main.page-container").QuerySelector("header"), "The header must not be part of the content");
        }
    }

    /// <summary>
    /// Verify the row and the drawer list the same entries, in order, with the optional entries when their conditions hold
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task MainLayoutRendersSameEntriesInRowAndDrawer()
    {
        var viewService = CreateViewService(hasBaseImages: true);
        var testContext = CreateContext(viewService,
                                        dockerHub: new DockerHubOptions
                                                   {
                                                       UserName = "alice",
                                                       Pat = "token"
                                                   });

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            await component.WaitForAssertionAsync(() => Assert.AreEqual(AllEntries, ReadEntries(component, HeaderNavigation), "The row must list every entry"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            Assert.HasCount(2, component.FindAll(MainNavigation), "The layout must render the navigation twice, in the row and in the drawer");
            Assert.AreEqual(AllEntries, ReadEntries(component, DrawerNavigation), "The drawer must list the same entries as the row");
        }
    }

    /// <summary>
    /// Verify the entries without the optional ones are the same in the row and the drawer when neither condition holds
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task MainLayoutWithoutOptionalConditionsRendersMandatoryEntriesInRowAndDrawer()
    {
        var testContext = CreateContext();

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            await component.WaitForAssertionAsync(() => Assert.AreEqual(MandatoryEntries, ReadEntries(component, HeaderNavigation), "The row must list the mandatory entries"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            Assert.AreEqual(MandatoryEntries, ReadEntries(component, DrawerNavigation), "The drawer must list the same entries as the row");
        }
    }

    /// <summary>
    /// Verify the base-image check runs once although the navigation is rendered twice
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task MainLayoutCallsBaseImageCheckOnce()
    {
        var viewService = CreateViewService(hasBaseImages: true);
        var testContext = CreateContext(viewService);

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            await component.WaitForAssertionAsync(() => Assert.HasCount(2, component.FindAll("a[href=\"base-images\"]"), "The Base Images entry must be shown in the row and the drawer"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
            await viewService.Received(1).HasBaseImagesAsync(Arg.Any<CancellationToken>()).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify a failing base-image check hides the Base Images entry in the row and the drawer, keeps the other entries, shows no error text and logs the failure once
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task MainLayoutBaseImageCheckFailureHidesEntryAndLogs()
    {
        var exception = new InvalidOperationException("secret text");
        var logger = new TestLogger<MainLayout>();
        var viewService = Substitute.For<IApplicationViewService>();

        viewService.HasBaseImagesAsync(Arg.Any<CancellationToken>())
                   .Returns(Task.FromException<bool>(exception));

        var testContext = CreateContext(viewService);

        await using (testContext)
        {
            testContext.Services.AddSingleton<ILogger<MainLayout>>(logger);

            var component = RenderLayout(testContext, "layout body marker");

            await component.WaitForAssertionAsync(() => DetailPageAssert.AssertLoadLoggedOnce(logger, "LoadNavigation", exception), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            Assert.AreEqual(MandatoryEntries, ReadEntries(component, HeaderNavigation), "The row must keep the other entries and hide Base Images");
            Assert.AreEqual(MandatoryEntries, ReadEntries(component, DrawerNavigation), "The drawer must keep the other entries and hide Base Images");
            Assert.Contains("layout body marker", component.Markup, "The layout must render its body");
            Assert.DoesNotContain("secret text", component.Markup, "The layout must not show the exception's text");
        }
    }

    /// <summary>
    /// Verify a navigation moves the active entry in the row and the drawer, once the layout renders the new page
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task MainLayoutNavigationMovesActiveEntryToTheNewRoute()
    {
        var testContext = CreateContext();

        await using (testContext)
        {
            var component = RenderLayout(testContext, "first page");

            Assert.AreEqual("Dashboard", ReadActiveEntries(component, HeaderNavigation), "The dashboard must be the active entry of the row at the base address");
            Assert.AreEqual("Dashboard", ReadActiveEntries(component, DrawerNavigation), "The dashboard must be the active entry of the drawer at the base address");

            await component.InvokeAsync(() => testContext.Services.GetRequiredService<NavigationManager>().NavigateTo("vulnerabilities?page=2")).ConfigureAwait(false);

            component.Render(parameters => parameters.Add(layout => layout.Body, "second page"));

            await component.WaitForAssertionAsync(() => Assert.AreEqual("Vulnerabilities", ReadActiveEntries(component, HeaderNavigation), "The row must mark the entry of the new route"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            Assert.AreEqual("Vulnerabilities", ReadActiveEntries(component, DrawerNavigation), "The drawer must mark the entry of the new route");
        }
    }

    /// <summary>
    /// Verify the drawer starts closed on every page load
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task MainLayoutDrawerStartsClosed()
    {
        var testContext = CreateContext();

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            Assert.IsFalse(IsDrawerOpen(component), "The drawer must be closed when a page loads");
            Assert.IsTrue(IsDrawerClosed(component), "The drawer must carry the closed state of the temporary drawer");
        }
    }

    /// <summary>
    /// Verify the menu button opens the drawer with the entries and the version line, and a click outside, left at the default of the drawer, closes it
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task MainLayoutMenuButtonOpensDrawerWithEntriesAndVersion()
    {
        var testContext = CreateContext(settings: new Dictionary<string, string?>
                                                  {
                                                      ["DockerUpdateGuard:DisplayVersion"] = "1.2.3"
                                                  });

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            await component.Find(MenuButton).ClickAsync().ConfigureAwait(false);

            var drawer = component.FindComponent<MudDrawer>().Instance;
            var version = component.Find($"{Drawer} .app-version");

            Assert.IsTrue(IsDrawerOpen(component), "The menu button must open the drawer");
            Assert.AreEqual(DrawerVariant.Temporary, drawer.Variant, "The drawer must be temporary, over the content");
            Assert.AreEqual(Anchor.Start, drawer.Anchor, "The drawer must open from the left");
            Assert.IsTrue(drawer.OverlayAutoClose, "A click on the overlay must close the drawer, the default of the drawer");
            Assert.AreEqual(MandatoryEntries, ReadEntries(component, DrawerNavigation), "The drawer must list the entries");
            Assert.AreEqual("DockerUpdateGuard 1.2.3", version.TextContent.Trim(), "The drawer must end with the version line");
        }
    }

    /// <summary>
    /// Verify following an entry of the drawer closes it
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task MainLayoutFollowingEntryClosesDrawer()
    {
        var testContext = CreateContext();

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            await component.Find(MenuButton).ClickAsync().ConfigureAwait(false);

            Assert.IsTrue(IsDrawerOpen(component), "The drawer must be open before an entry is followed");

            await component.Find($"{DrawerNavigation} a[href=\"vulnerabilities\"]").ClickAsync().ConfigureAwait(false);

            Assert.IsFalse(IsDrawerOpen(component), "Following an entry must close the drawer");
        }
    }

    /// <summary>
    /// Verify Escape closes the open drawer and another key does not
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task MainLayoutEscapeClosesDrawer()
    {
        var testContext = CreateContext();

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            await component.Find(MenuButton).ClickAsync().ConfigureAwait(false);
            await FindKeyDownHandlers(component).Single().KeyDownAsync(new KeyboardEventArgs
                                                                       {
                                                                           Key = "a"
                                                                       }).ConfigureAwait(false);

            Assert.IsTrue(IsDrawerOpen(component), "A key other than Escape must not close the drawer");

            await FindKeyDownHandlers(component).Single().KeyDownAsync(new KeyboardEventArgs
                                                                       {
                                                                           Key = "Escape"
                                                                       }).ConfigureAwait(false);

            Assert.IsFalse(IsDrawerOpen(component), "Escape must close the open drawer");
        }
    }

    /// <summary>
    /// Verify no key-down handler is attached while the drawer is closed, so no keystroke of a page goes to the server, and one is attached while it is open
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task MainLayoutAttachesKeyDownHandlerOnlyWhileDrawerIsOpen()
    {
        var testContext = CreateContext();

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            Assert.IsEmpty(FindKeyDownHandlers(component), "No key-down handler may be attached while the drawer is closed");

            await component.Find(MenuButton).ClickAsync().ConfigureAwait(false);

            Assert.HasCount(1, FindKeyDownHandlers(component), "Exactly one key-down handler must be attached while the drawer is open");

            await component.Find(MenuButton).ClickAsync().ConfigureAwait(false);

            Assert.IsEmpty(FindKeyDownHandlers(component), "The key-down handler must be detached again once the drawer is closed");
        }
    }

    /// <summary>
    /// Verify the layout subscribes to the window width without the breakpoint-only restriction and without an immediate event, and unsubscribes when it is disposed
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task MainLayoutSubscribesToWindowWidthAndUnsubscribesOnDispose()
    {
        var callback = new StrongBox<Action<BrowserViewportEventArgs>?>();
        var viewport = CreateViewportService(callback);
        var testContext = CreateContext(viewport: viewport);

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            await component.WaitForAssertionAsync(() => Assert.IsNotNull(callback.Value, "The layout must subscribe to the viewport service"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            await viewport.Received(1).SubscribeAsync(Arg.Any<Guid>(), Arg.Any<Action<BrowserViewportEventArgs>>(), Arg.Is<ResizeOptions>(options => options.NotifyOnBreakpointOnly == false), false).ConfigureAwait(false);

            await component.Instance.DisposeAsync().ConfigureAwait(false);
            await viewport.Received(1).UnsubscribeAsync(Arg.Any<Guid>()).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify a window that reaches the wide layout closes the open drawer and a narrower one does not
    /// </summary>
    /// <param name="width">Window width in pixels</param>
    /// <param name="expectedOpen">Whether the drawer is still open afterwards</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow(1360, false)]
    [DataRow(1920, false)]
    [DataRow(1359, true)]
    [DataRow(390, true)]
    public async Task MainLayoutWideViewportClosesOpenDrawer(int width, bool expectedOpen)
    {
        var callback = new StrongBox<Action<BrowserViewportEventArgs>?>();
        var testContext = CreateContext(viewport: CreateViewportService(callback));

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            await component.WaitForAssertionAsync(() => Assert.IsNotNull(callback.Value, "The layout must subscribe to the viewport service"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
            await component.Find(MenuButton).ClickAsync().ConfigureAwait(false);
            await RaiseViewportChangeAsync(component, callback, width).ConfigureAwait(false);

            Assert.AreEqual(expectedOpen, IsDrawerOpen(component), $"A window of {width} px must {(expectedOpen ? "keep" : "close")} the open drawer");
        }
    }

    /// <summary>
    /// Verify a window narrowed again after it was widened shows the drawer closed
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task MainLayoutNarrowingAfterWideningKeepsDrawerClosed()
    {
        var callback = new StrongBox<Action<BrowserViewportEventArgs>?>();
        var testContext = CreateContext(viewport: CreateViewportService(callback));

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            await component.WaitForAssertionAsync(() => Assert.IsNotNull(callback.Value, "The layout must subscribe to the viewport service"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
            await component.Find(MenuButton).ClickAsync().ConfigureAwait(false);
            await RaiseViewportChangeAsync(component, callback, 1400).ConfigureAwait(false);
            await RaiseViewportChangeAsync(component, callback, 1000).ConfigureAwait(false);

            Assert.IsFalse(IsDrawerOpen(component), "The drawer must stay closed when the window is narrowed again");
        }
    }

    /// <summary>
    /// Verify the drawer's width is set through the drawer itself or its custom property, because the closed drawer is moved off screen by that width
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task MainLayoutDrawerDefinesItsWidthWhereTheClosedDrawerLeavesTheScreen()
    {
        var testContext = CreateContext();

        await using (testContext)
        {
            var component = RenderLayout(testContext);
            var style = component.Find(Drawer).GetAttribute("style") ?? string.Empty;
            var rule = StylesheetReader.GetDeclarations(StylesheetReader.ReadHostFile("wwwroot/app.css"), Drawer);

            Assert.IsTrue(style.Contains("--mud-drawer-width", StringComparison.Ordinal) || rule.ContainsKey("--mud-drawer-width"),
                          "The drawer width must be set as --mud-drawer-width (the Width of the drawer or its rule), not by width alone, so the closed drawer leaves the screen completely");
        }
    }

    /// <summary>
    /// Verify the page ends with the version line after its body, with a configured and with a resolved version
    /// </summary>
    /// <param name="configuredVersion">Configured display version, or null when unset</param>
    /// <param name="expectedStart">Expected start of the version line</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow("1.2.3", "DockerUpdateGuard 1.2.3")]
    [DataRow(null, "DockerUpdateGuard ")]
    public async Task MainLayoutRendersVersionLineAfterBody(string? configuredVersion, string expectedStart)
    {
        var settings = configuredVersion is null
                           ? null
                           : new Dictionary<string, string?>
                             {
                                 ["DockerUpdateGuard:DisplayVersion"] = configuredVersion
                             };
        var testContext = CreateContext(settings: settings);

        await using (testContext)
        {
            var component = RenderLayout(testContext, "layout body marker");
            var content = component.Find("main.page-container");
            var version = content.LastElementChild;
            var text = version?.TextContent.Trim() ?? string.Empty;

            Assert.IsNotNull(version, "The content must end with an element");
            Assert.IsTrue(version.ClassList.Contains("app-version"), "The last element of the content must be the version line");
            Assert.StartsWith(expectedStart, text, "The version line must name the product and the configured version, when there is one");
            Assert.IsLessThan(content.TextContent.IndexOf(text, StringComparison.Ordinal), content.TextContent.IndexOf("layout body marker", StringComparison.Ordinal), "The version line must come after the body");

            Assert.AreNotEqual("DockerUpdateGuard unknown", text, "The version must be resolved, not unknown, in a test host with an assembly version");
            Assert.HasCount(2, component.FindAll(".app-version"), "The version line must be at the end of the page and at the bottom of the drawer");
        }
    }

    /// <summary>
    /// Verify the layout shows neither the protected-asset count nor the last activity and asks the view service only for the base-image check
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task MainLayoutRendersNoTopBarValues()
    {
        var viewService = CreateViewService(hasBaseImages: true);
        var testContext = CreateContext(viewService);

        await using (testContext)
        {
            var component = RenderLayout(testContext, "layout body marker");

            await component.WaitForAssertionAsync(() => Assert.HasCount(2, component.FindAll("a[href=\"base-images\"]"), "The navigation must be loaded"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            Assert.DoesNotContain("Protected assets", component.Markup, "The layout must not show the protected-asset count");
            Assert.DoesNotContain("Last activity", component.Markup, "The layout must not show the last activity");
            Assert.AreEqual(string.Empty, string.Join(", ", ReadRequestedMethods(viewService).Where(method => method != nameof(IApplicationViewService.HasBaseImagesAsync))), "The layout must request nothing from the view service but the base-image check");
        }
    }

    /// <summary>
    /// Verify neither a navigation nor the dashboard refresh signal makes the layout call the view service again
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task MainLayoutNavigationAndRefreshSignalLoadNothing()
    {
        var viewService = CreateViewService(hasBaseImages: true);
        var testContext = CreateContext(viewService);

        await using (testContext)
        {
            var component = RenderLayout(testContext, "first page");

            await component.WaitForAssertionAsync(() => Assert.HasCount(1, ReadRequestedMethods(viewService), "The navigation must be loaded once"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            await component.InvokeAsync(() => testContext.Services.GetRequiredService<NavigationManager>().NavigateTo("vulnerabilities")).ConfigureAwait(false);

            component.Render(parameters => parameters.Add(layout => layout.Body, "second page"));

            await component.InvokeAsync(() => testContext.Services.GetRequiredService<DashboardRefreshState>().NotifyChanged()).ConfigureAwait(false);

            Assert.HasCount(1, ReadRequestedMethods(viewService), "A navigation and a refresh signal must not call the view service again");
            Assert.Contains("second page", component.Markup, "The layout must render the new page");
        }
    }

    /// <summary>
    /// Verify the display version falls back to the environment variable when no configuration value is set, and ignores a blank one
    /// </summary>
    /// <param name="environmentValue">Value of the environment variable</param>
    /// <param name="expectedVersion">Expected version text, or null when the resolved assembly version is expected</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow("4.5.6", "4.5.6")]
    [DataRow("   ", null)]
    public async Task MainLayoutDisplayVersionComesFromEnvironmentVariable(string environmentValue, string? expectedVersion)
    {
        const string variableName = "DockerUpdateGuard__DisplayVersion";

        var previousValue = Environment.GetEnvironmentVariable(variableName);

        try
        {
            Environment.SetEnvironmentVariable(variableName, environmentValue);

            var testContext = CreateContext();

            await using (testContext)
            {
                var component = RenderLayout(testContext);
                var text = component.Find("main.page-container .app-version").TextContent.Trim();

                if (expectedVersion is null)
                {
                    Assert.DoesNotContain("DockerUpdateGuard unknown", text, "A blank environment variable must fall through to the assembly version");
                    Assert.StartsWith("DockerUpdateGuard ", text, "The version line must name the product");
                    Assert.IsGreaterThan("DockerUpdateGuard ".Length, text.Length, "The version line must carry a resolved version");
                }
                else
                {
                    Assert.AreEqual($"DockerUpdateGuard {expectedVersion}", text, "The environment variable must supply the version");
                }
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable(variableName, previousValue);
        }
    }

    /// <summary>
    /// Verify disposing the layout after its circuit is gone does not throw
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task MainLayoutDisposeAfterDisconnectedCircuitDoesNotThrow()
    {
        var callback = new StrongBox<Action<BrowserViewportEventArgs>?>();
        var viewport = CreateViewportService(callback);

        viewport.UnsubscribeAsync(Arg.Any<Guid>())
                .Returns(Task.FromException(new JSDisconnectedException("The circuit is gone")));

        var testContext = CreateContext(viewport: viewport);

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            await component.WaitForAssertionAsync(() => Assert.IsNotNull(callback.Value, "The layout must subscribe to the viewport service"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
            await component.Instance.DisposeAsync().ConfigureAwait(false);
            await viewport.Received(1).UnsubscribeAsync(Arg.Any<Guid>()).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify toggling the dark-mode button applies the dark layout class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task MainLayoutTogglingDarkModeButtonAppliesDarkLayoutClass()
    {
        var testContext = CreateContext();

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            Assert.DoesNotContain("dug-dark", component.Markup, "The layout must start in light mode when no preference is stored and the system reports light mode");

            await component.Find(".app-topbar__theme-toggle").ClickAsync().ConfigureAwait(false);

            Assert.Contains("dug-dark", component.Markup, "Toggling the dark-mode button must apply the dark layout class");
        }
    }

    /// <summary>
    /// Verify the toggle in the header shows a moon in the light theme and a sun in the dark theme
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task MainLayoutThemeToggleShowsMoonInLightAndSunInDark()
    {
        var testContext = CreateContext();

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            Assert.IsNotNull(component.Find("header.app-header").QuerySelector(".app-topbar__theme-toggle"), "The toggle must be in the header");
            Assert.AreEqual(Icons.Material.Filled.DarkMode, FindToggle(component).Instance.Icon, "The light theme must offer the moon");

            await component.Find(".app-topbar__theme-toggle").ClickAsync().ConfigureAwait(false);

            Assert.AreEqual(Icons.Material.Filled.LightMode, FindToggle(component).Instance.Icon, "The dark theme must offer the sun");
            Assert.AreEqual("Toggle dark mode", component.Find(".app-topbar__theme-toggle").GetAttribute("aria-label"), "The toggle must keep its name");
        }
    }

    /// <summary>
    /// Verify the brand mark is an inline flat shield hidden from assistive technology, filled by the current color that the stylesheet sets to the primary token
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task MainLayoutBrandMarkIsInlineShieldInPrimaryColor()
    {
        var testContext = CreateContext();

        await using (testContext)
        {
            var component = RenderLayout(testContext);
            var brand = component.Find("header.app-header a.app-brand");
            var mark = brand.QuerySelector("svg.app-brand__mark");

            Assert.IsNotNull(mark, "The brand must hold an inline svg mark");
            Assert.IsNull(brand.QuerySelector("img"), "The brand mark must not be an image file");
            Assert.AreEqual("true", mark.GetAttribute("aria-hidden"), "The mark must be hidden from assistive technology, the link is named by its own label");
            Assert.AreEqual("0 0 128 128", mark.GetAttribute("viewBox"), "The mark must use the viewbox of the brand shield");

            var paths = mark.QuerySelectorAll("path");

            Assert.HasCount(1, paths, "The mark must be the single outer shield");
            Assert.AreEqual(ShieldPath, paths[0].GetAttribute("d"), "The mark must be the outer shield of the brand assets");
            Assert.AreEqual("currentColor", paths[0].GetAttribute("fill"), "The shield must take the text color the stylesheet sets to the primary token");
            Assert.IsEmpty(mark.QuerySelectorAll("linearGradient, text, defs"), "The mark must have no gradient and no letters");
        }
    }

    /// <summary>
    /// Verify the menu button reports the state of the drawer it controls and the drawer carries the id it names
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task MainLayoutMenuButtonReportsDrawerStateAndControlsDrawer()
    {
        var testContext = CreateContext();

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            Assert.AreEqual("app-drawer", component.Find(MenuButton).GetAttribute("aria-controls"), "The menu button must name the drawer it controls");
            Assert.AreEqual("false", component.Find(MenuButton).GetAttribute("aria-expanded"), "The menu button must report the closed drawer with a rendered false");
            Assert.AreEqual("app-drawer", component.Find(Drawer).Id, "The drawer must carry the id the menu button names");

            await component.Find(MenuButton).ClickAsync().ConfigureAwait(false);

            Assert.AreEqual("true", component.Find(MenuButton).GetAttribute("aria-expanded"), "The menu button must report the open drawer");

            await component.Find(MenuButton).ClickAsync().ConfigureAwait(false);

            Assert.AreEqual("false", component.Find(MenuButton).GetAttribute("aria-expanded"), "The menu button must report the closed drawer again");
        }
    }

    /// <summary>
    /// Verify Escape on the open drawer requests the focus once, on the menu button, after the render that closed the drawer and removed inert from the header
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task MainLayoutEscapeMovesFocusToMenuButton()
    {
        var testContext = CreateContext();

        await using (testContext)
        {
            var recorder = AddFocusRecorder(testContext);
            var component = RenderLayout(testContext);

            recorder.MarkupReader = () => component.Markup;

            await component.Find(MenuButton).ClickAsync().ConfigureAwait(false);

            recorder.Clear();

            await FindKeyDownHandlers(component).Single().KeyDownAsync(new KeyboardEventArgs
                                                                       {
                                                                           Key = "Escape"
                                                                       }).ConfigureAwait(false);
            await component.WaitForAssertionAsync(() => Assert.HasCount(1, recorder.Requests, "Escape must request the focus once"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            var request = recorder.Requests.Single();
            var atRequest = ParseMarkup(request.Markup);

            Assert.IsNotNull(request.ElementId, "The focus request must name an element");
            Assert.IsFalse(atRequest.QuerySelector(Drawer)!.ClassList.Contains("mud-drawer--open"), "The drawer must be closed when the focus is requested");
            Assert.IsFalse(atRequest.QuerySelector("header.app-header")!.HasAttribute(InertAttribute), "The header must no longer be inert when the focus is requested");

            var menuButton = component.FindComponents<MudIconButton>().Single(button => button.Instance.Class == "app-header__menu-button");

            recorder.Clear();

            await component.InvokeAsync(() => menuButton.Instance.FocusAsync().AsTask()).ConfigureAwait(false);

            Assert.AreEqual(request.ElementId, recorder.Requests[^1].ElementId, "The focus must go to the menu button");
        }
    }

    /// <summary>
    /// Verify opening the drawer with the menu button requests the focus once, on the Dashboard link of the drawer, after the render that opened the drawer
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task MainLayoutOpeningDrawerMovesFocusToFirstDrawerEntry()
    {
        var testContext = CreateContext();

        await using (testContext)
        {
            var recorder = AddFocusRecorder(testContext);
            var component = RenderLayout(testContext);

            recorder.MarkupReader = () => component.Markup;
            recorder.Clear();

            await component.Find(MenuButton).ClickAsync().ConfigureAwait(false);
            await component.WaitForAssertionAsync(() => Assert.HasCount(1, recorder.Requests, "Opening must request the focus once"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            testContext.JSInterop.VerifyFocusAsyncInvoke(1, "The framework's focus call must be made once");

            var request = recorder.Requests.Single();
            var atRequest = ParseMarkup(request.Markup);
            var drawerClasses = atRequest.QuerySelector(Drawer)!.ClassList;

            Assert.IsNotNull(request.ElementId, "The focus request must name an element");
            Assert.IsTrue(drawerClasses.Contains("mud-drawer--open"), "The drawer must be open when the focus is requested");
            Assert.IsFalse(drawerClasses.Contains("mud-drawer--closed"), "The drawer must no longer be closed when the focus is requested");

            var drawerNavigation = component.FindComponent<MudDrawer>().FindComponent<NavMenu>();
            var headerNavigation = component.FindComponents<NavMenu>().Single(menu => menu.Instance != drawerNavigation.Instance);

            recorder.Clear();

            await component.InvokeAsync(() => drawerNavigation.Instance.FocusFirstEntryAsync().AsTask()).ConfigureAwait(false);

            Assert.AreEqual(request.ElementId, recorder.Requests[^1].ElementId, "The focus must go to the Dashboard link of the drawer");

            recorder.Clear();

            await component.InvokeAsync(() => headerNavigation.Instance.FocusFirstEntryAsync().AsTask()).ConfigureAwait(false);

            Assert.AreNotEqual(request.ElementId, recorder.Requests[^1].ElementId, "The focus must not go to the Dashboard link of the header row");
        }
    }

    /// <summary>
    /// Verify the header and the content are inert only while the drawer is open, whichever way it was closed
    /// </summary>
    /// <param name="closePath">How the drawer is closed: Escape, Entry, Wide or none, a layout that never opened it</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("None")]
    [DataRow("Escape")]
    [DataRow("Entry")]
    [DataRow("Wide")]
    public async Task MainLayoutContentIsInertOnlyWhileDrawerIsOpen(string closePath)
    {
        var callback = new StrongBox<Action<BrowserViewportEventArgs>?>();
        var testContext = CreateContext(viewport: CreateViewportService(callback));

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            await component.WaitForAssertionAsync(() => Assert.IsNotNull(callback.Value, "The layout must subscribe to the viewport service"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            AssertInert(component, false, "on load");

            await component.Find(MenuButton).ClickAsync().ConfigureAwait(false);

            AssertInert(component, true, "while the drawer is open");

            await CloseDrawerAsync(component, callback, closePath).ConfigureAwait(false);

            AssertInert(component, false, $"after the drawer was closed ({closePath})");
        }
    }

    /// <summary>
    /// Verify a window of the wide layout renders nothing while the drawer is closed
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task MainLayoutWideViewportWithClosedDrawerDoesNotRender()
    {
        var callback = new StrongBox<Action<BrowserViewportEventArgs>?>();
        var testContext = CreateContext(viewport: CreateViewportService(callback));

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            await component.WaitForAssertionAsync(() => Assert.IsNotNull(callback.Value, "The layout must subscribe to the viewport service"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            var renderCount = component.RenderCount;

            await RaiseViewportChangeAsync(component, callback, 1920).ConfigureAwait(false);

            Assert.AreEqual(renderCount, component.RenderCount, "A wide window with the drawer closed must not render the layout again");
        }
    }

    /// <summary>
    /// Verify the brand link has the one accessible name of its label, the mark is hidden and carries no name of its own, and the visible text stays
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task MainLayoutBrandLinkHasOneAccessibleName()
    {
        var testContext = CreateContext();

        await using (testContext)
        {
            var component = RenderLayout(testContext);
            var brand = component.Find("header.app-header a.app-brand");
            var mark = brand.QuerySelector("svg.app-brand__mark");

            Assert.AreEqual("DockerUpdateGuard", brand.GetAttribute("aria-label"), "The link must carry its accessible name");
            Assert.IsNotNull(mark, "The brand must hold the inline mark");
            Assert.AreEqual("true", mark.GetAttribute("aria-hidden"), "The mark must be hidden from assistive technology");
            Assert.IsFalse(mark.HasAttribute("role"), "The mark must carry no role");
            Assert.IsFalse(mark.HasAttribute("aria-label"), "The mark must carry no name of its own");
            Assert.IsEmpty(mark.QuerySelectorAll("title"), "The mark must hold no title element");
            Assert.AreEqual("DockerUpdateGuard", brand.QuerySelector(".app-brand__title")?.TextContent.Trim(), "The visible product name must stay");
        }
    }

    /// <summary>
    /// Verify a click on the overlay of the open drawer closes it and removes inert from the header and the content
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task MainLayoutOverlayClickClosesDrawer()
    {
        var testContext = CreateContext();

        await using (testContext)
        {
            var component = RenderLayout(testContext);

            await component.Find(MenuButton).ClickAsync().ConfigureAwait(false);

            Assert.IsTrue(IsDrawerOpen(component), "The drawer must be open before the overlay is clicked");
            AssertInert(component, true, "while the drawer is open, before the overlay is clicked");

            await component.Find(".mud-drawer-overlay").ClickAsync().ConfigureAwait(false);

            Assert.IsFalse(IsDrawerOpen(component), "A click on the overlay must close the drawer");
            AssertInert(component, false, "after the overlay was clicked");
        }
    }

    /// <summary>
    /// Verify the focus recorder forwards a framework focus call and records the element and the markup at that moment, so the focus tests ask for what it can deliver
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task FocusRecordingJSRuntimeRecordsFrameworkFocusCall()
    {
        var testContext = CreateContext();

        await using (testContext)
        {
            var recorder = AddFocusRecorder(testContext);
            var button = testContext.Render<MudIconButton>(parameters => parameters.Add(item => item.Icon, Icons.Material.Filled.Menu));

            recorder.MarkupReader = () => button.Markup;

            await button.Instance.FocusAsync().ConfigureAwait(false);

            testContext.JSInterop.VerifyFocusAsyncInvoke(1, "The call must reach the bUnit runtime");

            var request = recorder.Requests.Single();

            Assert.AreEqual(button.Find("button").GetAttribute(ElementReferenceAttribute), request.ElementId, "The recorder must record the element reference id of the focused button");
            Assert.Contains("mud-icon-button", request.Markup, "The recorder must record the markup at the request");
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
        var testContext = CreateContext();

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
        return [.. colors.Where(color => string.Equals(ToHex(color.Actual), color.Expected, StringComparison.OrdinalIgnoreCase) == false).Select(color => $"{color.Name} is {ToHex(color.Actual)}, expected {color.Expected}")];
    }

    /// <summary>
    /// Pair each status color with its contrast text
    /// </summary>
    /// <param name="palette">Palette</param>
    /// <returns>Name, text and background</returns>
    private static (string Name, MudColor Text, MudColor Background)[] GetStatusPairs(Palette palette)
    {
        return [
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
    /// Find the dark-mode toggle component
    /// </summary>
    /// <param name="component">Rendered layout</param>
    /// <returns>Toggle button</returns>
    private static IRenderedComponent<MudIconButton> FindToggle(IRenderedComponent<MainLayout> component)
    {
        return component.FindComponents<MudIconButton>().Single(button => button.Instance.Class?.Contains("app-topbar__theme-toggle", StringComparison.Ordinal) == true);
    }

    /// <summary>
    /// Read the entries of a navigation as label and link target
    /// </summary>
    /// <param name="component">Rendered layout</param>
    /// <param name="navigationSelector">Selector of the navigation</param>
    /// <returns>Entries separated by a semicolon, each as label, a vertical bar and the link target</returns>
    private static string ReadEntries(IRenderedComponent<MainLayout> component, string navigationSelector)
    {
        return string.Join(";", component.Find(navigationSelector).QuerySelectorAll("a").Select(link => $"{link.TextContent.Trim()}|{link.GetAttribute("href")}"));
    }

    /// <summary>
    /// Read the labels of the entries a navigation marks as the current page
    /// </summary>
    /// <param name="component">Rendered layout</param>
    /// <param name="navigationSelector">Selector of the navigation</param>
    /// <returns>Labels separated by a semicolon</returns>
    private static string ReadActiveEntries(IRenderedComponent<MainLayout> component, string navigationSelector)
    {
        return string.Join(";", component.Find(navigationSelector).QuerySelectorAll("a[aria-current]").Select(link => link.TextContent.Trim()));
    }

    /// <summary>
    /// Find the elements with a key-down handler
    /// </summary>
    /// <param name="component">Rendered layout</param>
    /// <returns>Elements that handle key-down events</returns>
    private static List<AngleSharp.Dom.IElement> FindKeyDownHandlers(IRenderedComponent<MainLayout> component)
    {
        return [.. component.FindAll("*").Where(element => element.HasAttribute(KeyDownAttribute))];
    }

    /// <summary>
    /// Tell whether the drawer is open
    /// </summary>
    /// <param name="component">Rendered layout</param>
    /// <returns>True when the drawer carries the open state</returns>
    private static bool IsDrawerOpen(IRenderedComponent<MainLayout> component)
    {
        return component.Find(Drawer).ClassList.Contains("mud-drawer--open");
    }

    /// <summary>
    /// Tell whether the drawer is closed
    /// </summary>
    /// <param name="component">Rendered layout</param>
    /// <returns>True when the drawer carries the closed state</returns>
    private static bool IsDrawerClosed(IRenderedComponent<MainLayout> component)
    {
        return component.Find(Drawer).ClassList.Contains("mud-drawer--closed");
    }

    /// <summary>
    /// Register a recorder of focus requests as the JS runtime of the context
    /// </summary>
    /// <param name="testContext">bUnit test context</param>
    /// <returns>The recorder</returns>
    private static FocusRecordingJSRuntime AddFocusRecorder(BunitContext testContext)
    {
        var recorder = new FocusRecordingJSRuntime(testContext.JSInterop.JSRuntime);

        testContext.Services.AddSingleton<IJSRuntime>(recorder);

        return recorder;
    }

    /// <summary>
    /// Parse a markup snapshot
    /// </summary>
    /// <param name="markup">Markup of the layout</param>
    /// <returns>Parsed document</returns>
    private static AngleSharp.Dom.IDocument ParseMarkup(string markup)
    {
        return new AngleSharp.Html.Parser.HtmlParser().ParseDocument(markup);
    }

    /// <summary>
    /// Assert the header and the content carry inert, or neither does
    /// </summary>
    /// <param name="component">Rendered layout</param>
    /// <param name="expected">Whether both are expected to be inert</param>
    /// <param name="moment">Description of the moment, for the message</param>
    private static void AssertInert(IRenderedComponent<MainLayout> component, bool expected, string moment)
    {
        Assert.AreEqual(expected, component.Find("header.app-header").HasAttribute(InertAttribute), $"The header must {(expected ? string.Empty : "not ")}be inert {moment}");
        Assert.AreEqual(expected, component.Find("main.page-container").HasAttribute(InertAttribute), $"The content must {(expected ? string.Empty : "not ")}be inert {moment}");
    }

    /// <summary>
    /// Close the open drawer the way a test names
    /// </summary>
    /// <param name="component">Rendered layout</param>
    /// <param name="callback">Callback the layout registered with the viewport service</param>
    /// <param name="closePath">Escape, Entry or Wide; any other value leaves the drawer open</param>
    /// <returns>Task</returns>
    private static async Task CloseDrawerAsync(IRenderedComponent<MainLayout> component, StrongBox<Action<BrowserViewportEventArgs>?> callback, string closePath)
    {
        switch (closePath)
        {
            case "Escape":
                {
                    await FindKeyDownHandlers(component).Single().KeyDownAsync(new KeyboardEventArgs
                                                                               {
                                                                                   Key = "Escape"
                                                                               }).ConfigureAwait(false);
                }
                break;

            case "Entry":
                {
                    await component.Find($"{DrawerNavigation} a[href=\"vulnerabilities\"]").ClickAsync().ConfigureAwait(false);
                }
                break;

            case "Wide":
                {
                    await RaiseViewportChangeAsync(component, callback, 1360).ConfigureAwait(false);
                }
                break;

            default:
                {
                    await component.Find(MenuButton).ClickAsync().ConfigureAwait(false);
                }
                break;
        }
    }

    /// <summary>
    /// Report a window width to the layout through the callback it registered
    /// </summary>
    /// <param name="component">Rendered layout</param>
    /// <param name="callback">Callback the layout registered</param>
    /// <param name="width">Window width in pixels</param>
    /// <returns>Task</returns>
    private static async Task RaiseViewportChangeAsync(IRenderedComponent<MainLayout> component, StrongBox<Action<BrowserViewportEventArgs>?> callback, int width)
    {
        var arguments = new BrowserViewportEventArgs(Guid.NewGuid(),
                                                     new BrowserWindowSize
                                                     {
                                                         Width = width,
                                                         Height = 800,
                                                     },
                                                     Breakpoint.Xl,
                                                     false);

        await component.InvokeAsync(() => callback.Value!(arguments)).ConfigureAwait(false);
    }

    /// <summary>
    /// Render the layout with a body
    /// </summary>
    /// <param name="testContext">bUnit test context</param>
    /// <param name="body">Body text of the page</param>
    /// <returns>Rendered layout</returns>
    private static IRenderedComponent<MainLayout> RenderLayout(BunitContext testContext, string body = "")
    {
        return testContext.Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, body));
    }

    /// <summary>
    /// Read the names of the methods called on a view service substitute
    /// </summary>
    /// <param name="viewService">View service substitute</param>
    /// <returns>One method name per call</returns>
    private static List<string> ReadRequestedMethods(IApplicationViewService viewService)
    {
        return [.. viewService.ReceivedCalls().Select(call => call.GetMethodInfo().Name)];
    }

    /// <summary>
    /// Create a view service whose base-image check returns a value
    /// </summary>
    /// <param name="hasBaseImages">Whether shared base images exist</param>
    /// <returns>View service substitute</returns>
    private static IApplicationViewService CreateViewService(bool hasBaseImages)
    {
        var viewService = Substitute.For<IApplicationViewService>();

        viewService.HasBaseImagesAsync(Arg.Any<CancellationToken>())
                   .Returns(Task.FromResult(hasBaseImages));

        return viewService;
    }

    /// <summary>
    /// Create a viewport service substitute that hands the layout's callback to a holder
    /// </summary>
    /// <param name="callback">Holder of the callback the layout registers</param>
    /// <returns>Viewport service substitute</returns>
    private static IBrowserViewportService CreateViewportService(StrongBox<Action<BrowserViewportEventArgs>?> callback)
    {
        var viewport = Substitute.For<IBrowserViewportService>();

        viewport.SubscribeAsync(Arg.Any<Guid>(), Arg.Do<Action<BrowserViewportEventArgs>>(handler => callback.Value = handler), Arg.Any<ResizeOptions>(), Arg.Any<bool>())
                .Returns(Task.CompletedTask);

        return viewport;
    }

    /// <summary>
    /// Create a bUnit test context wired up with the services required to render the layout
    /// </summary>
    /// <param name="viewService">View service the layout reads, or null for one without shared base images</param>
    /// <param name="settings">Configuration values, or null for none</param>
    /// <param name="dockerHub">Docker Hub options, or null for none</param>
    /// <param name="viewport">Viewport service, or null for one that records nothing</param>
    /// <returns>Configured test context</returns>
    private static BunitContext CreateContext(IApplicationViewService? viewService = null, Dictionary<string, string?>? settings = null, DockerHubOptions? dockerHub = null, IBrowserViewportService? viewport = null)
    {
        var testContext = BlazorTestContextFactory.Create();

        testContext.Services.AddSingleton(viewService ?? CreateViewService(hasBaseImages: false));
        testContext.Services.AddSingleton(new DashboardRefreshState());
        testContext.Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings ?? []).Build());
        testContext.Services.AddSingleton(Options.Create(new DockerUpdateGuardOptions
                                                         {
                                                             DockerHub = dockerHub ?? new DockerHubOptions()
                                                         }));
        testContext.Services.AddSingleton(viewport ?? CreateViewportService(new StrongBox<Action<BrowserViewportEventArgs>?>()));
        testContext.Services.AddSingleton(new ResourceAssetCollection([]));
        testContext.AddBunitPersistentComponentState();

        return testContext;
    }

    #endregion // Methods
}