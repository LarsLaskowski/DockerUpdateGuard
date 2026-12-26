using DockerUpdateGuard.SignIn;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="ReturnAddress"/>
/// </summary>
[TestClass]
public class ReturnAddressTests
{
    #region Methods

    /// <summary>
    /// Verify only an address that every browser resolves within the application is kept; anything else becomes the root
    /// </summary>
    /// <param name="address">Requested address</param>
    /// <param name="expected">Address to return to</param>
    [TestMethod]
    [TestCategory("AC8")]
    [DataRow("/", "/")]
    [DataRow("/runtime-containers?tag=1.2&page=2", "/runtime-containers?tag=1.2&page=2")]
    [DataRow("/images//details", "/images//details")]
    [DataRow(null, "/")]
    [DataRow("", "/")]
    [DataRow("images", "/")]
    [DataRow("https://other.example/", "/")]
    [DataRow("//other.example", "/")]
    [DataRow("/\\other.example", "/")]
    [DataRow("\\\\other.example", "/")]
    [DataRow("/\t/other.example", "/")]
    [DataRow("/\r\n/other.example", "/")]
    [DataRow("/images\n", "/")]
    public void ReturnAddressNormalizeKeepsOnlyLocalAddresses(string? address, string expected)
    {
        var normalized = ReturnAddress.Normalize(address);

        Assert.AreEqual(expected, normalized, "A user may only be sent back to a page of the application");
    }

    #endregion // Methods
}