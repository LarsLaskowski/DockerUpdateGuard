using AngleSharp.Dom;

using Bunit;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Assertions shared by the tests of the scan status chips of the pages
/// </summary>
internal static class ScanStatusChipAssert
{
    #region Static methods

    /// <summary>
    /// Wait until the finder returns a chip showing the status, then assert its text and color class
    /// </summary>
    /// <typeparam name="TComponent">Page type</typeparam>
    /// <param name="page">Rendered page</param>
    /// <param name="findChips">Finder of the candidate scan status chips</param>
    /// <param name="status">Status shown by the chip</param>
    /// <param name="expectedColorClass">Expected chip color class</param>
    /// <returns>Task</returns>
    public static async Task AssertChipAsync<TComponent>(IRenderedComponent<TComponent> page,
                                                         Func<IRenderedComponent<TComponent>, IEnumerable<IElement>> findChips,
                                                         string status,
                                                         string expectedColorClass)
        where TComponent : IComponent
    {
        await page.WaitForAssertionAsync(() => Assert.IsNotEmpty(findChips(page).ToList(), "The page must render the scan status chip"),
                                         TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

        var chip = findChips(page).First();

        Assert.AreEqual(status, chip.TextContent.Trim(), "The chip text must be the status unchanged");
        Assert.Contains(expectedColorClass, chip.ClassName ?? string.Empty, $"Status {status} must be shown in the chip color '{expectedColorClass}'");
    }

    #endregion // Static methods
}