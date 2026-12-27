using Bunit;

using DockerUpdateGuard.Components.Pages;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="RuntimeContainers"/>
/// </summary>
[TestClass]
public class RuntimeContainersTests
{
    #region Properties

    /// <summary>
    /// Test context of the running test
    /// </summary>
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = null!;

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Render the page with an orchestrator and a view service of the scope they are resolved from
    /// </summary>
    /// <param name="harness">Harness of the ending page</param>
    /// <param name="logger">Logger the page writes to</param>
    /// <returns>Rendered page</returns>
    private static IRenderedComponent<RuntimeContainers> RenderEndingPage(EndingPageHarness harness, TestLogger<RuntimeContainers> logger)
    {
        var services = harness.PageContext.Services;

        services.AddSingleton<ILogger<RuntimeContainers>>(logger);
        services.AddScoped(scope =>
                           {
                               var viewService = Substitute.For<IApplicationViewService>();

                               viewService.GetRuntimeContainersAsync(Arg.Any<CancellationToken>())
                                          .Returns(_ => harness.ReadEmptyListAsync<RuntimeContainerListItemData>(scope));

                               return viewService;
                           });
        services.AddScoped(scope =>
                           {
                               var orchestrator = Substitute.For<IRuntimeContainerScanOrchestrator>();

                               orchestrator.ScanAllAsync(Arg.Any<ScanTriggerSource>(), Arg.Any<CancellationToken>())
                                           .Returns(call => harness.ScanAsync(scope,
                                                                              new ScanRun
                                                                              {
                                                                                  Type = ScanRunType.RuntimeContainer,
                                                                                  TriggerSource = call.Arg<ScanTriggerSource>(),
                                                                              },
                                                                              call.Arg<CancellationToken>()));

                               return orchestrator;
                           });

        return harness.PageContext.Render<RuntimeContainers>();
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify a failed update check shows a fixed reason instead of the exception message and logs the exception
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task RuntimeContainersFailedUpdateCheckShowsFixedReasonAndLogsAsync()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();
            var orchestrator = Substitute.For<IRuntimeContainerScanOrchestrator>();
            var logger = new TestLogger<RuntimeContainers>();
            var exception = new InvalidOperationException("connection to db.internal.test:5432 refused");

            viewService.GetRuntimeContainersAsync(Arg.Any<CancellationToken>())
                       .Returns([]);
            orchestrator.ScanAllAsync(Arg.Any<ScanTriggerSource>(), Arg.Any<CancellationToken>())
                        .Returns(Task.FromException(exception));

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(orchestrator);
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton<ILogger<RuntimeContainers>>(logger);

            var component = testContext.Render<RuntimeContainers>();

            await component.Find("button").ClickAsync().ConfigureAwait(false);

            UserActionFailureAssert.AssertShown(component.Markup, "Update check failed: unexpected error", "db.internal.test", "refused");
            UserActionFailureAssert.AssertLogged(logger, "UpdateCheck", exception);
        }
    }

    /// <summary>
    /// Verify a failed first load shows the fixed error alert in place of the skeleton and logs the failure once
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task RuntimeContainersLoadFailureShowsFixedErrorAndLogs()
    {
        var exception = new InvalidOperationException("secret text");
        var logger = new TestLogger<RuntimeContainers>();
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetRuntimeContainersAsync(Arg.Any<CancellationToken>())
                       .Returns(Task.FromException<IReadOnlyList<RuntimeContainerListItemData>>(exception));

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(Substitute.For<IRuntimeContainerScanOrchestrator>());
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton<ILogger<RuntimeContainers>>(logger);

            var page = testContext.Render<RuntimeContainers>();

            await DetailPageAssert.AssertLoadErrorAsync(page, "Loading the containers failed: unexpected error", "secret text").ConfigureAwait(false);
            DetailPageAssert.AssertLoadLoggedOnce(logger, "LoadRuntimeContainers", exception);
        }
    }

    /// <summary>
    /// Verify a succeeding update check after a failed first load replaces the load alert with the container list
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task RuntimeContainersSuccessfulUpdateCheckAfterLoadFailureShowsList()
    {
        var exception = new InvalidOperationException("secret text");
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();
            var orchestrator = Substitute.For<IRuntimeContainerScanOrchestrator>();

            viewService.GetRuntimeContainersAsync(Arg.Any<CancellationToken>())
                       .Returns(Task.FromException<IReadOnlyList<RuntimeContainerListItemData>>(exception),
                                Task.FromResult<IReadOnlyList<RuntimeContainerListItemData>>([
                                                                                                 new RuntimeContainerListItemData
                                                                                                 {
                                                                                                     DockerInstanceId = Guid.NewGuid(),
                                                                                                     ContainerId = "container-a",
                                                                                                     ContainerName = "reloaded-container",
                                                                                                     DockerInstanceName = "Production",
                                                                                                     UpdateState = "Up to date",
                                                                                                 },
                                                                                             ]));

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(orchestrator);
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton<ILogger<RuntimeContainers>>(new TestLogger<RuntimeContainers>());

            var page = testContext.Render<RuntimeContainers>();

            await DetailPageAssert.AssertLoadErrorAsync(page, "Loading the containers failed: unexpected error", "secret text").ConfigureAwait(false);

            await page.Find("button").ClickAsync().ConfigureAwait(false);
            await page.WaitForAssertionAsync(() => Assert.Contains("reloaded-container", page.Markup, "The reload after the update check must show the container row"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            Assert.IsEmpty(page.FindAll(".mud-alert"), "The list must replace the load alert");
        }
    }

    /// <summary>
    /// Verify a running update check disables the header button and shows the progress text, and both revert afterwards
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task RuntimeContainersRunningUpdateCheckDisablesButtonWithProgress()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();
            var orchestrator = Substitute.For<IRuntimeContainerScanOrchestrator>();
            var gate = new TaskCompletionSource();

            viewService.GetRuntimeContainersAsync(Arg.Any<CancellationToken>())
                       .Returns([]);
            orchestrator.ScanAllAsync(Arg.Any<ScanTriggerSource>(), Arg.Any<CancellationToken>())
                        .Returns(gate.Task);

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(orchestrator);
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton<ILogger<RuntimeContainers>>(new TestLogger<RuntimeContainers>());

            var page = testContext.Render<RuntimeContainers>();
            var click = page.Find("div.dug-page-header__actions button").ClickAsync();

            await page.WaitForAssertionAsync(() =>
                                             {
                                                 var button = page.Find("div.dug-page-header__actions button");

                                                 Assert.IsTrue(button.HasAttribute("disabled"), "The button must be disabled while the update check runs");
                                                 Assert.Contains("Checking image updates...", button.TextContent, "The button must show the progress text");
                                                 Assert.IsNotEmpty(button.QuerySelectorAll(".mud-progress-circular"), "The button must show the progress indicator");
                                             },
                                             TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            gate.SetResult();
            await click.ConfigureAwait(false);

            await page.WaitForAssertionAsync(() =>
                                             {
                                                 var button = page.Find("div.dug-page-header__actions button");

                                                 Assert.IsFalse(button.HasAttribute("disabled"), "The button must be enabled again after the update check");
                                                 Assert.AreEqual("Check image updates", button.TextContent.Trim(), "The button text must revert");
                                             },
                                             TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify a manual vulnerability rescan in a row reloads the list and notifies the dashboard once
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    public async Task RuntimeContainersRescanReloadsListAndNotifiesDashboardAsync()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();
            var refreshState = new DashboardRefreshState();
            var notifications = 0;

            refreshState.Changed += () => notifications++;
            viewService.GetRuntimeContainersAsync(Arg.Any<CancellationToken>())
                       .Returns(CreateSingleContainerList("before-rescan"),
                                CreateSingleContainerList("after-rescan"));

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(Substitute.For<IRuntimeContainerScanOrchestrator>());
            testContext.Services.AddSingleton(Substitute.For<IVulnerabilityEnrichmentService>());
            testContext.Services.AddSingleton(refreshState);
            testContext.Services.AddSingleton<ILogger<RuntimeContainers>>(new TestLogger<RuntimeContainers>());

            var page = testContext.Render<RuntimeContainers>();

            Assert.Contains("before-rescan", page.Markup, "The first load must show the initial container");

            await page.Find("button[aria-label='Rescan vulnerabilities']").ClickAsync().ConfigureAwait(false);
            await page.WaitForAssertionAsync(() => Assert.Contains("after-rescan", page.Markup, "The rescan must reload the list"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            Assert.AreEqual(1, notifications, "The rescan must notify the dashboard exactly once");
            Assert.DoesNotContain("before-rescan", page.Markup, "The reloaded list must replace the old one");
        }
    }

    /// <summary>
    /// Verify a signed-in user without the role for container actions runs the update check
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task RuntimeContainersWithoutRoleRunsUpdateCheckAsync()
    {
        var logger = new TestLogger<RuntimeContainers>();
        var viewService = Substitute.For<IApplicationViewService>();
        var orchestrator = Substitute.For<IRuntimeContainerScanOrchestrator>();
        var testContext = BlazorTestContextFactory.Create();

        viewService.GetRuntimeContainersAsync(Arg.Any<CancellationToken>())
                   .Returns(CreateSingleContainerList("before-check"), CreateSingleContainerList("after-check"));

        await using (testContext)
        {
            testContext.AddSignedInUser(SignedInUserFactory.Create("alice"));
            testContext.Services.AddSingleton<ILogger<RuntimeContainers>>(logger);
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton(orchestrator);
            testContext.Services.AddSingleton(viewService);

            var page = testContext.Render<RuntimeContainers>();

            await page.Find("div.dug-page-header__actions button").ClickAsync().ConfigureAwait(false);
            await page.WaitForAssertionAsync(() => Assert.Contains("after-check", page.Markup, "The update check must reload the list"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
            await orchestrator.Received(1).ScanAllAsync(ScanTriggerSource.Manual, Arg.Any<CancellationToken>()).ConfigureAwait(false);

            Assert.IsEmpty(logger.Entries, "The update check must not fail without the role");
        }
    }

    /// <summary>
    /// Verify an update check whose page ends first stores its result and logs nothing about the missing page
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC17")]
    public async Task RuntimeContainersScanCompletesAfterPageEndedWithoutErrorAsync()
    {
        var logger = new TestLogger<RuntimeContainers>();
        var harness = new EndingPageHarness(null, TestContext.CancellationToken);

        await using (harness)
        {
            var page = RenderEndingPage(harness, logger);

            await harness.EndPageDuringScanAsync(page.Find("div.dug-page-header__actions button").ClickAsync());

            var scanRun = await harness.AssertSingleRunAsync(ScanRunStatus.Succeeded);

            Assert.AreEqual(ScanRunType.RuntimeContainer, scanRun.Type, "The stored run must be the update check");
            Assert.IsEmpty(logger.Entries, "The missing page must leave no log entry");
            Assert.AreEqual(1, harness.DashboardNotifications, "Open dashboards must be told about the result once");
        }
    }

    /// <summary>
    /// Verify an update check that fails after its page ended logs its own failure once and nothing about the missing page
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC17")]
    public async Task RuntimeContainersFailedScanAfterPageEndedIsLoggedAsync()
    {
        var exception = new InvalidOperationException("scan failed after the page ended");
        var logger = new TestLogger<RuntimeContainers>();
        var harness = new EndingPageHarness(exception, TestContext.CancellationToken);

        await using (harness)
        {
            var page = RenderEndingPage(harness, logger);

            await harness.EndPageDuringScanAsync(page.Find("div.dug-page-header__actions button").ClickAsync());
            await harness.AssertSingleRunAsync(ScanRunStatus.Failed);

            UserActionFailureAssert.AssertLogged(logger, "UpdateCheck", exception);
        }
    }

    /// <summary>
    /// Create a one-container list as the view service returns it
    /// </summary>
    /// <param name="name">Container name</param>
    /// <returns>Task with the list</returns>
    private static Task<IReadOnlyList<RuntimeContainerListItemData>> CreateSingleContainerList(string name)
    {
        IReadOnlyList<RuntimeContainerListItemData> list = [
                                                               new RuntimeContainerListItemData
                                                               {
                                                                   DockerInstanceId = Guid.NewGuid(),
                                                                   ContainerId = $"id-{name}",
                                                                   ContainerName = name,
                                                                   DockerInstanceName = "Production",
                                                                   ImageVersionId = Guid.NewGuid(),
                                                                   UpdateState = "Up to date",
                                                               },
                                                           ];

        return Task.FromResult(list);
    }

    #endregion // Methods
}