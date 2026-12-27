using DockerUpdateGuard.SignIn;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="SignInSessionMonitor"/>
/// </summary>
[TestClass]
public class SignInSessionMonitorTests
{
    #region Methods

    /// <summary>
    /// Verify the end of a session reaches every page of that session and no page of another one
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void SignInSessionMonitorEndTellsAllPagesOfThatSessionOnly()
    {
        var monitor = new SignInSessionMonitor();
        var told = new List<string>();

        using (monitor.Watch("first", () => told.Add("first tab")))
            using (monitor.Watch("first", () => told.Add("second tab")))
                using (monitor.Watch("second", () => told.Add("other session")))
                {
                    monitor.End("first");
                }

        told.Sort(StringComparer.Ordinal);

        Assert.AreSequenceEqual(["first tab", "second tab"], told, "Exactly the open pages of the ended session must be told");
    }

    /// <summary>
    /// Verify a closed page is not told any more
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void SignInSessionMonitorDisposedWatchIsNotTold()
    {
        var monitor = new SignInSessionMonitor();
        var told = 0;

        monitor.Watch("first", () => told++).Dispose();
        monitor.End("first");

        Assert.AreEqual(0, told, "A page that is gone must not be called back");
    }

    #endregion // Methods
}