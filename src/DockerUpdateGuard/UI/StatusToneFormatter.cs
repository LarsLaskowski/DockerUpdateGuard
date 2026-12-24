namespace DockerUpdateGuard.UI;

/// <summary>
/// Maps status texts and vulnerability severities to the tone of their chip
/// </summary>
internal static class StatusToneFormatter
{
    #region Fields

    /// <summary>
    /// Tone per status text, compared case-insensitively
    /// </summary>
    private static readonly Dictionary<string, StatusTone> _statusTones = new(StringComparer.OrdinalIgnoreCase)
                                                                          {
                                                                              ["Succeeded"] = StatusTone.Success,
                                                                              ["Partial"] = StatusTone.Warning,
                                                                              ["Failed"] = StatusTone.Danger,
                                                                              ["Running"] = StatusTone.Info,
                                                                              ["Pending"] = StatusTone.Neutral,
                                                                              ["Requested"] = StatusTone.Warning,
                                                                              ["NotSet"] = StatusTone.Neutral,
                                                                              ["NotScanned"] = StatusTone.Neutral,
                                                                              ["Update available"] = StatusTone.Warning,
                                                                              ["Up to date"] = StatusTone.Success,
                                                                              ["Manual review required"] = StatusTone.Info,
                                                                              ["No tag data"] = StatusTone.Neutral,
                                                                              ["Not evaluated"] = StatusTone.Neutral,
                                                                              ["Unsupported"] = StatusTone.Neutral,
                                                                              ["No findings"] = StatusTone.Success,
                                                                              ["Not scanned"] = StatusTone.Neutral,
                                                                              ["Not configured"] = StatusTone.Neutral,
                                                                              ["Unavailable"] = StatusTone.Neutral,
                                                                              ["Paused"] = StatusTone.Warning,
                                                                              ["Restarting"] = StatusTone.Warning,
                                                                              ["Exited"] = StatusTone.Neutral,
                                                                              ["Dead"] = StatusTone.Neutral,
                                                                              ["Enabled"] = StatusTone.Success,
                                                                              ["Disabled"] = StatusTone.Neutral,
                                                                              ["Missing from account"] = StatusTone.Warning,
                                                                          };

    #endregion // Fields

    #region Static methods

    /// <summary>
    /// Resolve the tone for a status text
    /// </summary>
    /// <param name="status">Status text</param>
    /// <returns>Tone</returns>
    public static StatusTone GetStatusTone(string? status)
    {
        return GetStatusTone(status, null);
    }

    /// <summary>
    /// Resolve the tone for a status text, using the severity summary for detected findings
    /// </summary>
    /// <param name="status">Status text</param>
    /// <param name="severitySummary">Severity summary of the findings</param>
    /// <returns>Tone</returns>
    public static StatusTone GetStatusTone(string? status, VulnerabilitySeveritySummaryViewData? severitySummary)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return StatusTone.Neutral;
        }

        if (string.Equals(status, VulnerabilityViewMapper.FindingsDetectedStatus, StringComparison.OrdinalIgnoreCase))
        {
            return GetHighestSeverityTone(severitySummary);
        }

        return _statusTones.GetValueOrDefault(status, StatusTone.Neutral);
    }

    /// <summary>
    /// Resolve the tone for a vulnerability severity
    /// </summary>
    /// <param name="severity">Severity text</param>
    /// <returns>Tone</returns>
    public static StatusTone GetSeverityTone(string? severity)
    {
        if (string.Equals(severity, "Critical", StringComparison.OrdinalIgnoreCase))
        {
            return StatusTone.Critical;
        }

        if (string.Equals(severity, "High", StringComparison.OrdinalIgnoreCase))
        {
            return StatusTone.High;
        }

        if (string.Equals(severity, "Medium", StringComparison.OrdinalIgnoreCase))
        {
            return StatusTone.Medium;
        }

        return StatusTone.Low;
    }

    /// <summary>
    /// Resolve the lowercase CSS name of a tone
    /// </summary>
    /// <param name="tone">Tone</param>
    /// <returns>CSS name</returns>
    public static string GetCssName(StatusTone tone)
    {
        return tone switch
               {
                   StatusTone.Info => "info",
                   StatusTone.Success => "success",
                   StatusTone.Warning => "warning",
                   StatusTone.Danger => "danger",
                   StatusTone.Critical => "critical",
                   StatusTone.High => "high",
                   StatusTone.Medium => "medium",
                   StatusTone.Low => "low",
                   _ => "neutral",
               };
    }

    /// <summary>
    /// Resolve the tone of the highest severity with a count above zero
    /// </summary>
    /// <param name="severitySummary">Severity summary of the findings</param>
    /// <returns>Tone, low when no known severity is counted</returns>
    private static StatusTone GetHighestSeverityTone(VulnerabilitySeveritySummaryViewData? severitySummary)
    {
        if (severitySummary is null)
        {
            return StatusTone.Low;
        }

        if (severitySummary.CriticalCount > 0)
        {
            return StatusTone.Critical;
        }

        if (severitySummary.HighCount > 0)
        {
            return StatusTone.High;
        }

        if (severitySummary.MediumCount > 0)
        {
            return StatusTone.Medium;
        }

        return StatusTone.Low;
    }

    #endregion // Static methods
}