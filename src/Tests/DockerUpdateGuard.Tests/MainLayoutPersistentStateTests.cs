using Bunit;

using DockerUpdateGuard.Components.Layout;
using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using MudBlazor;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Persistent-state tests for <see cref="MainLayout"/>
/// </summary>
[TestClass]
public class MainLayoutPersistentStateTests
{
    #region Constants

    /// <summary>
    /// Persistent-state key used by the layout
    /// </summary>
    private const string StateKey = "MainLayout.Navigation";

    /// <summary>
    /// Selector of the navigation row in the header
    /// </summary>
    private const string HeaderNavigation = "header.app-header nav[aria-label=\"Main\"]";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify the layout reuses the persisted navigation state: no second base-image check, the entries and the version of the first render
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task MainLayoutWithPersistedNavigationDoesNotCheckBaseImagesAgain()
    {
        var viewService = CreateViewService(hasBaseImages: false);
        var testContext = CreateContext(viewService, [], new DockerHubOptions());

        await using (testContext)
        {
            testContext.GetPersistentComponentState()
                       .Persist(StateKey,
                                new NavigationViewData
                                {
                                    ShowMyImages = true,
                                    ShowBaseImages = true,
                                    DisplayVersion = "9.9.9",
                                });

            var component = testContext.Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, "body"));

            Assert.HasCount(1, component.FindAll($"{HeaderNavigation} a[href=\"my-images\"]"), "The My Images entry of the first render must be restored");
            Assert.HasCount(1, component.FindAll($"{HeaderNavigation} a[href=\"base-images\"]"), "The Base Images entry of the first render must be restored");
            Assert.AreEqual("DockerUpdateGuard 9.9.9", component.Find("main.page-container .app-version").TextContent.Trim(), "The version of the first render must be restored");

            await viewService.DidNotReceive().HasBaseImagesAsync(Arg.Any<CancellationToken>()).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify the layout persists the two navigation flags and the version once it has loaded them
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task MainLayoutPersistsNavigationFlagsAndVersion()
    {
        var settings = new Dictionary<string, string?>
                       {
                           ["DockerUpdateGuard:DisplayVersion"] = "1.2.3"
                       };
        var testContext = CreateContext(CreateViewService(hasBaseImages: true),
                                        settings,
                                        new DockerHubOptions
                                        {
                                            UserName = "alice",
                                            Pat = "token"
                                        });

        await using (testContext)
        {
            var component = testContext.Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, "body"));

            await component.WaitForAssertionAsync(() => Assert.HasCount(1, component.FindAll($"{HeaderNavigation} a[href=\"base-images\"]"), "The base-image check must have finished"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            var persistentState = testContext.GetPersistentComponentState();

            persistentState.TriggerOnPersisting();

            Assert.IsTrue(persistentState.TryTake<NavigationViewData>(StateKey, out var persisted), "The layout must persist its navigation state");
            Assert.IsTrue(persisted!.ShowMyImages, "The My Images flag must be persisted");
            Assert.IsTrue(persisted.ShowBaseImages, "The Base Images flag must be persisted");
            Assert.AreEqual("1.2.3", persisted.DisplayVersion, "The displayed version must be persisted");
        }
    }

    /// <summary>
    /// Verify a first render that persists its state and an interactive render that restores it check the base images once together
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task MainLayoutPrerenderThenInteractiveRenderChecksBaseImagesOnce()
    {
        var prerenderService = CreateViewService(hasBaseImages: true);
        var interactiveService = CreateViewService(hasBaseImages: true);
        var settings = new Dictionary<string, string?>
                       {
                           ["DockerUpdateGuard:DisplayVersion"] = "2.0.0"
                       };
        var prerenderContext = CreateContext(prerenderService, settings, new DockerHubOptions());
        var interactiveContext = CreateContext(interactiveService, settings, new DockerHubOptions());

        await using (prerenderContext)
            await using (interactiveContext)
            {
                var prerender = prerenderContext.Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, "body"));

                await prerender.WaitForAssertionAsync(() => Assert.HasCount(1, prerender.FindAll($"{HeaderNavigation} a[href=\"base-images\"]"), "The base-image check must have finished"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

                var persistentState = prerenderContext.GetPersistentComponentState();

                persistentState.TriggerOnPersisting();

                Assert.IsTrue(persistentState.TryTake<NavigationViewData>(StateKey, out var persisted), "The first render must persist its navigation state");

                interactiveContext.GetPersistentComponentState().Persist(StateKey, persisted!);

                var interactive = interactiveContext.Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, "body"));

                Assert.HasCount(1, interactive.FindAll($"{HeaderNavigation} a[href=\"base-images\"]"), "The interactive render must show the Base Images entry of the first render");

                await prerenderService.Received(1).HasBaseImagesAsync(Arg.Any<CancellationToken>()).ConfigureAwait(false);
                await interactiveService.DidNotReceive().HasBaseImagesAsync(Arg.Any<CancellationToken>()).ConfigureAwait(false);
            }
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
    /// Create a bUnit test context wired up with the services required to render the layout
    /// </summary>
    /// <param name="viewService">View service the layout reads</param>
    /// <param name="settings">Configuration values</param>
    /// <param name="dockerHub">Docker Hub options</param>
    /// <returns>Configured test context</returns>
    private static BunitContext CreateContext(IApplicationViewService viewService, Dictionary<string, string?> settings, DockerHubOptions dockerHub)
    {
        var testContext = BlazorTestContextFactory.Create();

        testContext.Services.AddSingleton(viewService);
        testContext.Services.AddSingleton(new DashboardRefreshState());
        testContext.Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        testContext.Services.AddSingleton(Options.Create(new DockerUpdateGuardOptions
                                                         {
                                                             DockerHub = dockerHub
                                                         }));
        testContext.Services.AddSingleton(Substitute.For<IBrowserViewportService>());
        testContext.Services.AddSingleton(new ResourceAssetCollection([]));

        return testContext;
    }

    #endregion // Methods
}