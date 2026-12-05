using System.Reflection;

using Bunit;

using DockerUpdateGuard.Components.Layout;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="NavMenu"/>
/// </summary>
[TestClass]
public class NavMenuTests
{
    #region Constants

    /// <summary>
    /// Suffix of the attribute bUnit writes for an event handler that prevents the default action
    /// </summary>
    private const string PreventDefaultSuffix = ":preventdefault";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify the entries, their labels and their order for each pair of the My Images and Base Images conditions
    /// </summary>
    /// <param name="showMyImages">Whether the My Images entry is shown</param>
    /// <param name="showBaseImages">Whether the Base Images entry is shown</param>
    /// <param name="expectedLabels">Expected labels in order, separated by a semicolon</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [DataRow(false, false, "Dashboard;Observed Images;Runtime Containers;Docker Instances;Vulnerabilities;Scan History")]
    [DataRow(true, false, "Dashboard;My Images;Observed Images;Runtime Containers;Docker Instances;Vulnerabilities;Scan History")]
    [DataRow(false, true, "Dashboard;Observed Images;Runtime Containers;Docker Instances;Base Images;Vulnerabilities;Scan History")]
    [DataRow(true, true, "Dashboard;My Images;Observed Images;Runtime Containers;Docker Instances;Base Images;Vulnerabilities;Scan History")]
    public async Task NavMenuRendersEntriesInOrderWithLabels(bool showMyImages, bool showBaseImages, string expectedLabels)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = RenderNavMenu(testContext, showMyImages, showBaseImages);
            var links = component.Find("nav[aria-label=\"Main\"]").QuerySelectorAll("a");

            Assert.AreEqual(expectedLabels,
                            string.Join(";", links.Select(link => link.TextContent.Trim())),
                            "The entries must appear with the labels and in the order of the navigation, the optional ones only when their condition holds");
        }
    }

    /// <summary>
    /// Verify each entry links to the route of its page, the dashboard to the base address
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task NavMenuEntriesLinkToTheirRoutes()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = RenderNavMenu(testContext, true, true);
            var hrefs = component.Find("nav[aria-label=\"Main\"]").QuerySelectorAll("a").Select(link => link.GetAttribute("href"));

            Assert.AreEqual(";my-images;observed-images;runtime-containers;docker-instances;base-images;vulnerabilities;scan-history",
                            string.Join(";", hrefs),
                            "Every entry must link to the route of its page relative to the base address, Base Images to its unchanged route");
        }
    }

    /// <summary>
    /// Verify the entries are plain links, with no button, icon or handler that prevents the navigation, so they navigate before the page is interactive
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task NavMenuEntriesAreLinksWithoutInteractivity()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = RenderNavMenu(testContext, true, true);
            var links = component.FindAll("nav[aria-label=\"Main\"] a");
            var preventing = links.SelectMany(link => link.Attributes)
                                  .Where(attribute => attribute.Name.EndsWith(PreventDefaultSuffix, StringComparison.Ordinal))
                                  .Select(attribute => attribute.Name)
                                  .ToList();

            Assert.HasCount(8, links, "Every entry must be a link element");
            Assert.IsTrue(links.All(link => link.HasAttribute("href")), "Every link must have a target to navigate to without the circuit");
            Assert.IsEmpty(preventing, "No entry may prevent the default navigation of its link");
            Assert.IsEmpty(component.FindAll("button"), "The navigation must not contain a button");
            Assert.IsEmpty(component.FindAll("svg"), "The entries must have no icons");
            Assert.DoesNotContain("mud-nav", component.Markup, "The entries must not be MudBlazor navigation links");
        }
    }

    /// <summary>
    /// Verify selecting an entry invokes the callback of the layout without preventing the navigation
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task NavMenuClickingEntryInvokesEntrySelectedCallback()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var calls = 0;
            var callback = EventCallback.Factory.Create(this, () => calls++);

            var component = testContext.Render<NavMenu>(parameters => parameters.Add(menu => menu.Navigation, new NavigationViewData())
                                                                                .Add(menu => menu.OnEntrySelected, callback));

            await component.Find("nav[aria-label=\"Main\"] a[href=\"vulnerabilities\"]").ClickAsync().ConfigureAwait(false);

            Assert.AreEqual(1, calls, "Selecting an entry must invoke the entry callback once");
        }
    }

    /// <summary>
    /// Verify which entry a location marks as active
    /// </summary>
    /// <param name="href">Link target of the entry</param>
    /// <param name="relativePath">Current location relative to the base address</param>
    /// <param name="expected">Whether the entry is the active one</param>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("", "", true)]
    [DataRow("", "vulnerabilities", false)]
    [DataRow("", "error", false)]
    [DataRow("", "not-found", false)]
    [DataRow("", "?tab=1", true)]
    [DataRow("vulnerabilities", "vulnerabilities", true)]
    [DataRow("vulnerabilities", "vulnerabilities?page=2", true)]
    [DataRow("vulnerabilities", "vulnerabilities#top", true)]
    [DataRow("vulnerabilities", "vulnerabilities/", true)]
    [DataRow("vulnerabilities", "vulnerabilities-x", false)]
    [DataRow("vulnerabilities", "Vulnerabilities", true)]
    [DataRow("vulnerabilities", "", false)]
    [DataRow("runtime-containers", "runtime-containers/a/b", true)]
    [DataRow("observed-images", "observed-images/1", true)]
    [DataRow("observed-images", "runtime-containers/a/b", false)]
    [DataRow("my-images", "my-images/5", true)]
    public void NavMenuIsActiveMatchesEntryRoute(string href, string relativePath, bool expected)
    {
        var isActive = NavMenu.IsActive(href, relativePath);

        Assert.AreEqual(expected, isActive, $"The entry '{href}' at the location '{relativePath}' must be {(expected ? "active" : "inactive")}");
    }

    /// <summary>
    /// Verify on the dashboard only the Dashboard entry is marked, by its class and by aria-current
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task NavMenuOnDashboardMarksOnlyDashboard()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = RenderNavMenu(testContext, true, true);
            var current = component.FindAll("nav[aria-label=\"Main\"] a[aria-current]");
            var active = component.FindAll("nav[aria-label=\"Main\"] a.app-nav__link--active");

            Assert.HasCount(1, current, "Exactly one entry must carry aria-current");
            Assert.AreEqual("Dashboard", current[0].TextContent.Trim(), "The Dashboard entry must carry aria-current on the dashboard");
            Assert.AreEqual("page", current[0].GetAttribute("aria-current"), "The marked entry must be the current page");
            Assert.HasCount(1, active, "Exactly one entry must carry the active class");
            Assert.AreEqual("Dashboard", active[0].TextContent.Trim(), "The Dashboard entry must carry the active class on the dashboard");
            Assert.IsTrue(component.FindAll("nav[aria-label=\"Main\"] a").All(link => link.ClassList.Contains("app-nav__link")), "Every entry must carry the link class");
        }
    }

    /// <summary>
    /// Verify a list route, a route below it and a query string mark exactly the entry of the list
    /// </summary>
    /// <param name="location">Location relative to the base address</param>
    /// <param name="expectedLabel">Label of the entry marked as active</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("vulnerabilities", "Vulnerabilities")]
    [DataRow("vulnerabilities?page=2", "Vulnerabilities")]
    [DataRow("runtime-containers/a/b", "Runtime Containers")]
    [DataRow("observed-images/1", "Observed Images")]
    [DataRow("base-images", "Base Images")]
    public async Task NavMenuOnRouteOfEntryMarksOnlyThatEntry(string location, string expectedLabel)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            testContext.Services.GetRequiredService<NavigationManager>().NavigateTo(location);

            var component = RenderNavMenu(testContext, true, true);
            var current = component.FindAll("nav[aria-label=\"Main\"] a[aria-current]");

            Assert.HasCount(1, current, "Exactly one entry must carry aria-current");
            Assert.AreEqual(expectedLabel, current[0].TextContent.Trim(), $"The location '{location}' must mark the entry '{expectedLabel}'");
        }
    }

    /// <summary>
    /// Verify the error page, the not-found page and an unknown route mark no entry
    /// </summary>
    /// <param name="location">Location relative to the base address</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("error")]
    [DataRow("not-found")]
    [DataRow("no/such/page")]
    public async Task NavMenuOnPageWithoutEntryMarksNoEntry(string location)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            testContext.Services.GetRequiredService<NavigationManager>().NavigateTo(location);

            var component = RenderNavMenu(testContext, true, true);

            Assert.IsEmpty(component.FindAll("a[aria-current]"), $"The location '{location}' must not mark an entry with aria-current");
            Assert.IsEmpty(component.FindAll("a.app-nav__link--active"), $"The location '{location}' must not mark an entry as active");
        }
    }

    /// <summary>
    /// Verify the detail route of a hidden entry marks no entry
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task NavMenuOnHiddenEntryDetailMarksNoEntry()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            testContext.Services.GetRequiredService<NavigationManager>().NavigateTo("my-images/7");

            var component = RenderNavMenu(testContext, false, false);

            Assert.IsEmpty(component.FindAll("a[aria-current]"), "The detail of a hidden entry must not mark another entry with aria-current");
            Assert.IsEmpty(component.FindAll("a.app-nav__link--active"), "The detail of a hidden entry must not mark another entry as active");
        }
    }

    /// <summary>
    /// Verify the navigation subscribes to location changes while it lives and unsubscribes when it is disposed
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task NavMenuUnsubscribesFromLocationChangesWhenDisposed()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var navigationManager = testContext.Services.GetRequiredService<NavigationManager>();
            var handlersField = typeof(NavigationManager).GetField("_locationChanged", BindingFlags.NonPublic | BindingFlags.Instance)
                                    ?? throw new InvalidOperationException("NavigationManager must hold its LocationChanged handlers in _locationChanged");
            var before = (handlersField.GetValue(navigationManager) as Delegate)?.GetInvocationList().Length ?? 0;
            var component = RenderNavMenu(testContext, false, false);
            var during = (handlersField.GetValue(navigationManager) as Delegate)?.GetInvocationList().Length ?? 0;

            Assert.AreEqual(before + 1, during, "The navigation must subscribe to location changes while it is rendered");

            await component.InvokeAsync(component.Instance.Dispose).ConfigureAwait(false);

            var after = (handlersField.GetValue(navigationManager) as Delegate)?.GetInvocationList().Length ?? 0;

            Assert.AreEqual(before, after, "Disposing the navigation must remove its location-change handler");
        }
    }

    /// <summary>
    /// Verify focusing the first entry requests the focus on the Dashboard link
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task NavMenuFocusFirstEntryFocusesDashboardLink()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var recorder = new FocusRecordingJSRuntime(testContext.JSInterop.JSRuntime);

            testContext.Services.AddSingleton<IJSRuntime>(recorder);

            var component = RenderNavMenu(testContext, false, false);
            var link = component.Find("a[href=\"\"]");

            await component.InvokeAsync(() => component.Instance.FocusFirstEntryAsync().AsTask()).ConfigureAwait(false);

            Assert.HasCount(1, recorder.Requests, "The focus must be requested once");
            Assert.AreEqual(link.GetAttribute("blazor:elementReference"), recorder.Requests.Single().ElementId, "The focus must go to the Dashboard link");
        }
    }

    /// <summary>
    /// Render the navigation for the two conditions
    /// </summary>
    /// <param name="testContext">bUnit test context</param>
    /// <param name="showMyImages">Whether the My Images entry is shown</param>
    /// <param name="showBaseImages">Whether the Base Images entry is shown</param>
    /// <returns>Rendered component</returns>
    private static IRenderedComponent<NavMenu> RenderNavMenu(BunitContext testContext, bool showMyImages, bool showBaseImages)
    {
        var navigation = new NavigationViewData
                         {
                             ShowMyImages = showMyImages,
                             ShowBaseImages = showBaseImages,
                         };

        return testContext.Render<NavMenu>(parameters => parameters.Add(menu => menu.Navigation, navigation));
    }

    #endregion // Methods
}