using AngleSharp.Dom;

using Bunit;

using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

using MudBlazor;

using NSubstitute;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Queries and steps shared by the tests of the state buttons of observed images
/// </summary>
internal static class ObservedImageActionAssert
{
    #region Static methods

    /// <summary>
    /// Register a management service substitute for the scope of the state buttons
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <returns>Management service substitute</returns>
    public static IObservedImageManagementService AddManagementService(this BunitContext testContext)
    {
        var managementService = Substitute.For<IObservedImageManagementService>();

        testContext.Services.AddSingleton(managementService);

        return managementService;
    }

    /// <summary>
    /// Read the state buttons of an element, found by their accessible names
    /// </summary>
    /// <typeparam name="TComponent">Component type</typeparam>
    /// <param name="component">Rendered component</param>
    /// <returns>State buttons in order</returns>
    public static List<IElement> FindStateButtons<TComponent>(IRenderedComponent<TComponent> component)
        where TComponent : IComponent
    {
        return [
                   .. component.FindAll("button[aria-label]")
                               .Where(button => IsStateButtonName(button.GetAttribute("aria-label") ?? string.Empty))
               ];
    }

    /// <summary>
    /// Click the state button with an accessible name, waiting until it is rendered
    /// </summary>
    /// <typeparam name="TComponent">Component type</typeparam>
    /// <param name="component">Rendered component</param>
    /// <param name="accessibleName">Accessible name, for example <c>Disable web</c></param>
    /// <returns>Task</returns>
    public static async Task ClickAsync<TComponent>(IRenderedComponent<TComponent> component, string accessibleName)
        where TComponent : IComponent
    {
        var selector = $"button[aria-label='{accessibleName}']";

        await component.WaitForAssertionAsync(() => Assert.HasCount(1, component.FindAll(selector), $"The button '{accessibleName}' must be rendered"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
        await component.Find(selector).ClickAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Wait until the dialog is open
    /// </summary>
    /// <param name="provider">Dialog provider</param>
    /// <returns>Task</returns>
    public static async Task WaitForDialogAsync(IRenderedComponent<MudDialogProvider> provider)
    {
        await provider.WaitForAssertionAsync(() => Assert.IsNotEmpty(provider.FindAll(".mud-dialog"), "The confirmation dialog must open"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
    }

    /// <summary>
    /// Answer the open dialog with the button of a text
    /// </summary>
    /// <param name="provider">Dialog provider</param>
    /// <param name="buttonText">Button text</param>
    /// <returns>Task</returns>
    public static async Task AnswerDialogAsync(IRenderedComponent<MudDialogProvider> provider, string buttonText)
    {
        await WaitForDialogAsync(provider).ConfigureAwait(false);
        await provider.FindAll(".mud-dialog button")
                      .Single(button => button.TextContent.Trim() == buttonText)
                      .ClickAsync()
                      .ConfigureAwait(false);
    }

    /// <summary>
    /// Create one list row for each state a list shows, named alpha (enabled), beta (disabled) and gamma (missing from account)
    /// </summary>
    /// <param name="createRow">Creates a row without findings of a name</param>
    /// <returns>Rows</returns>
    public static List<ObservedImageListItemData> CreateRowsOfEveryListedState(Func<string, ObservedImageListItemData> createRow)
    {
        var enabled = createRow("alpha");
        var disabled = createRow("beta");
        var missing = createRow("gamma");

        disabled.StateReason = ObservedImageStateReason.DisabledByUser;
        missing.StateReason = ObservedImageStateReason.MissingFromAccount;

        return [enabled, disabled, missing];
    }

    /// <summary>
    /// Assert the Status cells of the rows of <see cref="CreateRowsOfEveryListedState"/>
    /// </summary>
    /// <param name="page">Rendered list page</param>
    public static void AssertStatusColumn(IRenderedComponent<IComponent> page)
    {
        AssertStatusCell(page, 0, "Enabled:success", ["Disable", "Delete"], "alpha");
        AssertStatusCell(page, 1, "Disabled:neutral", ["Enable", "Delete"], "beta");
        AssertStatusCell(page, 2, "Missing from account:warning", ["Enable", "Delete"], "gamma");
    }

    /// <summary>
    /// Wait until the app has navigated to the path
    /// </summary>
    /// <typeparam name="TComponent">Component type</typeparam>
    /// <param name="page">Rendered page, used to wait</param>
    /// <param name="testContext">Test context</param>
    /// <param name="path">Path below the base address</param>
    /// <returns>Task</returns>
    public static async Task AssertNavigatesAsync<TComponent>(IRenderedComponent<TComponent> page, BunitContext testContext, string path)
        where TComponent : IComponent
    {
        var navigationManager = testContext.Services.GetRequiredService<NavigationManager>();

        await page.WaitForAssertionAsync(() => Assert.AreEqual(path, navigationManager.ToBaseRelativePath(navigationManager.Uri), "The app must open the list of the image's source"), TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
    }

    /// <summary>
    /// Wait until the page shows exactly one alert with the text
    /// </summary>
    /// <typeparam name="TComponent">Component type</typeparam>
    /// <param name="page">Rendered page</param>
    /// <param name="text">Expected alert text</param>
    /// <returns>Task</returns>
    public static async Task AssertAlertAsync<TComponent>(IRenderedComponent<TComponent> page, string text)
        where TComponent : IComponent
    {
        await page.WaitForAssertionAsync(() => Assert.AreEqual(text,
                                                               string.Join('|', page.FindAll(".mud-alert").Select(alert => alert.TextContent.Trim())),
                                                               "The page must show the one error alert"),
                                         TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);
    }

    /// <summary>
    /// Assert one Status cell shows the chip first and the buttons after it
    /// </summary>
    /// <param name="page">Rendered list page</param>
    /// <param name="rowIndex">Row index</param>
    /// <param name="chip">Expected chip text and tone</param>
    /// <param name="buttonTexts">Expected button texts in order</param>
    /// <param name="name">Image name of the row</param>
    private static void AssertStatusCell(IRenderedComponent<IComponent> page, int rowIndex, string chip, string[] buttonTexts, string name)
    {
        var cell = ListPageAssert.FindCell(page, rowIndex, "Status");
        var buttons = cell.QuerySelectorAll("button").ToList();
        var accessibleNames = buttonTexts.Select(text => $"{text} {name}").ToList();

        Assert.AreEqual(chip, ImageDetailPageHelper.DescribeChips(cell), $"Row {name} must show its status chip");
        Assert.AreSequenceEqual(buttonTexts, buttons.Select(button => button.TextContent.Trim()).ToList(), $"Row {name} must offer the buttons of its state");
        Assert.AreSequenceEqual(accessibleNames, [.. buttons.Select(button => button.GetAttribute("aria-label") ?? string.Empty)], $"The accessible names of row {name} must carry the image name");
        Assert.IsLessThan(cell.InnerHtml.IndexOf("<button", StringComparison.Ordinal), cell.InnerHtml.IndexOf("dug-chip", StringComparison.Ordinal), "The chip must stand before the buttons");
    }

    /// <summary>
    /// Determine whether an accessible name belongs to a state button
    /// </summary>
    /// <param name="accessibleName">Accessible name</param>
    /// <returns><c>true</c> for a state button</returns>
    private static bool IsStateButtonName(string accessibleName)
    {
        return accessibleName.StartsWith("Disable ", StringComparison.Ordinal)
               || accessibleName.StartsWith("Enable ", StringComparison.Ordinal)
               || accessibleName.StartsWith("Delete ", StringComparison.Ordinal)
               || accessibleName.StartsWith("Restore ", StringComparison.Ordinal);
    }

    #endregion // Static methods
}