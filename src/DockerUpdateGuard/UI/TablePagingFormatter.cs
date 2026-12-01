namespace DockerUpdateGuard.UI;

/// <summary>
/// Composes the paging texts and state of list tables
/// </summary>
internal static class TablePagingFormatter
{
    #region Methods

    /// <summary>
    /// Formats the range of rows shown on a page
    /// </summary>
    /// <param name="pageIndex">Zero-based page index</param>
    /// <param name="pageSize">Rows per page</param>
    /// <param name="totalCount">Total rows</param>
    /// <returns>Range text</returns>
    public static string FormatRange(int pageIndex, int pageSize, int totalCount)
    {
        var first = totalCount == 0 ? 0 : (pageIndex * pageSize) + 1;
        var last = Math.Min((pageIndex + 1) * pageSize, totalCount);

        return $"{first}\u2013{last} of {totalCount}";
    }

    /// <summary>
    /// Determines whether the page is the last one
    /// </summary>
    /// <param name="pageIndex">Zero-based page index</param>
    /// <param name="pageSize">Rows per page</param>
    /// <param name="totalCount">Total rows</param>
    /// <returns>True for the last page</returns>
    public static bool IsLastPage(int pageIndex, int pageSize, int totalCount)
    {
        return (pageIndex + 1) * pageSize >= totalCount;
    }

    #endregion // Methods
}