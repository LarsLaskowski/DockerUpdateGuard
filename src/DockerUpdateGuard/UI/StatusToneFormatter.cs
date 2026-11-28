namespace DockerUpdateGuard.UI;

/// <summary>
/// Maps status texts and vulnerability severities to the tone of their chip
/// </summary>
internal static class StatusToneFormatter
{
    #region Constants

    /// <summary>
    /// Skeleton failure message
    /// </summary>
    private const string SkeletonMessage = "Skeleton: not implemented";

    #endregion // Constants

    #region Static methods

    /// <summary>
    /// Resolve the tone for a status text
    /// </summary>
    /// <param name="status">Status text</param>
    /// <returns>Tone</returns>
    public static StatusTone GetStatusTone(string? status)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <summary>
    /// Resolve the tone for a status text, using the severity summary for detected findings
    /// </summary>
    /// <param name="status">Status text</param>
    /// <param name="severitySummary">Severity summary of the findings</param>
    /// <returns>Tone</returns>
    public static StatusTone GetStatusTone(string? status, VulnerabilitySeveritySummaryViewData? severitySummary)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <summary>
    /// Resolve the tone for a vulnerability severity
    /// </summary>
    /// <param name="severity">Severity text</param>
    /// <returns>Tone</returns>
    public static StatusTone GetSeverityTone(string? severity)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <summary>
    /// Resolve the lowercase CSS name of a tone
    /// </summary>
    /// <param name="tone">Tone</param>
    /// <returns>CSS name</returns>
    public static string GetCssName(StatusTone tone)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    #endregion // Static methods
}