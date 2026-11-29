using System.Text.Json;

namespace DockerUpdateGuard.Infrastructure;

/// <summary>
/// Reads a list of strings from a property of an external JSON object and leaves out every item that is not a string
/// </summary>
internal static class JsonStringListReader
{
    #region Methods

    /// <summary>
    /// Read the string items of an array property in order, with control characters replaced and blank items left out
    /// </summary>
    /// <param name="element">JSON object that holds the property</param>
    /// <param name="propertyName">Name of the array property</param>
    /// <returns>String items, empty when the property is missing or not an array</returns>
    public static string[] ReadStrings(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var property) == false
            || property.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return [
                   .. property.EnumerateArray()
                              .Where(item => item.ValueKind == JsonValueKind.String)
                              .Select(item => ResponseBodyExcerpt.ReplaceControlCharacters(item.GetString()))
                              .Where(value => string.IsNullOrWhiteSpace(value) == false)
                              .Cast<string>()
               ];
    }

    #endregion // Methods
}