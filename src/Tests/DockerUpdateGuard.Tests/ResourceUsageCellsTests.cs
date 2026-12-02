using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Rendering tests for <see cref="ResourceUsageCells"/>
/// </summary>
[TestClass]
public class ResourceUsageCellsTests
{
    #region Methods

    /// <summary>
    /// Verify the cells show their chart and no empty text with stored samples
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task ResourceUsageCellsWithSamplesShowsNoEmptyNote()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var point = new ResourceUsagePointViewData
                        {
                            CpuPercent = 12.5m,
                            RecordedAtUtc = new DateTimeOffset(2026, 3, 5, 12, 0, 0, TimeSpan.Zero),
                        };
            var component = testContext.Render<ResourceUsageCells>(parameters => parameters.Add(cells => cells.CurrentUsage, point)
                                                                                           .Add(cells => cells.History, [point])
                                                                                           .Add(cells => cells.EmptyText, "Nothing stored."));

            Assert.HasCount(3, component.FindAll(".dug-usage > .dug-usage__cell"), "The component must show three cells");
            Assert.HasCount(3, component.FindAll("svg[role='img']"), "Every cell must show its chart");
            Assert.IsEmpty(component.FindAll(".empty-state-panel"), "No empty panel must render with samples");
            Assert.DoesNotContain("Nothing stored.", component.Markup, "The empty text must stay hidden with samples");
        }
    }

    #endregion // Methods
}