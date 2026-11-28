using System.Text.Json;

using DockerUpdateGuard.Infrastructure;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="JsonStringListReader"/>
/// </summary>
[TestClass]
public class JsonStringListReaderTests
{
    #region Tests

    /// <summary>
    /// Verify an item that is no string is left out and the string items keep their order
    /// </summary>
    /// <param name="itemJson">JSON of the item that is no string</param>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("7")]
    [DataRow("1.5")]
    [DataRow("true")]
    [DataRow("false")]
    [DataRow("null")]
    [DataRow("{ \"a\": \"b\" }")]
    [DataRow("[\"x\"]")]
    public void JsonStringListReaderReadStringsWhenItemIsNoStringSkipsIt(string itemJson)
    {
        using var document = JsonDocument.Parse($$"""{ "list": ["one", {{itemJson}}, "two", {{itemJson}}] }""");

        var result = JsonStringListReader.ReadStrings(document.RootElement, "list");

        Assert.AreSequenceEqual(["one", "two"], result, $"An item {itemJson} that is no string must be left out and the others kept in order");
    }

    /// <summary>
    /// Verify a missing property and a property that is no array give an empty list
    /// </summary>
    /// <param name="json">JSON object</param>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("{}")]
    [DataRow("""{ "list": "text" }""")]
    [DataRow("""{ "list": 7 }""")]
    [DataRow("""{ "list": {} }""")]
    [DataRow("""{ "list": null }""")]
    public void JsonStringListReaderReadStringsWhenPropertyIsNoArrayReturnsEmpty(string json)
    {
        using var document = JsonDocument.Parse(json);

        var result = JsonStringListReader.ReadStrings(document.RootElement, "list");

        Assert.IsEmpty(result, $"The input {json} must give an empty list");
    }

    /// <summary>
    /// Verify control characters are replaced and items that are blank afterwards are left out
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void JsonStringListReaderReadStringsReplacesControlCharactersAndDropsBlankItems()
    {
        var json = """{ "list": ["A=1\u000A2\u202E3", "\u001B", "", "   ", "plain"] }""";

        Assert.Contains("\\u000A", json, "The test input must carry the escaped line feed");
        Assert.Contains("\\u202E", json, "The test input must carry the escaped format character");

        using var document = JsonDocument.Parse(json);

        var result = JsonStringListReader.ReadStrings(document.RootElement, "list");

        Assert.AreSequenceEqual(["A=1 2 3", "plain"], result, "Control characters must be replaced and blank results left out");
    }

    /// <summary>
    /// Verify an element that is no JSON object throws as the property lookup of the registry body does
    /// </summary>
    /// <param name="json">JSON of the element that is no object</param>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("[]")]
    [DataRow("\"text\"")]
    [DataRow("7")]
    public void JsonStringListReaderReadStringsWhenElementIsNoObjectThrows(string json)
    {
        using var document = JsonDocument.Parse(json);
        var element = document.RootElement;

        Assert.ThrowsExactly<InvalidOperationException>(() => JsonStringListReader.ReadStrings(element, "list"),
                                                        $"The element {json} that is no object must throw so the call fails as before");
    }

    #endregion // Tests
}