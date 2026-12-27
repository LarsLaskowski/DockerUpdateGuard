using System.Runtime.CompilerServices;

using AngleSharp.Dom;

using Bunit;
using Bunit.TestDoubles;

using DockerUpdateGuard.Components.Layout;
using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using MudBlazor;
using MudBlazor.Services;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Rendering tests for <see cref="MainLayout"/> with a signed-in user
/// </summary>
[TestClass]
public class MainLayoutSignInRenderTests
{
    #region Constants

    /// <summary>
    /// Selector of the drawer
    /// </summary>
    private const string Drawer = ".app-drawer";

    /// <summary>
    /// Selector of the user's name
    /// </summary>
    private const string UserName = ".app-user__name";

    /// <summary>
    /// Selector of the sign-out form
    /// </summary>
    private const string SignOutForm = "form[action$=\"sign-out\"]";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Test context providing information about and functionality for the current test run
    /// </summary>
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; }

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Create the context of a page
    /// </summary>
    /// <param name="page">Page</param>
    /// <param name="viewportHandler">Takes the callback the layout observes the window with</param>
    /// <returns>Test context</returns>
    private static BunitContext CreateContext(OpenPage page, StrongBox<Action<BrowserViewportEventArgs>?> viewportHandler)
    {
        var testContext = BlazorTestContextFactory.Create();
        var viewport = Substitute.For<IBrowserViewportService>();

        viewport.SubscribeAsync(Arg.Any<Guid>(),
                                Arg.Do<Action<BrowserViewportEventArgs>>(handler => viewportHandler.Value = handler),
                                Arg.Any<ResizeOptions>(),
                                Arg.Any<bool>())
                .Returns(Task.CompletedTask);

        testContext.Services.AddSingleton(viewport);
        testContext.Services.AddSingleton(Substitute.For<IApplicationViewService>());
        testContext.Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        testContext.Services.AddSingleton(Options.Create(new DockerUpdateGuardOptions()));
        testContext.Services.AddSingleton(new ResourceAssetCollection([]));

        // Last, since the context takes no registration after its renderer exists
        testContext.AddSignedInPage(page);

        return testContext;
    }

    /// <summary>
    /// Render the layout and wait until its first render has finished all its work
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="viewportHandler">Callback the layout observes the window with, the last thing it sets up</param>
    /// <returns>Rendered layout</returns>
    private static async Task<IRenderedComponent<MainLayout>> RenderLayoutAsync(BunitContext testContext, StrongBox<Action<BrowserViewportEventArgs>?> viewportHandler)
    {
        var component = testContext.Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, "body marker"));

        await component.WaitForAssertionAsync(() => Assert.IsNotNull(viewportHandler.Value, "The layout must have finished its first render"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds));

        return component;
    }

    /// <summary>
    /// Tell the layout the width of the window
    /// </summary>
    /// <param name="component">Rendered layout</param>
    /// <param name="viewportHandler">Callback the layout observes the window with</param>
    /// <param name="width">Width in pixels</param>
    /// <returns>Is the drawer open afterwards?</returns>
    private static async Task<bool> IsDrawerOpenAtWidthAsync(IRenderedComponent<MainLayout> component, StrongBox<Action<BrowserViewportEventArgs>?> viewportHandler, int width)
    {
        var size = new BrowserWindowSize
                   {
                       Width = width,
                       Height = 900,
                   };

        await component.InvokeAsync(() => viewportHandler.Value?.Invoke(new BrowserViewportEventArgs(Guid.NewGuid(), size, Breakpoint.Xl)));

        return component.Find(Drawer).ClassList.Contains("mud-drawer--open");
    }

    /// <summary>
    /// Find the script calls of the layout itself, without those the component library sets up and removes its listeners with
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <returns>Names of the called functions, sorted</returns>
    private static List<string> FindOwnScriptCalls(BunitContext testContext)
    {
        return [
                   .. testContext.JSInterop.Invocations.Select(invocation => invocation.Identifier)
                                                       .Where(identifier => identifier.StartsWith("mud", StringComparison.Ordinal) == false
                                                                            && identifier.Contains("DarkTheme", StringComparison.Ordinal) == false)
                                                       .Order(StringComparer.Ordinal)
               ];
    }

    /// <summary>
    /// Find the positions of elements below a container in document order
    /// </summary>
    /// <param name="container">Container</param>
    /// <param name="selectors">Selectors, one per element</param>
    /// <returns>Positions, -1 for a missing element</returns>
    private static List<int> FindPositions(IElement container, params string[] selectors)
    {
        var elements = container.QuerySelectorAll("*").ToList();

        return [.. selectors.Select(selector => elements.FindIndex(element => element.Matches(selector)))];
    }

    /// <summary>
    /// Assert that elements exist and follow each other
    /// </summary>
    /// <param name="positions">Positions in the expected order</param>
    /// <param name="message">Assertion message</param>
    private static void AssertAscending(List<int> positions, string message)
    {
        Assert.DoesNotContain(-1, positions, message);
        Assert.AreSequenceEqual(positions.Order(), positions, message);
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify the header row shows the user between the navigation and the dark-mode toggle, the drawer between the entries and the version, and the drawer serves windows up to 1599 px
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task MainLayoutSignedInShowsUserInRowAndDrawer()
    {
        using (var harness = new OpenPageHarness(TestContext.CancellationToken))
        {
            var (_, user) = await harness.SignInAsync("alice", TimeSpan.FromMinutes(10));

            var viewportHandler = new StrongBox<Action<BrowserViewportEventArgs>?>();
            var testContext = CreateContext(await harness.OpenPageAsync(user), viewportHandler);

            await using (testContext)
            {
                var component = await RenderLayoutAsync(testContext, viewportHandler);
                var names = component.FindAll(UserName).Select(name => name.TextContent.Trim());

                Assert.AreSequenceEqual(["alice", "alice"], names, "The row and the drawer must each show the user once");
                AssertAscending(FindPositions(component.Find("header.app-header"), ".app-nav", UserName, SignOutForm, ".app-topbar__theme-toggle"),
                                "The header must show the name and the sign-out right of the navigation and left of the dark-mode toggle");
                AssertAscending(FindPositions(component.Find(Drawer), ".app-nav", UserName, SignOutForm, ".app-version"),
                                "The drawer must show the name and the sign-out below the entries and above the version");
                Assert.IsTrue(component.Find(".app-shell").ClassList.Contains("app-shell--user"), "The stylesheet must be able to give the row more room for the user");
                Assert.Contains("body marker", component.Markup, "The page must be shown");

                await component.Find(".app-header__menu-button").ClickAsync();

                Assert.IsTrue(await IsDrawerOpenAtWidthAsync(component, viewportHandler, 1599), "With a user the row needs 1600 px, so the drawer must stay open below");
                Assert.IsFalse(await IsDrawerOpenAtWidthAsync(component, viewportHandler, 1600), "The row must replace the drawer from 1600 px");
            }
        }
    }

    /// <summary>
    /// Verify the end of the session replaces the whole page by a message whose link the browser follows itself, back to the same page and never to another site, that the page does not leave by itself, and that it keeps the connection notice hidden
    /// </summary>
    /// <param name="address">Address of the open page</param>
    /// <param name="expectedLink">Expected target of the link</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("http://localhost/runtime-containers?page=2#details", "/runtime-containers?page=2")]
    [DataRow("http://localhost//other.example", "/")]
    public async Task MainLayoutEndedSessionRemovesContentAndStartsNoNavigation(string address, string expectedLink)
    {
        using (var harness = new OpenPageHarness(TestContext.CancellationToken))
        {
            var (key, user) = await harness.SignInAsync("alice", TimeSpan.FromMinutes(10));

            var viewportHandler = new StrongBox<Action<BrowserViewportEventArgs>?>();
            var testContext = CreateContext(await harness.OpenPageAsync(user), viewportHandler);

            await using (testContext)
            {
                var navigation = testContext.Services.GetRequiredService<BunitNavigationManager>();

                navigation.NavigateTo(address);

                var component = await RenderLayoutAsync(testContext, viewportHandler);
                var navigationCount = navigation.History.Count;
                var scriptCalls = FindOwnScriptCalls(testContext);

                Assert.AreEqual(address, navigation.Uri, "The page must be open at the address of the test");

                await harness.Store.RemoveAsync(key);
                await component.WaitForAssertionAsync(() => Assert.HasCount(1, component.FindAll("[role=\"alert\"]"), "The page must say that its session has ended"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds));

                var alert = component.Find("[role=\"alert\"]");
                var link = alert.QuerySelector("a");

                Assert.AreEqual("Your session has ended. Sign in", StylesheetReader.CollapseWhitespace(alert.TextContent), "The message must be complete");
                Assert.AreEqual(expectedLink, link?.GetAttribute("href"), "The link must lead back to the page, within the application");
                Assert.AreEqual("_top", link?.GetAttribute("target"), "The framework's script must leave the link to the browser");
                Assert.DoesNotContain("body marker", component.Markup, "The content of the ended session must go");
                Assert.IsEmpty(component.FindAll("header, nav, form, button, .app-version"), "Nothing else of the page may stay");
                Assert.HasCount(1, component.FindAll("span.connection-ready"), "The marker must stay, or the connection notice would appear on the ended page");
                Assert.IsFalse(component.HasComponent<ConnectionReadyMarker>(), "The marker must be plain markup: the component waits for an acknowledgement an ended page drops");
                Assert.HasCount(navigationCount, navigation.History, "A navigation would sign the user in again without being asked");
                Assert.AreEqual(address, navigation.Uri, "The page must stay where it is");
                Assert.AreSequenceEqual(scriptCalls, FindOwnScriptCalls(testContext), "No script may reload the page either");
            }
        }
    }

    #endregion // Methods
}