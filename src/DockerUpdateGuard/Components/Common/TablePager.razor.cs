using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Components.Common;

/// <summary>
/// Pager of a table with a page size select, shared by the list and detail tables
/// </summary>
public partial class TablePager
{
    #region Properties

    /// <summary>
    /// Zero-based index of the shown page
    /// </summary>
    [Parameter]
    public int PageIndex { get; set; }

    /// <summary>
    /// Raised with the new page index
    /// </summary>
    [Parameter]
    public EventCallback<int> PageIndexChanged { get; set; }

    /// <summary>
    /// Rows per page
    /// </summary>
    [Parameter]
    public int PageSize { get; set; }

    /// <summary>
    /// Raised with the new page size
    /// </summary>
    [Parameter]
    public EventCallback<int> PageSizeChanged { get; set; }

    /// <summary>
    /// Total number of rows over all pages
    /// </summary>
    [Parameter]
    public int ItemCount { get; set; }

    #endregion // Properties

    #region Methods

    // Skeleton: removed with the implementation
#pragma warning disable S1144, S1172, S2325, CA1822
    /// <summary>
    /// Show the previous page
    /// </summary>
    /// <returns>Task</returns>
    private Task ShowPreviousPageAsync()
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    /// <summary>
    /// Show the next page
    /// </summary>
    /// <returns>Task</returns>
    private Task ShowNextPageAsync()
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }

    /// <summary>
    /// Change the page size
    /// </summary>
    /// <param name="args">Change event of the page size select</param>
    /// <returns>Task</returns>
    private Task ChangePageSizeAsync(ChangeEventArgs args)
    {
        throw new InvalidOperationException("Skeleton: not implemented");
    }
#pragma warning restore S1144, S1172, S2325, CA1822

    #endregion // Methods
}