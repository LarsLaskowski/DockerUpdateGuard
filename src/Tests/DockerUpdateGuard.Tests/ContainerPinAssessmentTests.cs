using DockerUpdateGuard.Data.Entities;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Enums;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="ContainerPinAssessment"/>
/// </summary>
[TestClass]
public class ContainerPinAssessmentTests
{
    #region Methods

    /// <summary>
    /// Verify every state of a pin is derived from the pin and the latest snapshot
    /// </summary>
    /// <param name="hasPin">Is there a pin?</param>
    /// <param name="isSameRepository">Was the pin made for the repository of the current image?</param>
    /// <param name="hasScanRun">Does the snapshot belong to a scan run?</param>
    /// <param name="savedAfterRunStart">Seconds between the start of the run and saving the pin</param>
    /// <param name="message">Assessment message</param>
    /// <param name="status">Assessment status</param>
    /// <param name="availableVersion">Available update version</param>
    /// <param name="expected">Expected state</param>
    [TestMethod]
    [TestCategory("AC11")]
    [DataRow(false, true, true, -60, "Pinned: x", UpdateAssessmentStatus.UpToDate, null, ContainerPinState.None)]
    [DataRow(true, false, true, -60, "Pinned: x", UpdateAssessmentStatus.UpToDate, null, ContainerPinState.OtherRepository)]
    [DataRow(true, false, false, 60, null, UpdateAssessmentStatus.Failed, null, ContainerPinState.OtherRepository)]
    [DataRow(true, true, false, -60, "Pinned: x", UpdateAssessmentStatus.UpToDate, null, ContainerPinState.NotChecked)]
    [DataRow(true, true, true, 60, "Pinned: x", UpdateAssessmentStatus.UpToDate, null, ContainerPinState.NotChecked)]
    [DataRow(true, true, true, -60, "Running the pinned tag", UpdateAssessmentStatus.UpToDate, null, ContainerPinState.NotChecked)]
    [DataRow(true, true, true, -60, null, UpdateAssessmentStatus.UpToDate, null, ContainerPinState.NotChecked)]
    [DataRow(true, true, true, -60, "Pinned: x", UpdateAssessmentStatus.Failed, null, ContainerPinState.NotChecked)]
    [DataRow(true, true, true, -60, "Pinned: x", UpdateAssessmentStatus.ManualReviewRequired, "16.3", ContainerPinState.TagMoved)]
    [DataRow(true, true, true, -60, "Pinned: x", UpdateAssessmentStatus.ManualReviewRequired, null, ContainerPinState.TagMissing)]
    [DataRow(true, true, true, -60, "Pinned: x", UpdateAssessmentStatus.UpdateAvailable, "16.3", ContainerPinState.Applies)]
    [DataRow(true, true, true, -60, "Pinned: x", UpdateAssessmentStatus.UpToDate, null, ContainerPinState.Applies)]
    [DataRow(true, true, true, 0, "Pinned: x", UpdateAssessmentStatus.UpToDate, null, ContainerPinState.Applies)]
    public void ContainerPinAssessmentGetStateMapsSnapshot(bool hasPin,
                                                           bool isSameRepository,
                                                           bool hasScanRun,
                                                           int savedAfterRunStart,
                                                           string? message,
                                                           UpdateAssessmentStatus status,
                                                           string? availableVersion,
                                                           ContainerPinState expected)
    {
        var startedAtUtc = new DateTimeOffset(2026, 03, 04, 12, 00, 00, TimeSpan.Zero);
        var repositoryId = Guid.NewGuid();
        var scanRun = hasScanRun
                          ? new ScanRun
                            {
                                StartedAtUtc = startedAtUtc
                            }
                          : null;
        var snapshot = new ContainerSnapshot
                       {
                           ImageVersion = new ImageVersion
                                          {
                                              RegistryRepositoryId = repositoryId
                                          },
                           ScanRun = scanRun,
                           ScanRunId = scanRun?.Id,
                           UpdateAssessmentMessage = message,
                           UpdateAssessmentStatus = status,
                           AvailableUpdateVersionTag = availableVersion,
                       };
        var pinRepositoryId = isSameRepository ? repositoryId : Guid.NewGuid();
        var pin = hasPin
                      ? new RuntimeContainerTagSelection
                        {
                            RegistryRepositoryId = pinRepositoryId,
                            SelectedAtUtc = startedAtUtc.AddSeconds(savedAfterRunStart),
                            Tag = "16.3",
                        }
                      : null;

        var state = ContainerPinAssessment.GetState(pin, snapshot);

        Assert.AreEqual(expected, state, "The state must follow from the pin and the latest snapshot");
    }

    #endregion // Methods
}