using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="DetailPageFormatter"/>
/// </summary>
[TestClass]
public class DetailPageFormatterTests
{
    #region Methods

    /// <summary>
    /// Verify the findings meta appends the check time in UTC when the image was checked
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void DetailPageFormatterFormatFindingsMetaWithCheckTimeAppendsIt()
    {
        var assessment = new VulnerabilityAssessmentViewData
                         {
                             ActiveFindingCount = 3,
                             CheckedAtUtc = new DateTimeOffset(2026, 3, 5, 15, 30, 0, TimeSpan.FromHours(1)),
                         };

        var meta = DetailPageFormatter.FormatFindingsMeta(assessment);

        Assert.AreEqual("3 active · checked 2026-03-05 14:30 UTC", meta, "The meta must show the active count and the check time in UTC");
    }

    /// <summary>
    /// Verify the findings meta shows the count only when the image was never checked
    /// </summary>
    [TestMethod]
    [TestCategory("AC5")]
    public void DetailPageFormatterFormatFindingsMetaNeverCheckedShowsCountOnly()
    {
        var assessment = new VulnerabilityAssessmentViewData
                         {
                             ActiveFindingCount = 0,
                             CheckedAtUtc = null,
                         };

        var meta = DetailPageFormatter.FormatFindingsMeta(assessment);

        Assert.AreEqual("0 active", meta, "A never checked image must show the count without a check time");
    }

    #endregion // Methods
}