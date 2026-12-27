using System.Security.Claims;

using DockerUpdateGuard.SignIn;
using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="CircuitSession"/>
/// </summary>
[TestClass]
public class CircuitSessionTests
{
    #region Constants

    /// <summary>
    /// Name of the user of the tests
    /// </summary>
    private const string UserName = "alice";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Lifetime of the sessions
    /// </summary>
    private static readonly TimeSpan _lifetime = TimeSpan.FromMinutes(10);

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Test context providing information about and functionality for the current test run
    /// </summary>
    public TestContext TestContext { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Verify a page nobody touches ends within a minute after its session has expired, a page in use with its first input, and neither earlier nor by a failing database
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task CircuitSessionExpiredSessionEndsWithinOneMinute()
    {
        using (var harness = new OpenPageHarness(TestContext.CancellationToken))
        {
            var (_, user) = await harness.SignInAsync(UserName, _lifetime);

            // The checks of the pages, every 30 s, do not meet the expiry: the last one before it is 23 s early
            harness.Clock.Advance(TimeSpan.FromSeconds(7));

            var idlePage = await harness.OpenPageAsync(user);
            var usedPage = await harness.OpenPageAsync(user);

            harness.SessionDatabase.Fault = SessionDatabaseFault.ReadFails;
            harness.Clock.Advance(TimeSpan.FromSeconds(592));

            Assert.IsFalse(idlePage.Session.IsEnded, "One second before the expiry the page must go on, also while the database fails");
            Assert.IsTrue(await usedPage.SendInputAsync(), "The page must react as long as the session is valid");

            harness.Clock.Advance(TimeSpan.FromSeconds(2));

            Assert.IsFalse(await usedPage.SendInputAsync(), "An input after the expiry must not wait for the next check");
            Assert.IsTrue(usedPage.Session.IsEnded, "An input after the expiry must end the page");

            harness.Clock.Advance(TimeSpan.FromSeconds(59));

            Assert.IsTrue(idlePage.Session.IsEnded, "The server must end the page within a minute although the browser sends nothing");
            Assert.AreEqual(1, idlePage.EndedCount, "The end must be reported once");
            Assert.AreEqual(1, usedPage.EndedCount, "The end must be reported once");
        }
    }

    /// <summary>
    /// Verify a sign-out ends every open page of the session at once, which then drops its input, and no other page
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task CircuitSessionSignedOutSessionEndsAndDropsInput()
    {
        using (var harness = new OpenPageHarness(TestContext.CancellationToken))
        {
            var (key, user) = await harness.SignInAsync(UserName, _lifetime);
            var (_, otherUser) = await harness.SignInAsync("bob", _lifetime);

            var page = await harness.OpenPageAsync(user);
            var closedPage = await harness.OpenPageAsync(user);
            var otherPage = await harness.OpenPageAsync(otherUser);

            Assert.AreEqual(key, page.Session.SessionKey, "The page must be bound to the session it was opened under");
            Assert.IsTrue(await page.SendInputAsync(), "The page must react before the sign-out");

            closedPage.Dispose();
            await harness.Store.RemoveAsync(key);
            await harness.Store.RemoveAsync(key);

            Assert.IsTrue(page.Session.IsEnded, "The sign-out in another tab must end the page");
            Assert.IsFalse(await page.SendInputAsync(), "An ended page must react to nothing");
            Assert.AreEqual(1, page.EndedCount, "The end must be reported once, also after a second sign-out");
            Assert.AreEqual(0, closedPage.EndedCount, "A page that is gone must not be called back");
            Assert.IsFalse(otherPage.Session.IsEnded, "The page of another session must go on");
            Assert.IsTrue(await otherPage.SendInputAsync(), "The page of another session must still react");
        }
    }

    /// <summary>
    /// Verify a lost connection may come back while the session is valid, and is refused once the page has ended
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task CircuitSessionReconnectAfterEndIsRefused()
    {
        using (var harness = new OpenPageHarness(TestContext.CancellationToken))
        {
            var (key, user) = await harness.SignInAsync(UserName, _lifetime);

            var page = await harness.OpenPageAsync(user);

            await page.ConnectAsync();
            await harness.Store.RemoveAsync(key);

            await Assert.ThrowsAsync<Exception>(page.ConnectAsync, "Only a failure makes the platform terminate the page and refuse the connection");
        }
    }

    /// <summary>
    /// Verify a reconnect under another session, or under none, ends the page, and one under the same session does not
    /// </summary>
    /// <param name="isSignedIn">Has the browser a newer session?</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task CircuitSessionUserOfOtherSessionEndsPage(bool isSignedIn)
    {
        using (var harness = new OpenPageHarness(TestContext.CancellationToken))
        {
            var (_, user) = await harness.SignInAsync(UserName, _lifetime);

            // The same user again: the session counts, not the name
            var (_, newerUser) = await harness.SignInAsync(UserName, _lifetime);

            var page = await harness.OpenPageAsync(user);

            page.ChangeUser(new ClaimsPrincipal(user.Identities));

            Assert.IsFalse(page.Session.IsEnded, "A reconnect under the page's own session must not end it");

            page.ChangeUser(isSignedIn ? newerUser : new ClaimsPrincipal(new ClaimsIdentity()));

            Assert.IsTrue(page.Session.IsEnded, "A page must not go on under another session than its own");
            Assert.AreEqual(1, page.EndedCount, "The layout must learn that the page has ended");
            Assert.IsFalse(await page.SendInputAsync(), "An ended page must react to nothing");
        }
    }

    /// <summary>
    /// Verify a page whose user carries no session key ends while it opens, whether the user is anonymous or authenticated by something else
    /// </summary>
    /// <param name="authenticationType">Authentication type of the user, null for an anonymous one</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow(null)]
    [DataRow("provider")]
    public async Task CircuitSessionUserWithoutSessionKeyEndsPage(string? authenticationType)
    {
        using (var harness = new OpenPageHarness(TestContext.CancellationToken))
        {
            var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("preferred_username", UserName)], authenticationType));
            var page = harness.CreatePage(user);

            await page.OpenAsync();

            Assert.IsNull(page.Session.SessionKey, "The page must not be bound to a session its user does not carry");
            Assert.IsTrue(page.Session.IsEnded, "Without a session nothing could ever end the page, so it must not start");
            Assert.AreEqual(1, page.EndedCount, "The layout must learn that the page has ended");
            Assert.IsFalse(await page.SendInputAsync(), "An ended page must react to nothing");
            await Assert.ThrowsAsync<InvalidOperationException>(page.ConnectAsync, "The connection of an ended page must be refused");
        }
    }

    /// <summary>
    /// Verify a page ends when its session was signed out between the page request and the moment the page starts to watch the session
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    public async Task CircuitSessionSignOutBeforeRegistrationEndsPage()
    {
        using (var harness = new OpenPageHarness(TestContext.CancellationToken))
        {
            var (key, user) = await harness.SignInAsync(UserName, _lifetime);

            var page = harness.CreatePage(user);

            await harness.Store.RemoveAsync(key);
            await page.OpenAsync();

            Assert.IsTrue(page.Session.IsEnded, "Nobody tells the page about a sign-out that came first, so it must look itself");
            Assert.IsFalse(await page.SendInputAsync(), "An ended page must react to nothing");
        }
    }

    /// <summary>
    /// Verify a page ends when its session cannot be read while it opens, since its expiry is unknown then
    /// </summary>
    /// <param name="faultName">Fault of the database</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow(nameof(SessionDatabaseFault.ReadFails))]
    [DataRow(nameof(SessionDatabaseFault.ReadHangs))]
    public async Task CircuitSessionUnreadableSessionEndsPage(string faultName)
    {
        using (var harness = new OpenPageHarness(TestContext.CancellationToken))
        {
            var (_, user) = await harness.SignInAsync(UserName, _lifetime);

            var page = harness.CreatePage(user);

            harness.SessionDatabase.Fault = Enum.Parse<SessionDatabaseFault>(faultName);

            var opening = page.OpenAsync();

            await Task.WhenAny(harness.SessionDatabase.Stalled, opening);
            await harness.Clock.CompleteWithinAsync(opening.ContinueWith(task => task.IsCompletedSuccessfully,
                                                                         TestContext.CancellationToken,
                                                                         TaskContinuationOptions.None,
                                                                         TaskScheduler.Default),
                                                    TimeSpan.FromSeconds(5));

            Assert.IsTrue(page.Session.IsEnded, "A page without a known expiry could stay open forever");
            Assert.IsFalse(await page.SendInputAsync(), "An ended page must react to nothing");
        }
    }

    #endregion // Methods
}