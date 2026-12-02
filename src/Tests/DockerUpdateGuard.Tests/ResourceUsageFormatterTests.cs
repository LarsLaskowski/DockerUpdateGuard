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

    /// <summary>
    /// Verify the current-value formatters return n/a without a usage point
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void ResourceUsageFormatterFormatCurrentValuesWithoutUsageReturnNotAvailable()
    {
        Assert.AreEqual("n/a", ResourceUsageFormatter.FormatCurrentCpu(null), "CPU without usage must be n/a");
        Assert.AreEqual("n/a", ResourceUsageFormatter.FormatCurrentMemory(null), "Memory without usage must be n/a");
        Assert.AreEqual("n/a", ResourceUsageFormatter.FormatCurrentNetwork(null), "Network without usage must be n/a");
    }

    /// <summary>
    /// Verify the current-value formatters match the existing value formats
    /// </summary>
    [TestMethod]
    [TestCategory("AC4")]
    public void ResourceUsageFormatterFormatCurrentValuesWithUsageMatchExistingFormats()
    {
        var usage = new ResourceUsagePointViewData
                    {
                        CpuPercent = 12.5m,
                        MemoryUsageBytes = 104857600,
                        MemoryLimitBytes = 1073741824,
                        NetworkRxBytesPerSecond = 2048,
                        NetworkTxBytesPerSecond = 512,
                    };

        Assert.AreEqual(ResourceUsageFormatter.FormatCpuPercent(12.5m), ResourceUsageFormatter.FormatCurrentCpu(usage), "CPU must use the CPU percent format");
        Assert.AreEqual("12.5 %", ResourceUsageFormatter.FormatCurrentCpu(usage), "CPU must read 12.5 %");
        Assert.AreEqual("100.0 MB / 1.0 GB", ResourceUsageFormatter.FormatCurrentMemory(usage), "Memory must show usage and limit");
        Assert.AreEqual("2.0 KB/s ↓ / 512.0 B/s ↑", ResourceUsageFormatter.FormatCurrentNetwork(usage), "Network must show both rates");
    }

    #endregion // Methods
}