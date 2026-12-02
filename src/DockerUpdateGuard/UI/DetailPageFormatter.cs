namespace DockerUpdateGuard.UI;

/// <summary>
/// Formats texts shared by the detail pages
/// </summary>
internal static class DetailPageFormatter
{
    #region Static methods

    /// <summary>
    /// Format the meta text of the vulnerability findings panel
    /// </summary>
    /// <param name="assessment">Vulnerability assessment</param>
    /// <returns>Active count, with the check time when the image was checked</returns>
    public static string FormatFindingsMeta(VulnerabilityAssessmentViewData assessment)
    {
        return assessment.CheckedAtUtc is DateTimeOffset checkedAtUtc
                   ? $"{assessment.ActiveFindingCount} active · checked {TimestampFormatter.Format(checkedAtUtc)}"
                   : $"{assessment.ActiveFindingCount} active";
    }

    #endregion // Static methods
}