using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="ResourceUsageFormatter"/>
/// </summary>
[TestClass]
public class ResourceUsageFormatterTests
{
    #region Methods

    /// <summary>
    /// Verify the memory share is the usage over the limit rounded half away from zero, and missing without a positive limit
    /// </summary>
    /// <param name="usageBytes">Usage bytes</param>
    /// <param name="limitBytes">Limit bytes</param>
    /// <param name="expected">Expected percentage</param>
    [TestMethod]
    [TestCategory("AC7")]
    [DataRow(614L, 1000L, 61)]
    [DataRow(615L, 1000L, 62)]
    [DataRow(0L, 1000L, 0)]
    [DataRow(1000L, 1000L, 100)]
    [DataRow(2000L, 1000L, 200)]
    [DataRow(500L, 0L, null)]
    [DataRow(500L, -1L, null)]
    public void ResourceUsageFormatterGetMemoryPercentReturnsRoundedShare(long usageBytes, long limitBytes, int? expected)
    {
        var percent = ResourceUsageFormatter.GetMemoryPercent(usageBytes, limitBytes);

        Assert.AreEqual(expected, percent, $"The share of {usageBytes} of {limitBytes} bytes must be rounded to a whole percent");
    }

    #endregion // Methods
}