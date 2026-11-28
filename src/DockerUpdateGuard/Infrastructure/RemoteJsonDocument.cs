using System.Text.Json;

namespace DockerUpdateGuard.Infrastructure;

/// <summary>
/// Parses a remote JSON response and refuses a body whose strings do not decode as Unicode text or, where asked, whose root is not of the expected kind; a parse failure carries no remote text
/// </summary>
internal static class RemoteJsonDocument
{
    #region Constants

    /// <summary>
    /// Message of the exception for a JSON string that does not decode
    /// </summary>
    private const string UndecodableStringMessage = "A JSON string of the remote response does not decode as Unicode text";

    /// <summary>
    /// Message of the exception for a response whose root is not a JSON object
    /// </summary>
    private const string NotAnObjectMessage = "The remote response is not a JSON object";

    /// <summary>
    /// Message of the exception for a response whose root is not a JSON array
    /// </summary>
    private const string NotAnArrayMessage = "The remote response is not a JSON array";

    #endregion // Constants

    #region Static methods

    /// <summary>
    /// Parse a stream into a JSON document and verify that every string decodes
    /// </summary>
    /// <param name="stream">Stream to parse</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Parsed document</returns>
    public static async Task<JsonDocument> ParseAsync(Stream stream, CancellationToken cancellationToken)
    {
        var document = await ExternalJson.ParseAsync(stream, cancellationToken).ConfigureAwait(false);

        try
        {
            EnsureStringsDecode(document.RootElement);
        }
        catch (InvalidOperationException exception)
        {
            document.Dispose();

            throw new JsonException(UndecodableStringMessage, exception);
        }

        return document;
    }

    /// <summary>
    /// Parse a stream into a JSON document whose root is an object and verify that every string decodes
    /// </summary>
    /// <param name="stream">Stream to parse</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Parsed document</returns>
    public static Task<JsonDocument> ParseObjectAsync(Stream stream, CancellationToken cancellationToken)
    {
        return ParseRootAsync(stream, JsonValueKind.Object, NotAnObjectMessage, cancellationToken);
    }

    /// <summary>
    /// Parse a stream into a JSON document whose root is an array and verify that every string decodes
    /// </summary>
    /// <param name="stream">Stream to parse</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Parsed document</returns>
    public static Task<JsonDocument> ParseArrayAsync(Stream stream, CancellationToken cancellationToken)
    {
        return ParseRootAsync(stream, JsonValueKind.Array, NotAnArrayMessage, cancellationToken);
    }

    /// <summary>
    /// Parse a stream into a JSON document, verify that every string decodes and that the root is of the expected kind
    /// </summary>
    /// <param name="stream">Stream to parse</param>
    /// <param name="rootKind">Expected kind of the root</param>
    /// <param name="refusalMessage">Message of the exception for a root of another kind</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Parsed document</returns>
    private static async Task<JsonDocument> ParseRootAsync(Stream stream, JsonValueKind rootKind, string refusalMessage, CancellationToken cancellationToken)
    {
        var document = await ParseAsync(stream, cancellationToken).ConfigureAwait(false);

        if (document.RootElement.ValueKind != rootKind)
        {
            document.Dispose();

            throw new JsonException(refusalMessage);
        }

        return document;
    }

    /// <summary>
    /// Verify that every string value and property name of an element decodes
    /// </summary>
    /// <param name="element">Element to walk</param>
    private static void EnsureStringsDecode(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                {
                    _ = element.GetString();
                }
                break;

            case JsonValueKind.Object:
                {
                    foreach (var property in element.EnumerateObject())
                    {
                        _ = property.Name;

                        EnsureStringsDecode(property.Value);
                    }
                }
                break;

            case JsonValueKind.Array:
                {
                    foreach (var item in element.EnumerateArray())
                    {
                        EnsureStringsDecode(item);
                    }
                }
                break;
        }
    }

    #endregion // Static methods
}