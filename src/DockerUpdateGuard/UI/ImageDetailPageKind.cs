namespace DockerUpdateGuard.UI;

/// <summary>
/// Kind of image detail page that renders the shared image detail view
/// </summary>
public enum ImageDetailPageKind
{
    /// <summary>
    /// No page kind set
    /// </summary>
    NotSet = 0,

    /// <summary>
    /// My image detail page
    /// </summary>
    MyImage,

    /// <summary>
    /// Observed image detail page
    /// </summary>
    ObservedImage
}