using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.AspNetCore.Components;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="PageHeader"/>
/// </summary>
[TestClass]
public class PageHeaderTests
{
    #region Methods

    /// <summary>
    /// Verify a header with a title only renders one heading and none of the optional parts
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task PageHeaderTitleOnlyRendersOneHeadingWithoutOptionalParts()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<PageHeader>(parameters => parameters.Add(header => header.Title, "Dashboard"));
            var headings = component.FindAll("h1");

            Assert.HasCount(1, component.FindAll("header.dug-page-header"), "The header must render one header element");
            Assert.HasCount(1, headings, "The header must render exactly one h1");
            Assert.AreEqual("Dashboard", headings[0].TextContent, "The h1 must hold the title");
            Assert.IsEmpty(component.FindAll(".dug-page-header__description"), "No description must render without one");
            Assert.IsEmpty(component.FindAll(".dug-page-header__actions"), "No actions must render without any");
            Assert.IsEmpty(component.FindAll(".dug-page-header__breadcrumb"), "No breadcrumb must render without one");
            Assert.IsEmpty(component.FindAll("[class*=eyebrow]"), "The header must have no eyebrow label");
        }
    }

    /// <summary>
    /// Verify a header with every part renders each one in its place
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    public async Task PageHeaderAllPartsRendersDescriptionActionsBreadcrumbAndTitleContent()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var component = testContext.Render<PageHeader>(parameters => parameters.Add(header => header.Title, "Images")
                                                                                   .Add(header => header.Description, "All observed images")
                                                                                   .Add(header => header.Actions, CreateFragment("<button id=\"act\">Go</button>"))
                                                                                   .Add(header => header.Breadcrumb, CreateFragment("<nav id=\"crumb\">Home</nav>"))
                                                                                   .Add(header => header.TitleContent, CreateFragment("<span id=\"extra\">Beta</span>")));

            Assert.HasCount(1, component.FindAll("h1"), "The header must still render exactly one h1");
            Assert.AreEqual("Images", component.Find("h1").TextContent, "The h1 must hold the title");
            Assert.AreEqual("All observed images", component.Find("p.dug-page-header__description").TextContent, "The description must render below the title");
            Assert.AreEqual("Go", component.Find(".dug-page-header__actions #act").TextContent, "The actions must render in the actions area");
            Assert.AreEqual("Home", component.Find(".dug-page-header__breadcrumb #crumb").TextContent, "The breadcrumb must render in the breadcrumb area");
            Assert.AreEqual("Beta", component.Find(".dug-page-header__title-row #extra").TextContent, "The title content must render in the title row");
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