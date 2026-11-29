using Bunit;

using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using NSubstitute;

using DashboardPage = DockerUpdateGuard.Components.Pages.Dashboard;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Persistent-state tests for <see cref="DashboardPage"/>
/// </summary>
[TestClass]
public class DashboardPersistentStateTests
{
    #region Constants

    /// <summary>
    /// Persistent-state key used by the page
    /// </summary>
    private const string StateKey = "Dashboard.State";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify the page reuses the prerendered dashboard without loading it again
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task DashboardWithPersistedStateDoesNotLoadAgain()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton(Options.Create(new DockerUpdateGuardOptions()));

            var persistentState = testContext.GetPersistentComponentState();

            persistentState.Persist(StateKey,
                                    new DashboardViewData
                                    {
                                        UpdateCount = 1,
                                        Updates = [
                                                      new DashboardUpdateItemData
                                                      {
                                                          ContainerId = "restored-id",
                                                          ContainerName = "restored-container",
                                                          DockerInstanceName = "docker-a",
                                                          CurrentTag = "1.0"
                                                      }
                                                  ]
                                    });

            var component = testContext.Render<DashboardPage>();

            Assert.Contains("restored-container", component.Markup, "The page must render the dashboard restored from persistent state");
            await viewService.DidNotReceive().GetDashboardAsync(Arg.Any<CancellationToken>()).ConfigureAwait(false);
        }
    }

    #endregion // Methods
}