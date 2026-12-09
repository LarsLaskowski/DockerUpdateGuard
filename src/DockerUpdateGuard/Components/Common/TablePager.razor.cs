using DockerUpdateGuard.UI;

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

    /// <summary>
    /// Show the previous page unless the first page is shown
    /// </summary>
    /// <returns>Task</returns>
    private Task ShowPreviousPageAsync()
    {
        if (PageIndex > 0)
        {
            return PageIndexChanged.InvokeAsync(PageIndex - 1);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Show the next page unless the last page is shown
    /// </summary>
    /// <returns>Task</returns>
    private Task ShowNextPageAsync()
    {
        if (TablePagingFormatter.IsLastPage(PageIndex, PageSize, ItemCount) == false)
        {
            return PageIndexChanged.InvokeAsync(PageIndex + 1);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Change the page size when the client sent one of the offered sizes
    /// </summary>
    /// <param name="args">Change event of the page size select</param>
    /// <returns>Task</returns>
    private Task ChangePageSizeAsync(ChangeEventArgs args)
    {
        if (int.TryParse(args.Value?.ToString(), out var size) && TablePagingFormatter.PageSizeOptions.Contains(size))
        {
            return PageSizeChanged.InvokeAsync(size);
        }

        return Task.CompletedTask;
    }

    #endregion // Methods
}