using AngleSharp.Dom;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Assertions on the MudBlazor color class of a rendered link, shared by the render tests
/// </summary>
internal static class LinkColorAssert
{
    #region Static methods

    /// <summary>
    /// Assert the link renders MudBlazor's default color class, so the project class decides its color
    /// </summary>
    /// <param name="link">Rendered link, or <c>null</c> when it was not found</param>
    /// <param name="description">Name of the link for the assert messages</param>
    public static void AssertUsesDefaultColor(IElement? link, string description)
    {
        Assert.IsNotNull(link, $"The {description} must be rendered");

        var classes = link.ClassList.ToList();

        Assert.Contains("mud-default-text", classes, $"The {description} must render the default color class");
        Assert.DoesNotContain("mud-primary-text", classes, $"The {description} must not render the primary color class");
        Assert.DoesNotContain("mud-inherit-text", classes, $"The {description} must not render the inherit color class");
    }

    #endregion // Static methods
}