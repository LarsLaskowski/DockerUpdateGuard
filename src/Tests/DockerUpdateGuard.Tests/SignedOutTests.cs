using Bunit;

using DockerUpdateGuard.Components.Pages;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="SignedOut"/>
/// </summary>
[TestClass]
public class SignedOutTests
{
    #region Methods

    /// <summary>
    /// Verify the page confirms the sign-out and offers a sign-in the browser loads anew, while the sign-in is on
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task SignedOutEnabledShowsTextAndSignInLink()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var authenticationState = Task.FromResult(new AuthenticationState(new()));

            var component = testContext.Render<SignedOut>(parameters => parameters.AddCascadingValue(authenticationState));
            var link = component.Find("a");

            Assert.Contains("You are signed out of DockerUpdateGuard. You may still be signed in at your identity provider.",
                            component.Markup,
                            "The page must say what has ended and what may go on");
            Assert.AreEqual("Sign in", link.TextContent.Trim(), "The page must offer the way back");
            Assert.AreEqual("/", link.GetAttribute("href"), "The sign-in must start at the dashboard");
            Assert.AreEqual("false", link.GetAttribute("data-enhance-nav"), "A script cannot follow the redirect to the provider");
        }
    }

    /// <summary>
    /// Verify the page does not exist while the sign-in is off
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task SignedOutDisabledIsNotFound()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var notFoundCount = 0;

            testContext.Services.GetRequiredService<NavigationManager>().OnNotFound += (_, _) => notFoundCount++;

            var component = testContext.Render<SignedOut>();

            Assert.AreEqual(1, notFoundCount, "The router must show its page for unknown addresses");
            Assert.DoesNotContain("signed out", component.Markup, "Nobody was signed in, so nothing may be confirmed");
        }
    }

    #endregion // Methods
}