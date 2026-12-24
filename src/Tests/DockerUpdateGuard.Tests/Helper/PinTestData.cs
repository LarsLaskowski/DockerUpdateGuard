using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.DockerHub;
using DockerUpdateGuard.Images;
using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Tests.Data;

using NSubstitute;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Input data of the tests of the pinned evaluation
/// </summary>
internal static class PinTestData
{
    #region Static properties

    /// <summary>
    /// Time at which the pins of the tests were made
    /// </summary>
    public static DateTimeOffset PinnedAtUtc { get; } = new(2026, 03, 04, 12, 00, 00, TimeSpan.Zero);

    #endregion // Static properties

    #region Static methods

    /// <summary>
    /// Create an update detection service with the default scanning options and a clock in 2030
    /// </summary>
    /// <returns>Update detection service</returns>
    public static UpdateDetectionService CreateService()
    {
        var clock = Substitute.For<TimeProvider>();

        clock.GetUtcNow().Returns(new DateTimeOffset(2030, 01, 01, 00, 00, 00, TimeSpan.Zero));

        return new UpdateDetectionService(new TestOptionsMonitor<DockerUpdateGuardOptions>(new DockerUpdateGuardOptions()), clock);
    }

    /// <summary>
    /// Create the running image of a test
    /// </summary>
    /// <param name="tag">Running tag</param>
    /// <param name="digest">Running digest</param>
    /// <returns>Image reference</returns>
    public static ImageReference CreateImage(string tag, string? digest)
    {
        return new ImageReference
               {
                   Registry = "docker.io",
                   Repository = "library/postgres",
                   Tag = tag,
                   Digest = digest,
               };
    }

    /// <summary>
    /// Create a registry tag
    /// </summary>
    /// <param name="tag">Tag</param>
    /// <param name="digest">Digest</param>
    /// <param name="day">Day of December 2029 on which the tag was published</param>
    /// <returns>Tag data</returns>
    public static DockerHubTagData CreateTag(string tag, string? digest, int day = 1)
    {
        return new DockerHubTagData
               {
                   Tag = tag,
                   Digest = digest,
                   PublishedAtUtc = new DateTimeOffset(2029, 12, day, 12, 00, 00, TimeSpan.Zero),
               };
    }

    /// <summary>
    /// Create a pin on a tag that the registry finds
    /// </summary>
    /// <param name="tag">Pinned tag</param>
    /// <param name="storedDigest">Digest stored with the pin</param>
    /// <param name="registryDigest">Digest the registry reports for the tag</param>
    /// <returns>Pin data</returns>
    public static UpdatePinData CreatePin(string tag, string? storedDigest, string? registryDigest)
    {
        return new UpdatePinData
               {
                   Tag = tag,
                   Digest = storedDigest,
                   PinnedAtUtc = PinnedAtUtc,
                   RegistryTag = CreateTag(tag, registryDigest),
               };
    }

    #endregion // Static methods
}