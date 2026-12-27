using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

using MudBlazor;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="ObservedImageStateControl"/>
/// </summary>
[TestClass]
public class ObservedImageStateControlTests
{
    #region Constants

    /// <summary>
    /// Image name that would be markup if it were not encoded
    /// </summary>
    private const string MarkupName = "<b>x</b>";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Image identifier of the tests
    /// </summary>
    private static readonly Guid _imageId = Guid.Parse("22222222-3333-4444-5555-666666666666");

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Context for the tests
    /// </summary>
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Verify delete asks first with the text of the image's source, and a confirmed delete runs and reports success
    /// </summary>
    /// <param name="isOwnImage">Whether the image is an own image</param>
    /// <param name="expectedText">Expected dialog text</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC14")]
    [DataRow(false, "Delete 'web'? Its scan history stays, findings are deactivated. This cannot be undone.")]
    [DataRow(true, "Delete 'web'? It will be ignored by the Docker Hub account discovery until you restore it.")]
    public async Task ObservedImageStateControlDeleteConfirmsWithTextOfSource(bool isOwnImage, string expectedText)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var harness = Render(testContext, "web", ObservedImageStateReason.None, isOwnImage);

            await ObservedImageActionAssert.ClickAsync(harness.Control, "Delete web").ConfigureAwait(false);
            await ObservedImageActionAssert.WaitForDialogAsync(harness.Dialogs).ConfigureAwait(false);

            var buttons = harness.Dialogs.FindAll(".mud-dialog button").Select(button => button.TextContent.Trim()).ToList();

            Assert.AreEqual("Delete image?", harness.Dialogs.Find(".mud-dialog-title").TextContent.Trim(), "The dialog must carry the title");
            Assert.Contains(expectedText, harness.Dialogs.Find(".mud-dialog-content").TextContent, "The dialog must carry the text of the image's source");
            Assert.Contains("Delete", buttons, "The dialog must offer Delete");
            Assert.Contains("Cancel", buttons, "The dialog must offer Cancel");
            Assert.IsEmpty(harness.ManagementService.ReceivedCalls(), "Nothing may run before the confirmation");

            await ObservedImageActionAssert.AnswerDialogAsync(harness.Dialogs, "Delete").ConfigureAwait(false);
            await WaitForCompletionAsync(harness.Completion).ConfigureAwait(false);

            Assert.HasCount(1, harness.Results, "The outcome must be reported");
            await harness.ManagementService.Received(1).DeleteAsync(_imageId, Arg.Any<CancellationToken>()).ConfigureAwait(false);
            Assert.AreEqual(ObservedImageAction.Delete, harness.Results[0].Action, "The outcome must name the action");
            Assert.IsNull(harness.Results[0].ErrorMessage, "A successful action must report no error");
        }
    }

    /// <summary>
    /// Verify a cancelled delete runs nothing and raises nothing
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC14")]
    public async Task ObservedImageStateControlDeleteCancelledRunsNothing()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var harness = Render(testContext, "web", ObservedImageStateReason.None, false);

            await ObservedImageActionAssert.ClickAsync(harness.Control, "Delete web").ConfigureAwait(false);
            await ObservedImageActionAssert.AnswerDialogAsync(harness.Dialogs, "Cancel").ConfigureAwait(false);
            await harness.Dialogs.WaitForAssertionAsync(() => Assert.IsEmpty(harness.Dialogs.FindAll(".mud-dialog"), "Cancel must close the dialog"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            Assert.IsEmpty(harness.ManagementService.ReceivedCalls(), "A cancelled delete must run nothing");
            Assert.IsEmpty(harness.Results, "A cancelled delete must report nothing");
            Assert.IsEmpty(harness.BusyStates, "The open dialog is not part of the busy time");
        }
    }

    /// <summary>
    /// Verify disabling runs without a dialog, raises the busy state around it and shows a snackbar
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC14")]
    public async Task ObservedImageStateControlDisableShowsSnackbar()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var harness = Render(testContext, "web", ObservedImageStateReason.None, false);

            await ObservedImageActionAssert.ClickAsync(harness.Control, "Disable web").ConfigureAwait(false);
            await harness.Snackbars.WaitForAssertionAsync(() => Assert.Contains("'web' is disabled and will no longer be scanned", string.Concat(harness.Snackbars.Nodes.Select(node => node.TextContent)), "The snackbar must confirm the disable"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
            await WaitForCompletionAsync(harness.Completion).ConfigureAwait(false);

            await harness.ManagementService.Received(1).DisableAsync(_imageId, Arg.Any<CancellationToken>()).ConfigureAwait(false);
            Assert.AreSequenceEqual([true, false], harness.BusyStates, "The action must be framed by the busy state");
            Assert.AreEqual(ObservedImageAction.Disable, harness.Results.Single().Action, "The outcome must name the action");
        }
    }

    /// <summary>
    /// Verify the name is rendered as text in the delete dialog
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC14")]
    public async Task ObservedImageStateControlDeleteDialogEncodesName()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var harness = Render(testContext, MarkupName, ObservedImageStateReason.None, false);

            await ObservedImageActionAssert.ClickAsync(harness.Control, $"Delete {MarkupName}").ConfigureAwait(false);
            await ObservedImageActionAssert.WaitForDialogAsync(harness.Dialogs).ConfigureAwait(false);

            Assert.Contains($"Delete '{MarkupName}'?", harness.Dialogs.Find(".mud-dialog-content").TextContent, "The name must be shown as it is");
            Assert.IsEmpty(harness.Dialogs.FindAll("b"), "The name must not become markup");
        }
    }

    /// <summary>
    /// Verify the name is rendered as text in the snackbar
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC14")]
    public async Task ObservedImageStateControlSnackbarEncodesName()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var harness = Render(testContext, MarkupName, ObservedImageStateReason.None, false);

            await ObservedImageActionAssert.ClickAsync(harness.Control, $"Disable {MarkupName}").ConfigureAwait(false);
            await harness.Snackbars.WaitForAssertionAsync(() => Assert.Contains($"'{MarkupName}' is disabled", string.Concat(harness.Snackbars.Nodes.Select(node => node.TextContent)), "The name must be shown as it is"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            Assert.IsEmpty(harness.Snackbars.FindAll("b"), "The name must not become markup");
        }
    }

    /// <summary>
    /// Verify a failed action reports the action's prefix with a fixed reason, never the exception text, and ends the busy state
    /// </summary>
    /// <param name="action">Action</param>
    /// <param name="stateReason">State that offers the action</param>
    /// <param name="buttonName">Accessible name of the button</param>
    /// <param name="isReportable">Whether the failure carries a message meant for the user</param>
    /// <param name="expectedMessage">Expected message</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC14")]
    [DataRow(ObservedImageAction.Disable, ObservedImageStateReason.None, "Disable web", false, "Disabling the image failed: unexpected error")]
    [DataRow(ObservedImageAction.Enable, ObservedImageStateReason.DisabledByUser, "Enable web", false, "Enabling the image failed: unexpected error")]
    [DataRow(ObservedImageAction.Enable, ObservedImageStateReason.MissingFromAccount, "Enable web", true, "Enabling the image failed: The observed image does not exist")]
    [DataRow(ObservedImageAction.Delete, ObservedImageStateReason.None, "Delete web", false, "Deleting the image failed: unexpected error")]
    [DataRow(ObservedImageAction.Restore, ObservedImageStateReason.Ignored, "Restore web", false, "Restoring the image failed: unexpected error")]
    public async Task ObservedImageStateControlFailureReportsFixedReason(ObservedImageAction action, ObservedImageStateReason stateReason, string buttonName, bool isReportable, string expectedMessage)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var harness = Render(testContext, "web", stateReason, false);
            var exception = isReportable
                                ? (Exception)new ReportableException("The observed image does not exist")
                                : new InvalidOperationException("secret text");

            ConfigureFailure(harness.ManagementService, exception);

            await RunActionAsync(harness.Control, harness.Dialogs, action, buttonName).ConfigureAwait(false);
            await WaitForCompletionAsync(harness.Completion).ConfigureAwait(false);

            Assert.AreSequenceEqual([true, false], harness.BusyStates, "The busy state must end after a failure");

            var result = harness.Results.Single();

            Assert.AreEqual(action, result.Action, "The outcome must name the action");
            Assert.AreEqual(expectedMessage, result.ErrorMessage, "The message must be the prefix and a fixed reason");

            if (stateReason == ObservedImageStateReason.Ignored)
            {
                Assert.HasCount(1, ObservedImageActionAssert.FindStateButtons(harness.Control), "An ignored image offers Restore only");
            }
        }
    }

    /// <summary>
    /// Verify a signed-in user without the role for container actions runs every state action
    /// </summary>
    /// <param name="action">Action</param>
    /// <param name="stateReason">State that offers the action</param>
    /// <param name="buttonName">Accessible name of the button</param>
    /// <param name="expectedMethod">Expected method of the management service</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [DataRow(ObservedImageAction.Disable, ObservedImageStateReason.None, "Disable web", nameof(IObservedImageManagementService.DisableAsync))]
    [DataRow(ObservedImageAction.Enable, ObservedImageStateReason.DisabledByUser, "Enable web", nameof(IObservedImageManagementService.EnableAsync))]
    [DataRow(ObservedImageAction.Delete, ObservedImageStateReason.None, "Delete web", nameof(IObservedImageManagementService.DeleteAsync))]
    [DataRow(ObservedImageAction.Restore, ObservedImageStateReason.Ignored, "Restore web", nameof(IObservedImageManagementService.RestoreAsync))]
    public async Task ObservedImageStateControlWithoutRoleRunsActionAsync(ObservedImageAction action, ObservedImageStateReason stateReason, string buttonName, string expectedMethod)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            testContext.AddSignedInUser(SignedInUserFactory.Create("alice"));

            var harness = Render(testContext, "web", stateReason, false);

            await RunActionAsync(harness.Control, harness.Dialogs, action, buttonName).ConfigureAwait(false);
            await WaitForCompletionAsync(harness.Completion).ConfigureAwait(false);

            var call = Assert.ContainsSingle(harness.ManagementService.ReceivedCalls(), "The action must run once");

            Assert.AreEqual(expectedMethod, call.GetMethodInfo().Name, "The clicked action must be the one that runs");
            Assert.IsNull(harness.Results.Single().ErrorMessage, "The action must not fail without the role");
        }
    }

    /// <summary>
    /// Wait until the action has ended its busy state, whether or not the control renders again
    /// </summary>
    /// <param name="completion">Completion signal of the harness</param>
    /// <returns>Task</returns>
    private Task WaitForCompletionAsync(Task completion)
    {
        return completion.WaitAsync(TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds), TestContext.CancellationToken);
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Click the button of an action and confirm the dialog of a delete
    /// </summary>
    /// <param name="control">Rendered control</param>
    /// <param name="dialogs">Dialog provider</param>
    /// <param name="action">Action</param>
    /// <param name="buttonName">Accessible name of the button</param>
    /// <returns>Task</returns>
    private static async Task RunActionAsync(IRenderedComponent<ObservedImageStateControl> control,
                                             IRenderedComponent<MudDialogProvider> dialogs,
                                             ObservedImageAction action,
                                             string buttonName)
    {
        await ObservedImageActionAssert.ClickAsync(control, buttonName).ConfigureAwait(false);

        if (action == ObservedImageAction.Delete)
        {
            await ObservedImageActionAssert.AnswerDialogAsync(dialogs, "Delete").ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Let every action of the management service fail
    /// </summary>
    /// <param name="managementService">Management service substitute</param>
    /// <param name="exception">Failure</param>
    private static void ConfigureFailure(IObservedImageManagementService managementService, Exception exception)
    {
        managementService.DisableAsync(_imageId, Arg.Any<CancellationToken>()).Returns(Task.FromException(exception));
        managementService.EnableAsync(_imageId, Arg.Any<CancellationToken>()).Returns(Task.FromException(exception));
        managementService.DeleteAsync(_imageId, Arg.Any<CancellationToken>()).Returns(Task.FromException(exception));
        managementService.RestoreAsync(_imageId, Arg.Any<CancellationToken>()).Returns(Task.FromException(exception));
    }

    /// <summary>
    /// Render the providers and the control, recording what it raises
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="name">Image name</param>
    /// <param name="stateReason">State of the image</param>
    /// <param name="isOwnImage">Whether the image is an own image</param>
    /// <returns>Rendered parts and records</returns>
    private static (IRenderedComponent<ObservedImageStateControl> Control, IRenderedComponent<MudDialogProvider> Dialogs, IRenderedComponent<MudSnackbarProvider> Snackbars, IObservedImageManagementService ManagementService, List<bool> BusyStates, List<ObservedImageActionResult> Results, Task Completion) Render(BunitContext testContext,
                                                                                                                                                                                                                                                                                                                        string name,
                                                                                                                                                                                                                                                                                                                        ObservedImageStateReason stateReason,
                                                                                                                                                                                                                                                                                                                        bool isOwnImage)
    {
        var managementService = testContext.AddManagementService();
        var busyStates = new List<bool>();
        var results = new List<ObservedImageActionResult>();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        testContext.Services.AddSingleton(new DashboardRefreshState());

        var dialogs = testContext.Render<MudDialogProvider>();
        var snackbars = testContext.Render<MudSnackbarProvider>();
        var control = testContext.Render<ObservedImageStateControl>(parameters => parameters.Add(component => component.ObservedImageId, _imageId)
                                                                                            .Add(component => component.Name, name)
                                                                                            .Add(component => component.StateReason, stateReason)
                                                                                            .Add(component => component.IsOwnImage, isOwnImage)
                                                                                            .Add(component => component.BusyChanged, EventCallback.Factory.Create<bool>(busyStates, RecordBusyState))
                                                                                            .Add(component => component.OnFinished, EventCallback.Factory.Create<ObservedImageActionResult>(results, results.Add)));

        return (control, dialogs, snackbars, managementService, busyStates, results, completion.Task);

        void RecordBusyState(bool isBusy)
        {
            busyStates.Add(isBusy);

            if (isBusy == false)
            {
                completion.TrySetResult();
            }
        }
    }

    #endregion // Static methods
}