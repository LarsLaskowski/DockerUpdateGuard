using AngleSharp.Dom;

using Bunit;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Assertions shared by the render tests of the list pages
/// </summary>
internal static class ListPageAssert
{
    #region Static methods

    /// <summary>
    /// Assert the page header carries the title and the description, and the old eyebrow and section description are gone
    /// </summary>
    /// <param name="page">Rendered page</param>
    /// <param name="title">Expected page title</param>
    /// <param name="description">Expected page description</param>
    public static void AssertHeader(IRenderedComponent<IComponent> page, string title, string description)
    {
        Assert.AreEqual(title, page.Find("h1.dug-page-header__title").TextContent.Trim(), "The header must carry the page title");
        Assert.AreEqual(description, page.Find("p.dug-page-header__description").TextContent.Trim(), "The header must carry the description sentence");
        Assert.IsEmpty(page.FindAll(".page-eyebrow"), "The eyebrow label must be gone");
        Assert.IsEmpty(page.FindAll(".section-description"), "The section description line must be gone");
    }

    /// <summary>
    /// Find the panel with the title
    /// </summary>
    /// <param name="page">Rendered page</param>
    /// <param name="title">Panel title</param>
    /// <returns>Panel element</returns>
    public static IElement FindPanel(IRenderedComponent<IComponent> page, string title)
    {
        var panel = page.FindAll("section.dug-panel")
                        .FirstOrDefault(candidate => candidate.QuerySelector("h2.dug-panel__title")?.TextContent.Trim() == title);

        Assert.IsNotNull(panel, $"The page must show the panel '{title}'");

        return panel;
    }

    /// <summary>
    /// Assert the panel with the title shows the meta text, or no meta text when it is null
    /// </summary>
    /// <param name="page">Rendered page</param>
    /// <param name="title">Panel title</param>
    /// <param name="meta">Expected meta text, or null for none</param>
    public static void AssertPanel(IRenderedComponent<IComponent> page, string title, string? meta)
    {
        var panel = FindPanel(page, title);
        var metaElement = panel.QuerySelector(".dug-panel__header span.dug-panel__meta");

        Assert.AreEqual(meta, metaElement?.TextContent.Trim(), $"The panel '{title}' must show the expected meta text");
    }

    /// <summary>
    /// Read the column heads of the table
    /// </summary>
    /// <param name="page">Rendered page</param>
    /// <returns>Head texts in order</returns>
    public static List<string> GetHeads(IRenderedComponent<IComponent> page)
    {
        return [.. page.FindAll("thead th").Select(head => head.TextContent.Trim())];
    }

    /// <summary>
    /// Find the cell of the row with the data label
    /// </summary>
    /// <param name="page">Rendered page</param>
    /// <param name="rowIndex">Zero-based row index</param>
    /// <param name="label">Data label of the cell</param>
    /// <returns>Cell element</returns>
    public static IElement FindCell(IRenderedComponent<IComponent> page, int rowIndex, string label)
    {
        var cells = page.FindAll($"tbody tr:nth-child({rowIndex + 1}) td[data-label='{label}']");

        Assert.HasCount(1, cells, $"Row {rowIndex} must have one cell labelled '{label}'");

        return cells[0];
    }

    /// <summary>
    /// Assert the table switches to cards below 960 px, has the shared list table class and labels every cell with its head
    /// </summary>
    /// <param name="page">Rendered page</param>
    /// <param name="tableClass">Class of the page's table</param>
    /// <param name="heads">Expected heads, which are the data labels of one row</param>
    /// <param name="stackedLabels">Data labels of the cells that stack their lines in the card</param>
    public static void AssertCardLayout(IRenderedComponent<IComponent> page, string tableClass, IReadOnlyList<string> heads, params string[] stackedLabels)
    {
        var labels = page.FindAll("tbody tr:first-child td").Select(cell => cell.GetAttribute("data-label")).ToList();

        Assert.IsNotEmpty(page.FindAll(".mud-sm-table"), "The table must use the small-screen card breakpoint (class mud-sm-table)");
        Assert.IsEmpty(page.FindAll(".mud-md-table"), "The table must not use the medium breakpoint");
        Assert.IsNotEmpty(page.FindAll($".mud-table.dug-list-table.{tableClass}"), $"The table must carry the classes dug-list-table and {tableClass}");
        Assert.AreSequenceEqual(heads, labels, "Every cell must carry the label of its head");

        foreach (var label in stackedLabels)
        {
            var cell = page.Find($"tbody tr:first-child td[data-label='{label}']");

            Assert.IsTrue(cell.ClassList.Contains("dug-list-table__stacked"), $"The cell '{label}' must stack its lines in the card");
        }
    }

    /// <summary>
    /// Assert the cell shows the scan status as an indicator in the tone, with no chip
    /// </summary>
    /// <param name="cell">Table cell</param>
    /// <param name="status">Status text</param>
    /// <param name="tone">Tone CSS name</param>
    public static void AssertIndicator(IElement cell, string status, string tone)
    {
        var indicator = cell.QuerySelector(".dug-status");

        Assert.IsNotNull(indicator, $"The status '{status}' must be shown as an indicator");
        Assert.IsTrue(indicator.ClassList.Contains($"dug-status--{tone}"), $"The status '{status}' must be shown in the {tone} tone");
        Assert.AreEqual(status, indicator.QuerySelector(".dug-status__text")?.TextContent, "The indicator must show the status text");
        Assert.IsEmpty(cell.QuerySelectorAll(".mud-chip, .dug-chip"), "The status must not be a chip");
    }

    #endregion // Static methods
}