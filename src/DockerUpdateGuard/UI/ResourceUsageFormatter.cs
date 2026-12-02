namespace DockerUpdateGuard.UI;

/// <summary>
/// Formatting helpers for resource usage values
/// </summary>
public static class ResourceUsageFormatter
{
    #region Methods

    /// <summary>
    /// Format a CPU percentage
    /// </summary>
    /// <param name="cpuPercent">CPU percentage</param>
    /// <returns>Formatted value</returns>
    public static string FormatCpuPercent(decimal cpuPercent)
    {
        return $"{cpuPercent:F1} %";
    }

    /// <summary>
    /// Format memory usage and limit
    /// </summary>
    /// <param name="usageBytes">Usage bytes</param>
    /// <param name="limitBytes">Limit bytes</param>
    /// <returns>Formatted value</returns>
    public static string FormatMemory(long usageBytes, long limitBytes)
    {
        return limitBytes > 0
                   ? $"{FormatBytes(usageBytes)} / {FormatBytes(limitBytes)}"
                   : FormatBytes(usageBytes);
    }

    /// <summary>
    /// Calculates the memory usage as a percentage of the limit
    /// </summary>
    /// <param name="usageBytes">Usage bytes</param>
    /// <param name="limitBytes">Limit bytes</param>
    /// <returns>Rounded percentage, or <c>null</c> without a limit</returns>
    public static int? GetMemoryPercent(long usageBytes, long limitBytes)
    {
        if (limitBytes <= 0)
        {
            return null;
        }

        return (int)Math.Round((decimal)usageBytes / limitBytes * 100, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Format a byte-rate value
    /// </summary>
    /// <param name="bytesPerSecond">Rate value</param>
    /// <returns>Formatted value</returns>
    public static string FormatBytesPerSecond(decimal bytesPerSecond)
    {
        return $"{FormatBytes((long)Math.Round(bytesPerSecond, MidpointRounding.AwayFromZero))}/s";
    }

    /// <summary>
    /// Format a byte value
    /// </summary>
    /// <param name="bytes">Byte value</param>
    /// <returns>Formatted value</returns>
    public static string FormatBytes(long bytes)
    {
        string[] suffixes = ["B", "KB", "MB", "GB", "TB"];
        decimal value = bytes;
        var suffixIndex = 0;

        while (value >= 1024 && suffixIndex < suffixes.Length - 1)
        {
            value /= 1024;
            suffixIndex++;
        }

        return $"{value:F1} {suffixes[suffixIndex]}";
    }

    /// <summary>
    /// Format the current CPU usage of a usage point, or a placeholder without one
    /// </summary>
    /// <param name="usage">Current usage point</param>
    /// <returns>Formatted value</returns>
    public static string FormatCurrentCpu(ResourceUsagePointViewData? usage)
    {
        return usage is null ? "n/a" : FormatCpuPercent(usage.CpuPercent);
    }

    /// <summary>
    /// Format the current memory usage of a usage point, or a placeholder without one
    /// </summary>
    /// <param name="usage">Current usage point</param>
    /// <returns>Formatted value</returns>
    public static string FormatCurrentMemory(ResourceUsagePointViewData? usage)
    {
        return usage is null ? "n/a" : FormatMemory(usage.MemoryUsageBytes, usage.MemoryLimitBytes);
    }

    /// <summary>
    /// Format the current network rates of a usage point, or a placeholder without one
    /// </summary>
    /// <param name="usage">Current usage point</param>
    /// <returns>Formatted value</returns>
    public static string FormatCurrentNetwork(ResourceUsagePointViewData? usage)
    {
        return usage is null
                   ? "n/a"
                   : $"{FormatBytesPerSecond(usage.NetworkRxBytesPerSecond)} ↓ / {FormatBytesPerSecond(usage.NetworkTxBytesPerSecond)} ↑";
    }

    #endregion // Methods
}