using Bunit;

using DockerUpdateGuard.Tests.Helper;

using MudBlazor;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="FocusRecordingJSRuntime"/>
/// </summary>
[TestClass]
public class FocusRecordingJSRuntimeTests
{
    #region Methods

    /// <summary>
    /// Verify the focus recorder forwards a framework focus call and records the element and the markup at that moment, so the focus tests ask for what it can deliver
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task FocusRecordingJSRuntimeRecordsFrameworkFocusCall()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var recorder = testContext.AddFocusRecorder();
            var button = testContext.Render<MudIconButton>(parameters => parameters.Add(item => item.Icon, Icons.Material.Filled.Menu));

            recorder.MarkupReader = () => button.Markup;

            await button.Instance.FocusAsync().ConfigureAwait(false);

            testContext.JSInterop.VerifyFocusAsyncInvoke(1, "The call must reach the bUnit runtime");

            var request = recorder.Requests.Single();

            Assert.AreEqual(button.Find("button").GetAttribute("blazor:elementReference"), request.ElementId, "The recorder must record the element reference id of the focused button");
            Assert.Contains("mud-icon-button", request.Markup, "The recorder must record the markup at the request");
        }
    }

    #endregion // Methods
}