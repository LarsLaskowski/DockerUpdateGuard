using DockerUpdateGuard.Data.Entities;

namespace DockerUpdateGuard.Data.Tests;

/// <summary>
/// Tests for <see cref="ObservedImage"/>
/// </summary>
[TestClass]
public class ObservedImageTests
{
    #region Fields

    /// <summary>
    /// Timestamp of the seeded state
    /// </summary>
    private static readonly DateTimeOffset _before = new(2026, 1, 10, 8, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Timestamp of the state change
    /// </summary>
    private static readonly DateTimeOffset _changedAt = new(2026, 2, 20, 9, 30, 0, TimeSpan.Zero);

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify setting a state keeps the enabled flag, the reason and both timestamps in step, and repairs an inconsistent row
    /// </summary>
    /// <param name="previousEnabled">Enabled flag before the change</param>
    /// <param name="previousReason">Reason before the change</param>
    /// <param name="stateReason">Reason to set</param>
    /// <param name="expectedEnabled">Expected enabled flag</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow(true, ObservedImageStateReason.None, ObservedImageStateReason.DisabledByUser, false)]
    [DataRow(true, ObservedImageStateReason.None, ObservedImageStateReason.MissingFromAccount, false)]
    [DataRow(false, ObservedImageStateReason.MissingFromAccount, ObservedImageStateReason.Ignored, false)]
    [DataRow(false, ObservedImageStateReason.Ignored, ObservedImageStateReason.None, true)]
    [DataRow(false, ObservedImageStateReason.None, ObservedImageStateReason.None, true)]
    [DataRow(true, ObservedImageStateReason.DisabledByUser, ObservedImageStateReason.DisabledByUser, false)]
    public void ObservedImageSetStateKeepsFlagAndReasonInStep(bool previousEnabled, ObservedImageStateReason previousReason, ObservedImageStateReason stateReason, bool expectedEnabled)
    {
        var observedImage = CreateImage(previousEnabled, previousReason);

        observedImage.SetState(stateReason, _changedAt);

        Assert.AreEqual(stateReason, observedImage.StateReason, "The reason must be the one set");
        Assert.AreEqual(expectedEnabled, observedImage.IsEnabled, "Only an image without a reason is enabled");
        Assert.AreEqual(_changedAt, observedImage.StateChangedAtUtc, "The state change time must be recorded");
        Assert.AreEqual(_changedAt, observedImage.UpdatedAtUtc, "The update time must follow the state change");
    }

    /// <summary>
    /// Verify setting the state an image already has changes nothing
    /// </summary>
    /// <param name="isEnabled">Enabled flag</param>
    /// <param name="stateReason">Reason</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow(true, ObservedImageStateReason.None)]
    [DataRow(false, ObservedImageStateReason.DisabledByUser)]
    [DataRow(false, ObservedImageStateReason.Ignored)]
    public void ObservedImageSetStateSameStateChangesNothing(bool isEnabled, ObservedImageStateReason stateReason)
    {
        var observedImage = CreateImage(isEnabled, stateReason);

        observedImage.SetState(stateReason, _changedAt);

        Assert.AreEqual(isEnabled, observedImage.IsEnabled, "The flag must stay");
        Assert.AreEqual(stateReason, observedImage.StateReason, "The reason must stay");
        Assert.AreEqual(_before, observedImage.StateChangedAtUtc, "The state change time must stay");
        Assert.AreEqual(_before, observedImage.UpdatedAtUtc, "The update time must stay");
    }

    #endregion // Methods

    #region Static methods

    /// <summary>
    /// Create an observed image in a state
    /// </summary>
    /// <param name="isEnabled">Enabled flag</param>
    /// <param name="stateReason">Reason</param>
    /// <returns>Observed image</returns>
    private static ObservedImage CreateImage(bool isEnabled, ObservedImageStateReason stateReason)
    {
        return new ObservedImage
               {
                   IsEnabled = isEnabled,
                   StateReason = stateReason,
                   StateChangedAtUtc = _before,
                   UpdatedAtUtc = _before,
               };
    }

    #endregion // Static methods
}