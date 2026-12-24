using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.UI;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="ObservedImageStateFormatter"/>
/// </summary>
[TestClass]
public class ObservedImageStateFormatterTests
{
    #region Methods

    /// <summary>
    /// Verify every state has its status text
    /// </summary>
    /// <param name="stateReason">State reason</param>
    /// <param name="expectedText">Expected text</param>
    [TestMethod]
    [TestCategory("AC12")]
    [DataRow(ObservedImageStateReason.None, "Enabled")]
    [DataRow(ObservedImageStateReason.DisabledByUser, "Disabled")]
    [DataRow(ObservedImageStateReason.MissingFromAccount, "Missing from account")]
    [DataRow(ObservedImageStateReason.Ignored, "Ignored")]
    public void ObservedImageStateFormatterGetStatusTextReturnsText(ObservedImageStateReason stateReason, string expectedText)
    {
        var text = ObservedImageStateFormatter.GetStatusText(stateReason);

        Assert.AreEqual(expectedText, text, $"The state {stateReason} must read '{expectedText}'");
    }

    #endregion // Methods
}