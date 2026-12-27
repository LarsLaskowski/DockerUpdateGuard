using Bunit;

using DockerUpdateGuard.Components.Layout;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="SessionGuard"/>
/// </summary>
[TestClass]
public class SessionGuardTests
{
    #region Properties

    /// <summary>
    /// Test context providing information about and functionality for the current test run
    /// </summary>
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; }

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Render the guard in a page that takes over the state of another one
    /// </summary>
    /// <param name="page">Page</param>
    /// <param name="state">State of the former page</param>
    /// <returns>Number of times the guard reported the end of the page</returns>
    private static async Task<int> ResumeAsync(OpenPage page, InMemoryComponentStateStore state)
    {
        var reportedCount = 0;
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            testContext.AddSignedInPage(page);

            await state.RestoreIntoAsync(testContext);

            var component = testContext.Render<SessionGuard>(parameters => parameters.Add(guard => guard.OnEnded, () => reportedCount++));

            // Whatever the guard has queued on the page's dispatcher runs before this
            await component.InvokeAsync(() =>
                                        {
                                        });
        }

        return reportedCount;
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify a page that takes over the state of another session's page ends, whether a prerender or a running page left that state, and one of the same session goes on
    /// </summary>
    /// <param name="isRunning">Was the former page running, instead of prerendered?</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow(false)]
    [DataRow(true)]
    public async Task SessionGuardStateOfOtherSessionEndsPage(bool isRunning)
    {
        using (var harness = new OpenPageHarness(TestContext.CancellationToken))
        {
            var (_, user) = await harness.SignInAsync("alice", TimeSpan.FromMinutes(10));
            var (_, otherUser) = await harness.SignInAsync("bob", TimeSpan.FromMinutes(10));

            var state = new InMemoryComponentStateStore();
            var formerPage = isRunning ? await harness.OpenPageAsync(user) : harness.CreatePage(user);
            var formerContext = BlazorTestContextFactory.Create();

            await using (formerContext)
            {
                formerContext.AddSignedInPage(formerPage);
                formerContext.SetRendererInfo(isRunning ? new RendererInfo("Server", true) : new RendererInfo("Static", false));
                formerContext.Render<SessionGuard>();

                await state.PersistFromAsync(formerContext);
            }

            var samePage = await harness.OpenPageAsync(user);
            var otherPage = await harness.OpenPageAsync(otherUser);
            var sameReportedCount = await ResumeAsync(samePage, state);
            var otherReportedCount = await ResumeAsync(otherPage, state);

            Assert.IsTrue(otherPage.Session.IsEnded, "A page with the content of another session must not go on");
            Assert.AreEqual(1, otherReportedCount, "The layout must learn once that the page has ended");
            Assert.IsFalse(samePage.Session.IsEnded, "A page of the same session must go on");
            Assert.AreEqual(0, sameReportedCount, "Nothing has ended for the page of the same session");
        }
    }

    #endregion // Methods
}