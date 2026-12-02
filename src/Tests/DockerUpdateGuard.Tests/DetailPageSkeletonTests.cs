using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Tests.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="DetailPageSkeleton"/>
/// </summary>
[TestClass]
public class DetailPageSkeletonTests
{
    #region Methods

    /// <summary>
    /// Verify the skeleton has the shape of a detail page: a header and the two columns with their panels
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC10")]
    public async Task DetailPageSkeletonRendersHeaderAndTwoColumns()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<DetailPageSkeleton>();
            var markup = component.Markup;
            var gridIndex = markup.IndexOf("dug-detail", StringComparison.Ordinal);

            Assert.HasCount(1, component.FindAll(".dug-detail"), "The skeleton must render one detail grid");
            Assert.HasCount(1, component.FindAll(".dug-detail > .dug-detail__aside"), "The skeleton must render the aside column inside the grid");
            Assert.HasCount(1, component.FindAll(".dug-detail > .dug-detail__main"), "The skeleton must render the main column inside the grid");
            Assert.HasCount(1, component.FindAll(".dug-detail__aside .dug-panel"), "The aside column must hold one panel placeholder");
            Assert.HasCount(2, component.FindAll(".dug-detail__main .dug-panel"), "The main column must hold two panel placeholders");
            Assert.IsLessThan(markup.IndexOf("dug-detail__main", StringComparison.Ordinal), markup.IndexOf("dug-detail__aside", StringComparison.Ordinal), "The aside column must precede the main column in the markup");
            Assert.IsGreaterThan(0, gridIndex, "The header placeholder must precede the grid");
            Assert.IsGreaterThan(0, MarkupTestHelper.CountSkeletons(markup[..gridIndex]), "The header must hold skeleton placeholders");
            Assert.IsGreaterThan(0, MarkupTestHelper.CountSkeletons(component.Find(".dug-detail__aside").InnerHtml), "The aside column must hold skeleton placeholders");
            Assert.IsGreaterThan(0, MarkupTestHelper.CountSkeletons(component.Find(".dug-detail__main").InnerHtml), "The main column must hold skeleton placeholders");
        }
    }

    /// <summary>
    /// Verify the skeleton without the details column renders the header and one panel, and no details column
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task DetailPageSkeletonWithoutDetailsColumnRendersHeaderAndOnePanel()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<DetailPageSkeleton>(parameters => parameters.Add(skeleton => skeleton.ShowDetailsColumn, false));

            Assert.HasCount(1, component.FindAll(".dug-page-header"), "The skeleton must render the header placeholder");
            Assert.IsGreaterThan(0, MarkupTestHelper.CountSkeletons(component.Find(".dug-page-header").InnerHtml), "The header must hold skeleton placeholders");
            Assert.HasCount(1, component.FindAll(".dug-panel"), "The skeleton must render exactly one panel placeholder");
            Assert.IsGreaterThan(0, MarkupTestHelper.CountSkeletons(component.Find(".dug-panel").InnerHtml), "The panel must hold skeleton placeholders");
            Assert.IsEmpty(component.FindAll(".dug-detail__aside"), "The skeleton must render no details column");
        }
    }

    #endregion // Methods
}