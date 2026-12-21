using Bunit;

using DockerUpdateGuard.Components.Layout;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Rendering tests for <see cref="ConnectionReadyMarker"/>
/// </summary>
[TestClass]
public class ConnectionReadyMarkerTests
{
    #region Constants

    /// <summary>
    /// Selector of the marker
    /// </summary>
    private const string Marker = "span.connection-ready";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify a static render, as prerendering is one, adds no marker, so the notice stays without a circuit
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task ConnectionReadyMarkerStaticRenderRendersNothing()
    {
        var serviceProvider = new ServiceCollection().BuildServiceProvider();

        await using (serviceProvider)
        {
            var renderer = new HtmlRenderer(serviceProvider, NullLoggerFactory.Instance);

            await using (renderer)
            {
                var html = await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync<ConnectionReadyMarker>()).ToHtmlString()).ConfigureAwait(false);

                Assert.AreEqual(string.Empty, html.Trim(), "A static render must not mark the page");
            }
        }
    }

    /// <summary>
    /// Verify the first interactive render marks the page with a hidden element
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task ConnectionReadyMarkerInteractiveRenderRendersHiddenMarker()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<ConnectionReadyMarker>();

            await component.WaitForAssertionAsync(() => Assert.HasCount(1, component.FindAll(Marker), "An interactive render must add the marker"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            Assert.IsTrue(component.Find(Marker).HasAttribute("hidden"), "The marker must not be shown");
        }
    }

    /// <summary>
    /// Verify a later render keeps the marker, so the notice stays hidden
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task ConnectionReadyMarkerRenderAfterFirstKeepsMarker()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<ConnectionReadyMarker>();

            component.Render();

            Assert.HasCount(1, component.FindAll(Marker), "A later render must keep the one marker");
        }
    }

    #endregion // Methods
}