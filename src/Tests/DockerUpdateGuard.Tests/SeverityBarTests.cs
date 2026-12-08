using AngleSharp.Dom;

using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="SeverityBar"/>
/// </summary>
[TestClass]
public class SeverityBarTests
{
    #region Methods

    /// <summary>
    /// Verify a summary with every severity renders weighted segments, the legend and the spoken label
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task SeverityBarAllSeveritiesRendersWeightedSegmentsLegendAndLabel()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var summary = CreateSummary(2, 9, 14, 6, 0);

            var component = testContext.Render<SeverityBar>(parameters => parameters.Add(bar => bar.Summary, summary));
            var segments = component.FindAll(".dug-severity__segment");
            var legend = component.FindAll(".dug-severity__legend-item");
            var bar = component.Find(".dug-severity__bar");

            Assert.AreEqual("dug-severity__segment dug-severity__segment--critical|dug-severity__segment dug-severity__segment--high|dug-severity__segment dug-severity__segment--medium|dug-severity__segment dug-severity__segment--low", string.Join('|', segments.Select(segment => segment.GetAttribute("class"))), "The segments must follow the order critical, high, medium, low");
            Assert.AreEqual("2|9|14|6", string.Join('|', GetWeights(segments)), "Every segment's flex weight must equal its count");
            Assert.AreEqual("2 critical|9 high|14 medium|6 low", string.Join('|', legend.Select(item => item.TextContent)), "The legend must list the counts in severity order");
            Assert.AreEqual("img", bar.GetAttribute("role"), "The bar must be an image for assistive technology");
            Assert.AreEqual("Severity distribution: 2 critical, 9 high, 14 medium, 6 low", bar.GetAttribute("aria-label"), "The bar must speak the distribution");
        }
    }

    /// <summary>
    /// Verify each legend entry starts with an empty decorative swatch of its severity and keeps the text of count and name
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task SeverityBarLegendEntriesStartWithSwatch()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var summary = CreateSummary(2, 9, 14, 6, 0);

            var component = testContext.Render<SeverityBar>(parameters => parameters.Add(bar => bar.Summary, summary));
            var entries = component.FindAll("span.dug-severity__legend-item");
            var swatches = entries.Select(entry => entry.FirstElementChild!).ToList();

            Assert.HasCount(4, entries, "The legend must hold one entry per severity");
            Assert.AreEqual("2 critical|9 high|14 medium|6 low", string.Join('|', entries.Select(entry => entry.TextContent.Trim())), "An entry must keep its count and name as text");
            Assert.AreEqual("dug-severity__swatch dug-severity__swatch--critical|dug-severity__swatch dug-severity__swatch--high|dug-severity__swatch dug-severity__swatch--medium|dug-severity__swatch dug-severity__swatch--low", string.Join('|', swatches.Select(swatch => swatch.GetAttribute("class"))), "Each swatch must carry the class of its severity");
            Assert.IsTrue(swatches.All(swatch => swatch.LocalName == "span" && swatch.TextContent.Length == 0 && swatch.ChildElementCount == 0), "Each swatch must be an empty span");
            Assert.IsTrue(swatches.All(swatch => swatch.GetAttribute("aria-hidden") == "true"), "Each swatch must be hidden from assistive technology");
            Assert.IsTrue(entries.All(entry => entry.FirstChild == entry.FirstElementChild), "The swatch must come first in the entry");
        }
    }

    /// <summary>
    /// Verify only severities with findings render a segment and a legend entry
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task SeverityBarSomeSeveritiesRendersOnlyNonZero()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var summary = CreateSummary(0, 3, 0, 1, 0);

            var component = testContext.Render<SeverityBar>(parameters => parameters.Add(bar => bar.Summary, summary));
            var segments = component.FindAll(".dug-severity__segment");

            Assert.HasCount(2, segments, "Only the non-zero severities must render a segment");
            Assert.AreEqual("3|1", string.Join('|', GetWeights(segments)), "The segments must carry their counts as weights");
            Assert.AreEqual("Severity distribution: 3 high, 1 low", component.Find(".dug-severity__bar").GetAttribute("aria-label"), "The label must list only the non-zero severities");
            Assert.HasCount(2, component.FindAll(".dug-severity__legend-item"), "The legend must list only the non-zero severities");
        }
    }

    /// <summary>
    /// Verify other severities are counted as low
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task SeverityBarOtherSeverityCountsAsLow()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var otherOnly = testContext.Render<SeverityBar>(parameters => parameters.Add(bar => bar.Summary, CreateSummary(0, 0, 0, 0, 4)));
            var lowAndOther = testContext.Render<SeverityBar>(parameters => parameters.Add(bar => bar.Summary, CreateSummary(0, 0, 0, 2, 3)));

            var otherSegments = otherOnly.FindAll(".dug-severity__segment");
            var mixedSegments = lowAndOther.FindAll(".dug-severity__segment");

            Assert.HasCount(1, otherSegments, "Other severities alone must render one low segment");
            Assert.IsTrue(otherSegments[0].ClassList.Contains("dug-severity__segment--low"), "The segment of other severities must be a low segment");
            Assert.AreEqual("4", string.Join('|', GetWeights(otherSegments)), "The low weight must be the other count");
            Assert.AreEqual("4 low", otherOnly.Find(".dug-severity__legend-item").TextContent, "The legend must read '4 low'");
            Assert.HasCount(1, mixedSegments, "Low and other findings must share one segment");
            Assert.AreEqual("5", string.Join('|', GetWeights(mixedSegments)), "The low weight must be the low count plus the other count");
            Assert.AreEqual("Severity distribution: 5 low", lowAndOther.Find(".dug-severity__bar").GetAttribute("aria-label"), "The label must count other severities as low");
        }
    }

    /// <summary>
    /// Verify a very unequal summary keeps every segment with its own weight
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task SeverityBarUnequalCountsKeepsEverySegment()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var summary = CreateSummary(1, 0, 0, 500, 0);

            var component = testContext.Render<SeverityBar>(parameters => parameters.Add(bar => bar.Summary, summary));

            Assert.AreEqual("1|500", string.Join('|', GetWeights(component.FindAll(".dug-severity__segment"))), "Both segments must be rendered with their counts as weights");
        }
    }

    /// <summary>
    /// Verify an empty or missing summary renders nothing
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    public async Task SeverityBarEmptyOrMissingSummaryRendersNothing()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var empty = testContext.Render<SeverityBar>(parameters => parameters.Add(bar => bar.Summary, CreateSummary(0, 0, 0, 0, 0)));
            var missing = testContext.Render<SeverityBar>();

            Assert.AreEqual(string.Empty, empty.Markup.Trim(), "A summary without findings must render nothing");
            Assert.AreEqual(string.Empty, missing.Markup.Trim(), "A missing summary must render nothing");
        }
    }

    /// <summary>
    /// Verify a changed summary parameter renders the new segments, legend and spoken label
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task SeverityBarChangedSummaryRendersNewSegmentsAndLabel()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<SeverityBar>(parameters => parameters.Add(bar => bar.Summary, CreateSummary(2, 0, 0, 1, 0)));
            var initialWeights = string.Join('|', GetWeights(component.FindAll(".dug-severity__segment")));

            component.Render(parameters => parameters.Add(bar => bar.Summary, CreateSummary(0, 5, 7, 0, 3)));

            var segments = component.FindAll(".dug-severity__segment");
            var legend = component.FindAll(".dug-severity__legend-item");

            Assert.AreEqual("2|1", initialWeights, "The first summary must render its own weights");
            Assert.AreEqual("dug-severity__segment dug-severity__segment--high|dug-severity__segment dug-severity__segment--medium|dug-severity__segment dug-severity__segment--low", string.Join('|', segments.Select(segment => segment.GetAttribute("class"))), "The segments must follow the new summary");
            Assert.AreEqual("5|7|3", string.Join('|', GetWeights(segments)), "The weights must follow the new summary");
            Assert.AreEqual("5 high|7 medium|3 low", string.Join('|', legend.Select(item => item.TextContent)), "The legend must follow the new summary");
            Assert.AreEqual("Severity distribution: 5 high, 7 medium, 3 low", component.Find(".dug-severity__bar").GetAttribute("aria-label"), "The label must follow the new summary");
        }
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Create a severity summary
    /// </summary>
    /// <param name="critical">Critical count</param>
    /// <param name="high">High count</param>
    /// <param name="medium">Medium count</param>
    /// <param name="low">Low count</param>
    /// <param name="other">Other count</param>
    /// <returns>Summary</returns>
    private static VulnerabilitySeveritySummaryViewData CreateSummary(int critical, int high, int medium, int low, int other)
    {
        return new VulnerabilitySeveritySummaryViewData
               {
                   CriticalCount = critical,
                   HighCount = high,
                   MediumCount = medium,
                   LowCount = low,
                   OtherCount = other,
               };
    }

    /// <summary>
    /// Read the flex weights of segments
    /// </summary>
    /// <param name="segments">Segment elements</param>
    /// <returns>Weights</returns>
    private static IEnumerable<int> GetWeights(IEnumerable<IElement> segments)
    {
        return segments.Select(segment => segment.GetAttribute("style") ?? string.Empty)
                       .Select(style => style.Replace("flex-grow:", string.Empty, StringComparison.Ordinal).Replace(";", string.Empty, StringComparison.Ordinal).Trim())
                       .Select(int.Parse);
    }

    #endregion // Static methods
}