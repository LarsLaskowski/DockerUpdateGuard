using Bunit;

using DockerUpdateGuard.Components.Layout;
using DockerUpdateGuard.SignIn;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="UserMenu"/>
/// </summary>
[TestClass]
public class UserMenuTests
{
    #region Methods

    /// <summary>
    /// Verify the name is shown as text with the full name as tooltip, followed by a form that sends the sign-out with the anti-forgery token and without a script
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    public async Task UserMenuRendersEncodedNameWithTooltipAndSignOutForm()
    {
        const string userName = "<b id=\"injected\">alice</b> & \"a very long name that does not fit into the header\"";

        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            testContext.Services.AddSingleton<AntiforgeryStateProvider>(new StubAntiforgeryStateProvider());

            var component = testContext.Render<UserMenu>(parameters => parameters.Add(menu => menu.UserName, userName));
            var name = component.Find(".app-user__name");
            var form = component.Find("form");
            var button = component.Find("form button");
            var token = component.Find($"form input[name=\"{SignInHarness.FormTokenField}\"]");

            Assert.AreEqual(userName, name.TextContent.Trim(), "The name must be shown as text");
            Assert.AreEqual(userName, name.GetAttribute("title"), "The tooltip must hold the full name");
            Assert.IsEmpty(component.FindAll("#injected"), "Markup in a name must not become an element");
            Assert.AreEqual("post", form.GetAttribute("method"), true, "A sign-out changes state, so it must be a POST");
            Assert.AreEqual(SignInDefaults.SignOutPath, form.GetAttribute("action"), "The form must go to the sign-out");
            Assert.IsFalse(form.HasAttribute("blazor:onsubmit"), "The browser must send the form itself, since a script cannot follow the redirect to the provider");
            Assert.IsFalse(form.HasAttribute("data-enhance"), "The framework's script must not take the form over");
            Assert.AreEqual("Sign out", button.TextContent.Trim(), "The button must be named");
            Assert.AreEqual("submit", button.GetAttribute("type") ?? "submit", "The button must send the form");
            Assert.AreEqual(StubAntiforgeryStateProvider.TokenValue, token.GetAttribute("value"), "Without the token the sign-out is refused");
        }
    }

    #endregion // Methods
}