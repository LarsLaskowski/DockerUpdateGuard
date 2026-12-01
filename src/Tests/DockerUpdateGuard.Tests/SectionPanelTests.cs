using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="SectionPanel"/>
/// </summary>
[TestClass]
public class SectionPanelTests
{
    #region Methods

    /// <summary>
    /// Verify a panel with a title only renders one section heading and its content
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task SectionPanelTitleOnlyRendersOneSectionHeadingAndContent()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<SectionPanel>(parameters => parameters.Add(panel => panel.Title, "Findings")
                                                                                     .Add(panel => panel.ChildContent, CreateFragment("<p id=\"body\">Content</p>")));

            Assert.AreEqual("dug-panel", component.Find("section").GetAttribute("class"), "The panel must be a section with the panel class only");
            Assert.HasCount(1, component.FindAll("h2"), "The panel must render exactly one h2");
            Assert.AreEqual("Findings", component.Find(".dug-panel__header h2.dug-panel__title").TextContent, "The h2 must hold the title in the header");
            Assert.AreEqual("Content", component.Find(".dug-panel__body #body").TextContent, "The content must render in the body");
            Assert.IsEmpty(component.FindAll(".dug-panel__meta"), "No meta text must render without one");
            Assert.IsEmpty(component.FindAll(".dug-panel__header-content"), "No header content must render without any");
        }
    }

    /// <summary>
    /// Verify the meta text renders beside the title
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task SectionPanelMetaRendersMuted()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<SectionPanel>(parameters => parameters.Add(panel => panel.Title, "Findings")
                                                                                     .Add(panel => panel.Meta, "12 findings"));

            Assert.AreEqual("12 findings", component.Find(".dug-panel__header span.dug-panel__meta").TextContent, "The meta text must render in the header");
        }
    }

    /// <summary>
    /// Verify the header content replaces the meta text when both are given
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task SectionPanelHeaderContentReplacesMeta()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<SectionPanel>(parameters => parameters.Add(panel => panel.Title, "Findings")
                                                                                     .Add(panel => panel.Meta, "12 findings")
                                                                                     .Add(panel => panel.HeaderContent, CreateFragment("<button id=\"hdr\">Filter</button>")));

            Assert.AreEqual("Filter", component.Find(".dug-panel__header .dug-panel__header-content #hdr").TextContent, "The header content must render in the header");
            Assert.IsEmpty(component.FindAll(".dug-panel__meta"), "The meta text must not render beside header content");
        }
    }

    /// <summary>
    /// Verify the flush variant adds the flush class
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    public async Task SectionPanelFlushAddsFlushClass()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<SectionPanel>(parameters => parameters.Add(panel => panel.Title, "Findings")
                                                                                     .Add(panel => panel.Flush, true));

            Assert.AreEqual("dug-panel dug-panel--flush", component.Find("section").GetAttribute("class"), "The flush panel must carry the flush class");
        }
    }

    /// <summary>
    /// Verify the title and subtitle content render beside and below the title heading in a title group
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task SectionPanelTitleAndSubtitleContentRenderBesideAndBelowTitle()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<SectionPanel>(parameters => parameters.Add(panel => panel.Title, "Active advisories")
                                                                                     .Add(panel => panel.TitleContent, CreateFragment("<span id=\"count\">· 31</span>"))
                                                                                     .Add(panel => panel.SubtitleContent, CreateFragment("<div id=\"bar\">Bar</div>"))
                                                                                     .Add(panel => panel.HeaderContent, CreateFragment("<div id=\"filters\">Filters</div>")));

            var titleGroup = component.Find(".dug-panel__header > .dug-panel__title-group");
            var titleRow = titleGroup.QuerySelector(":scope > .dug-panel__title-row");

            Assert.IsNotNull(titleRow, "The title group must hold the title row");
            Assert.AreEqual("Active advisories", titleRow.QuerySelector(":scope > h2.dug-panel__title")?.TextContent, "The heading must hold the title text only");
            Assert.AreEqual("· 31", titleRow.QuerySelector(":scope > #count")?.TextContent, "The title content must render in the title row beside the heading");
            Assert.AreEqual("Bar", titleGroup.QuerySelector(":scope > #bar")?.TextContent, "The subtitle content must render in the title group");
            Assert.IsNull(titleRow.QuerySelector("#bar"), "The subtitle content must render below the title row");
            Assert.IsNull(component.Find("h2").QuerySelector("#count"), "The title content must not render inside the heading");
            Assert.AreEqual("Filters", component.Find(".dug-panel__header > .dug-panel__header-content #filters").TextContent, "The header content must stay a sibling of the title group");
        }
    }

    /// <summary>
    /// Verify a panel without title or subtitle content renders the heading alone, directly in the header
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task SectionPanelWithoutTitleFragmentsRendersHeadingAlone()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<SectionPanel>(parameters => parameters.Add(panel => panel.Title, "Findings"));

            Assert.IsEmpty(component.FindAll(".dug-panel__title-group"), "No title group must render without title or subtitle content");
            Assert.IsEmpty(component.FindAll(".dug-panel__title-row"), "No title row must render without title or subtitle content");
            Assert.AreEqual("Findings", component.Find(".dug-panel__header > h2.dug-panel__title").TextContent, "The heading must be a direct child of the header");
        }
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Create a render fragment from markup
    /// </summary>
    /// <param name="markup">Markup</param>
    /// <returns>Fragment</returns>
    private static RenderFragment CreateFragment(string markup)
    {
        return builder => builder.AddMarkupContent(0, markup);
    }

    #endregion // Static methods
}