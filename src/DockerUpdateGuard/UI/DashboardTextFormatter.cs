namespace DockerUpdateGuard.UI;

/// <summary>
/// Composes the user-visible texts of the dashboard
/// </summary>
public static class DashboardTextFormatter
{
    #region Constants

    /// <summary>
    /// Message of the skeleton bodies
    /// </summary>
    private const string SkeletonMessage = "Skeleton: not implemented";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Builds the coloured parts of the headline
    /// </summary>
    /// <param name="updateCount">Number of updates</param>
    /// <param name="runtimeWarningCount">Number of runtime warnings</param>
    /// <param name="vulnerabilityCount">Number of vulnerabilities</param>
    /// <returns>Headline segments</returns>
    public static IReadOnlyList<DashboardHeadlineSegmentData> GetHeadlineSegments(int updateCount, int runtimeWarningCount, int vulnerabilityCount)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <summary>
    /// Formats a count with its singular or plural noun
    /// </summary>
    /// <param name="count">Count</param>
    /// <param name="singular">Singular noun</param>
    /// <param name="plural">Plural noun</param>
    /// <returns>Count text</returns>
    public static string FormatCount(int count, string singular, string plural)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <summary>
    /// Formats the sub line under the headline
    /// </summary>
    /// <param name="dashboard">Dashboard view data</param>
    /// <returns>Sub line text</returns>
    public static string FormatSubLine(DashboardViewData dashboard)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <summary>
    /// Formats the footer link text of a list
    /// </summary>
    /// <param name="totalCount">Total number of entries</param>
    /// <param name="shownCount">Number of shown entries</param>
    /// <param name="pageName">Name of the target page</param>
    /// <returns>Footer link text</returns>
    public static string FormatFooterLink(int totalCount, int shownCount, string pageName)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <summary>
    /// Formats the current tag of an update row
    /// </summary>
    /// <param name="item">Update item</param>
    /// <returns>Current tag text</returns>
    public static string FormatCurrentTag(DashboardUpdateItemData item)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <summary>
    /// Formats the title of a vulnerability row
    /// </summary>
    /// <param name="item">Vulnerability item</param>
    /// <returns>Title text</returns>
    public static string FormatVulnerabilityTitle(DashboardVulnerabilityItemData item)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    /// <summary>
    /// Formats the detail line of a vulnerability row
    /// </summary>
    /// <param name="item">Vulnerability item</param>
    /// <returns>Detail text</returns>
    public static string FormatVulnerabilityDetail(DashboardVulnerabilityItemData item)
    {
        throw new InvalidOperationException(SkeletonMessage);
    }

    #endregion // Methods
}