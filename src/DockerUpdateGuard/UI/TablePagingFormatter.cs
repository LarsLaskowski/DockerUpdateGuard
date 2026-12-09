namespace DockerUpdateGuard.UI;

/// <summary>
/// Composes the paging texts and state of list tables
/// </summary>
internal static class TablePagingFormatter
{
    #region Properties

    /// <summary>
    /// Offered page sizes, the first one is the default
    /// </summary>
    public static IReadOnlyList<int> PageSizeOptions { get; } = [25, 50, 100];

    #endregion // Properties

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

    /// <summary>
    /// Selects the items of one page
    /// </summary>
    /// <typeparam name="T">Item type</typeparam>
    /// <param name="items">All items</param>
    /// <param name="pageIndex">Zero-based page index</param>
    /// <param name="pageSize">Rows per page</param>
    /// <returns>Items of the page</returns>
    public static List<T> GetPageItems<T>(IReadOnlyList<T> items, int pageIndex, int pageSize)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    #endregion // Methods
}