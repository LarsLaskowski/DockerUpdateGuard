using Bunit;

using DockerUpdateGuard.Components.Pages;
using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Persistent-state tests for <see cref="MyImages"/>
/// </summary>
[TestClass]
public class MyImagesPersistentStateTests
{
    #region Constants

    /// <summary>
    /// Persistent-state key used by the page
    /// </summary>
    private const string StateKey = "MyImages.List";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify the page reuses the prerendered image list without reloading from the view service
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task MyImagesRestoresFromPersistentState()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            RegisterServices(testContext, viewService);

            var persistentState = testContext.GetPersistentComponentState();

            persistentState.Persist<IReadOnlyList<ObservedImageListItemData>>(StateKey,
                                                                              [
                                                                                  new()
                                                                                  {
                                                                                      Id = Guid.NewGuid(),
                                                                                      Name = "restored-image",
                                                                                      ImageReference = "docker.io/company/api:1.0.0",
                                                                                  }
                                                                              ]);

            var component = testContext.Render<MyImages>();

            Assert.Contains("restored-image", component.Markup, "The page must render the image list restored from persistent state");
            await viewService.DidNotReceive().GetDiscoveryObservedImagesAsync(Arg.Any<CancellationToken>()).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify the page persists the loaded image list for the interactive render
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task MyImagesPersistsLoadedStateForPrerender()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetDiscoveryObservedImagesAsync(Arg.Any<CancellationToken>())
                       .Returns([
                                    new()
                                    {
                                        Id = Guid.NewGuid(),
                                        Name = "loaded-image",
                                        ImageReference = "docker.io/company/api:1.0.0",
                                    }
                                ]);

            RegisterServices(testContext, viewService);

            var persistentState = testContext.GetPersistentComponentState();

            testContext.Render<MyImages>();

            persistentState.TriggerOnPersisting();

            Assert.IsTrue(persistentState.TryTake<IReadOnlyList<ObservedImageListItemData>>(StateKey, out var persisted), "The page must persist its loaded image list");
            Assert.AreEqual("loaded-image", persisted![0].Name, "The persisted image list must match the loaded data");
        }
    }

    /// <summary>
    /// Verify the ignored images persisted by the prerender are reused by the next render without another read
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC15")]
    public async Task MyImagesPersistsIgnoredImages()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetDiscoveryObservedImagesAsync(Arg.Any<CancellationToken>())
                       .Returns([]);
            viewService.GetIgnoredObservedImagesAsync(Arg.Any<CancellationToken>())
                       .Returns([
                                    new IgnoredObservedImageData
                                    {
                                        Id = Guid.NewGuid(),
                                        Name = "ignored-image",
                                        Repository = "docker.io/company/ignored",
                                    }
                                ]);

            RegisterServices(testContext, viewService);

            var persistentState = testContext.GetPersistentComponentState();

            testContext.Render<MyImages>();

            persistentState.TriggerOnPersisting();

            var restored = testContext.Render<MyImages>();

            Assert.Contains("ignored-image", restored.Markup, "The second render must show the persisted ignored images");
            await viewService.Received(1).GetIgnoredObservedImagesAsync(Arg.Any<CancellationToken>()).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Register the services required to render the page
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="viewService">Application view service substitute</param>
    private static void RegisterServices(BunitContext testContext, IApplicationViewService viewService)
    {
        testContext.Services.AddSingleton(viewService);
        testContext.Services.AddSingleton(Options.Create(new DockerUpdateGuardOptions()));
        testContext.Services.AddSingleton(new DashboardRefreshState());
    }

    #endregion // Methods
}