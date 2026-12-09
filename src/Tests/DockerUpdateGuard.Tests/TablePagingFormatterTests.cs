using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="TablePagingFormatter"/>
/// </summary>
[TestClass]
public class TablePagingFormatterTests
{
    #region Methods

    /// <summary>
    /// Verify the range text uses an en dash and clamps the last page to the total
    /// </summary>
    /// <param name="pageIndex">Zero-based page index</param>
    /// <param name="pageSize">Rows per page</param>
    /// <param name="totalCount">Total rows</param>
    /// <param name="expected">Expected text</param>
    [TestMethod]
    [TestCategory("AC7")]
    [DataRow(0, 25, 31, "1–25 of 31")]
    [DataRow(1, 25, 31, "26–31 of 31")]
    [DataRow(0, 25, 10, "1–10 of 10")]
    [DataRow(0, 25, 25, "1–25 of 25")]
    [DataRow(1, 50, 120, "51–100 of 120")]
    [DataRow(2, 50, 120, "101–120 of 120")]
    public void TablePagingFormatterFormatRangeReturnsExpectedText(int pageIndex, int pageSize, int totalCount, string expected)
    {
        var text = TablePagingFormatter.FormatRange(pageIndex, pageSize, totalCount);

        Assert.AreEqual(expected, text, $"Page {pageIndex} of size {pageSize} over {totalCount} rows must format as '{expected}'");
    }

    /// <summary>
    /// Verify the last-page test
    /// </summary>
    /// <param name="pageIndex">Zero-based page index</param>
    /// <param name="pageSize">Rows per page</param>
    /// <param name="totalCount">Total rows</param>
    /// <param name="expected">Expected result</param>
    [TestMethod]
    [TestCategory("AC7")]
    [DataRow(0, 25, 31, false)]
    [DataRow(1, 25, 31, true)]
    [DataRow(0, 25, 25, true)]
    [DataRow(0, 25, 26, false)]
    [DataRow(0, 25, 0, true)]
    [DataRow(1, 50, 100, true)]
    [DataRow(0, 50, 100, false)]
    public void TablePagingFormatterIsLastPageReturnsExpectedResult(int pageIndex, int pageSize, int totalCount, bool expected)
    {
        var isLast = TablePagingFormatter.IsLastPage(pageIndex, pageSize, totalCount);

        Assert.AreEqual(expected, isLast, $"Page {pageIndex} of size {pageSize} over {totalCount} rows must give {expected}");
    }

    /// <summary>
    /// Verify the offered page sizes
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void TablePagingFormatterPageSizeOptionsListsTheOfferedSizes()
    {
        Assert.AreEqual("25,50,100", string.Join(',', TablePagingFormatter.PageSizeOptions), "The offered sizes must be 25, 50 and 100");
    }

    /// <summary>
    /// Verify the page slice
    /// </summary>
    /// <param name="pageIndex">Zero-based page index</param>
    /// <param name="pageSize">Rows per page</param>
    /// <param name="expected">Expected items joined by comma</param>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow(0, 3, "1,2,3")]
    [DataRow(1, 3, "4,5,6")]
    [DataRow(2, 3, "7")]
    [DataRow(5, 3, "")]
    public void TablePagingFormatterGetPageItemsReturnsOnlyTheRowsOfThePage(int pageIndex, int pageSize, string expected)
    {
        IReadOnlyList<int> items = [1, 2, 3, 4, 5, 6, 7];

        var page = TablePagingFormatter.GetPageItems(items, pageIndex, pageSize);

        Assert.AreEqual(expected, string.Join(',', page), $"Page {pageIndex} of size {pageSize} must hold '{expected}'");
    }

    #endregion // Methods
}