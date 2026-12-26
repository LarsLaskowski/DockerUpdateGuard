using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for the rules of <c>wwwroot/app.css</c> that style the signed-in user
/// </summary>
[TestClass]
public class AppStylesheetSignInTests
{
    #region Methods

    /// <summary>
    /// Verify a long user name is cut at 140 px on one line, so the header keeps its height and its other controls
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void AppStylesheetSignInCutsLongName()
    {
        var css = StylesheetReader.ReadHostFile("wwwroot/app.css");

        var name = StylesheetReader.GetDeclarations(css, ".app-user__name");

        Assert.AreEqual("140px", name.GetValueOrDefault("max-width"), "The name must not take more room than the row leaves");
        Assert.AreEqual("hidden", name.GetValueOrDefault("overflow"), "The rest of the name must not cover the next control");
        Assert.AreEqual("ellipsis", name.GetValueOrDefault("text-overflow"), "The user must see that the name is shortened");
        Assert.AreEqual("nowrap", name.GetValueOrDefault("white-space"), "The name must not wrap, which would make the header higher");
    }

    #endregion // Methods
}