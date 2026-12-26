using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Answer of the application to a request of a <see cref="SignInBrowser"/>
/// </summary>
internal sealed class BrowserResponse
{
    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="response">Response of the application</param>
    /// <param name="body">Body of the response</param>
    public BrowserResponse(HttpResponse response, string body)
    {
        StatusCode = response.StatusCode;
        Location = response.Headers.Location.ToString();
        SetCookies = [.. SetCookieHeaderValue.ParseList(response.Headers.SetCookie)];
        HeaderLength = response.Headers.Sum(GetLineLength);
        Body = body;
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Status code
    /// </summary>
    public int StatusCode { get; }

    /// <summary>
    /// Address of a redirect, empty without one
    /// </summary>
    public string Location { get; }

    /// <summary>
    /// Path of the redirect's address without its query
    /// </summary>
    public string LocationWithoutQuery => Location.Split('?')[0];

    /// <summary>
    /// Cookies the response sets or deletes
    /// </summary>
    public IReadOnlyList<SetCookieHeaderValue> SetCookies { get; }

    /// <summary>
    /// Characters of all header lines, which a proxy keeps in its header buffer
    /// </summary>
    public int HeaderLength { get; }

    /// <summary>
    /// Body
    /// </summary>
    public string Body { get; }

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Count the characters of the lines of a header, one line per value
    /// </summary>
    /// <param name="header">Name and values</param>
    /// <returns>Number of characters, separators and line ends included</returns>
    private static int GetLineLength(KeyValuePair<string, StringValues> header)
    {
        return header.Value.Sum(value => header.Key.Length + (value?.Length ?? 0) + 4);
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Read a query parameter of the redirect's address
    /// </summary>
    /// <param name="name">Name of the parameter</param>
    /// <returns>Value, empty without the parameter</returns>
    public string GetLocationParameter(string name)
    {
        var queryStart = Location.IndexOf('?', StringComparison.Ordinal);
        var parameters = QueryHelpers.ParseQuery(queryStart < 0 ? string.Empty : Location[queryStart..]);

        return parameters.TryGetValue(name, out var values) ? values.ToString() : string.Empty;
    }

    /// <summary>
    /// Get the cookies the response sets, without the ones it deletes, whose name starts with a prefix
    /// </summary>
    /// <param name="prefix">Start of the name</param>
    /// <returns>Cookies</returns>
    public IReadOnlyList<SetCookieHeaderValue> GetNewCookies(string prefix)
    {
        return [.. SetCookies.Where(cookie => cookie.Name.StartsWith(prefix, StringComparison.Ordinal) && cookie.Value.Length > 0)];
    }

    #endregion // Methods
}