using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

namespace DockerUpdateGuard.Components.Layout;

/// <summary>
/// Application navigation, rendered as the header row and as the list of the drawer
/// </summary>
public sealed partial class NavMenu : IDisposable
{
    #region Fields

    /// <summary>
    /// Rendered links by link target
    /// </summary>
    private readonly Dictionary<string, ElementReference> _entryReferences = [];

    /// <summary>
    /// Current location relative to the base address
    /// </summary>
    private string _relativePath = string.Empty;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Navigation state to render
    /// </summary>
    [Parameter]
    [EditorRequired]
    public NavigationViewData Navigation { get; set; } = null!;

    /// <summary>
    /// Callback invoked when a navigation entry is selected
    /// </summary>
    [Parameter]
    public EventCallback OnEntrySelected { get; set; }

    /// <summary>
    /// Navigation manager
    /// </summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = null!;

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Determine whether the navigation entry with the given link target is the active one
    /// </summary>
    /// <param name="href">Link target of the entry, relative to the base address</param>
    /// <param name="relativePath">Current location relative to the base address</param>
    /// <returns>True when the entry is the active one</returns>
    internal static bool IsActive(string href, string relativePath)
    {
        var path = relativePath;
        var cut = path.IndexOfAny(['?', '#']);

        if (cut >= 0)
        {
            path = path[..cut];
        }

        if (path.EndsWith('/'))
        {
            path = path[..^1];
        }

        if (href.Length == 0)
        {
            return path.Length == 0;
        }

        return path.Equals(href, StringComparison.OrdinalIgnoreCase)
               || path.StartsWith(href + "/", StringComparison.OrdinalIgnoreCase);
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Move the keyboard focus to the first entry
    /// </summary>
    /// <returns>Task that completes when the focus request was made</returns>
    internal ValueTask FocusFirstEntryAsync()
    {
        var first = GetEntries().First();

        if (_entryReferences.TryGetValue(first.Href, out var reference) == false)
        {
            return ValueTask.CompletedTask;
        }

        return reference.FocusAsync();
    }

    /// <summary>
    /// Get the entries to show, in order
    /// </summary>
    /// <returns>Entries as link target and label</returns>
    private IEnumerable<(string Href, string Label)> GetEntries()
    {
        yield return (string.Empty, "Dashboard");

        if (Navigation.ShowMyImages)
        {
            yield return ("my-images", "My Images");
        }

        yield return ("observed-images", "Observed Images");
        yield return ("runtime-containers", "Runtime Containers");
        yield return ("docker-instances", "Docker Instances");

        if (Navigation.ShowBaseImages)
        {
            yield return ("base-images", "Base Images");
        }

        yield return ("vulnerabilities", "Vulnerabilities");
        yield return ("scan-history", "Scan History");
    }

    /// <summary>
    /// Re-render for the new location
    /// </summary>
    /// <param name="sender">Event sender</param>
    /// <param name="args">Navigation event arguments</param>
    private void OnLocationChanged(object? sender, LocationChangedEventArgs args)
    {
        _relativePath = NavigationManager.ToBaseRelativePath(args.Location);

        _ = InvokeAsync(StateHasChanged);
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        _relativePath = NavigationManager.ToBaseRelativePath(NavigationManager.Uri);
        NavigationManager.LocationChanged += OnLocationChanged;
    }

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        _relativePath = NavigationManager.ToBaseRelativePath(NavigationManager.Uri);
    }

    #endregion // ComponentBase

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        NavigationManager.LocationChanged -= OnLocationChanged;
    }

    #endregion // IDisposable
}