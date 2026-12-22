using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Images.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="ImageConfigurationTimeout"/>
/// </summary>
[TestClass]
public class ImageConfigurationTimeoutTests
{
    #region Constants

    /// <summary>
    /// Message of a timed out image configuration lookup
    /// </summary>
    private const string TimeoutMessage = "Reading the image configuration of 'docker.io/library/app:latest' timed out after 30 seconds while fetching the manifest (DockerUpdateGuard:DockerHub:RequestTimeoutSeconds)";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Verify the longest reference with the longest step stays within the length limit and carries no digest
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void ImageConfigurationTimeoutDescribeFailureLongestReferenceStaysWithinLimit()
    {
        var reference = new ImageReference
                        {
                            Registry = new string('r', 200),
                            Repository = new string('p', 300),
                            Tag = new string('t', 200),
                            Digest = new string('d', 255),
                        };
        var name = $"{reference.Registry}/{reference.Repository}:{reference.Tag}";
        var exception = new RegistryStepTimeoutException("fetching the configuration blob", new OperationCanceledException());

        var message = ImageConfigurationTimeout.DescribeFailure($"Image configuration lookup failed for '{reference.FullReference}'",
                                                                "timed out after 300 seconds",
                                                                exception,
                                                                reference);

        Assert.AreEqual($"Reading the image configuration of '{name}' timed out after 300 seconds while fetching the configuration blob (DockerUpdateGuard:DockerHub:RequestTimeoutSeconds)",
                        message,
                        "The message must name the reference without its digest, the step and the setting");
        Assert.IsLessThanOrEqualTo(name.Length + 160, message.Length, "The message must stay at most 160 characters longer than the reference");
    }

    /// <summary>
    /// Verify every other failure keeps the message of the operation followed by the fixed reason
    /// </summary>
    /// <param name="failure">Kind of the failure</param>
    /// <param name="hasReference">Whether the failed operation is an image configuration lookup</param>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("transport", true)]
    [DataRow("timeout without step", true)]
    [DataRow("step timeout", false)]
    public void ImageConfigurationTimeoutDescribeFailureOtherFailureKeepsMessage(string failure, bool hasReference)
    {
        Exception exception = failure switch
                              {
                                  "transport" => new HttpRequestException("Connection refused"),
                                  "timeout without step" => new TimeoutException(),
                                  _ => new RegistryStepTimeoutException("fetching the manifest", new OperationCanceledException()),
                              };
        var reference = hasReference
                            ? new ImageReference
                              {
                                  Registry = "docker.io",
                                  Repository = "library/app",
                              }
                            : null;

        var message = ImageConfigurationTimeout.DescribeFailure("Tag lookup failed for 'library/app'", "some reason", exception, reference);

        Assert.AreEqual("Tag lookup failed for 'library/app': some reason", message, "Only a step timeout of the image configuration lookup may get the new text");
    }

    /// <summary>
    /// Verify only a line holding the message of a timed out image configuration lookup is recognized
    /// </summary>
    /// <param name="scanMessage">Scan message</param>
    /// <param name="expected">Whether a timeout is reported</param>
    [TestMethod]
    [TestCategory("AC5")]
    [DataRow(TimeoutMessage, true)]
    [DataRow("Tag metadata lookup failed\r\n" + TimeoutMessage, true)]
    [DataRow("Tag metadata lookup failed\n" + TimeoutMessage, true)]
    [DataRow("Trivy scan timed out after 300 seconds", false)]
    [DataRow("Image configuration lookup failed for 'docker.io/library/app:latest': timed out after 30 seconds", false)]
    [DataRow("Reading the image configuration of 'docker.io/library/app:latest' failed", false)]
    [DataRow("Tag metadata lookup failed (DockerUpdateGuard:DockerHub:RequestTimeoutSeconds)", false)]
    [DataRow(null, false)]
    [DataRow("", false)]
    public void ImageConfigurationTimeoutIsReportedInRecognizesOnlyItsMessage(string? scanMessage, bool expected)
    {
        var reported = ImageConfigurationTimeout.IsReportedIn(scanMessage);

        Assert.AreEqual(expected, reported, "The guidance may only follow a timed out image configuration lookup");
    }

    #endregion // Methods
}