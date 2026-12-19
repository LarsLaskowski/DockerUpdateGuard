using DockerUpdateGuard.DockerHub;
using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Images.Helper;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="RegistryTagQueryHelper"/>
/// </summary>
[TestClass]
public class RegistryTagQueryHelperTests
{
    #region Methods

    /// <summary>
    /// Verify a lower version line of the minimum's family is not inspected by name
    /// </summary>
    /// <param name="tag">Listed tag name</param>
    /// <param name="expected">Whether the tag is inspected</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow("10.4-trixie", false)]
    [DataRow("18.9-trixie", false)]
    [DataRow("19.0-trixie", false)]
    [DataRow("19.1-rc1-trixie", false)]
    [DataRow("19.1-trixie", true)]
    [DataRow("19.2-trixie", true)]
    [DataRow("20.0-trixie", true)]
    public void RegistryTagQueryHelperShouldInspectTagNameSkipsLowerVersionLineOfFamily(string tag, bool expected)
    {
        var options = new RegistryTagQueryOptions
                      {
                          CurrentTag = "19.1-trixie",
                          MinimumVersionTag = "19.1-trixie",
                      };

        var shouldInspect = RegistryTagQueryHelper.ShouldInspectTagName(tag, options);

        Assert.AreEqual(expected,
                        shouldInspect,
                        $"'{tag}' behind the minimum '19.1-trixie' must be {(expected ? "inspected" : "skipped before inspection")}");
    }

    /// <summary>
    /// Verify a lower version line of the family is dropped unless it carries the running digest
    /// </summary>
    [TestMethod]
    [TestCategory("AC9")]
    public void RegistryTagQueryHelperShouldKeepTagDropsLowerVersionLineUnlessRunningDigest()
    {
        var options = new RegistryTagQueryOptions
                      {
                          CurrentDigest = "sha256:cur",
                          CurrentTag = "19.1-trixie",
                          MinimumVersionTag = "19.1-trixie",
                      };

        var keepsOther = RegistryTagQueryHelper.ShouldKeepTag(new DockerHubTagData
                                                              {
                                                                  Tag = "18.9-trixie",
                                                                  Digest = "sha256:other"
                                                              },
                                                              options);
        var keepsRunning = RegistryTagQueryHelper.ShouldKeepTag(new DockerHubTagData
                                                                {
                                                                    Tag = "18.9-trixie",
                                                                    Digest = "sha256:cur"
                                                                },
                                                                options);

        Assert.IsFalse(keepsOther,
                       "A lower version line without the running digest must not be kept");
        Assert.IsTrue(keepsRunning,
                      "A lower version line that carries the running digest must be kept");
    }

    /// <summary>
    /// Verify tags of another family or another form are kept against a version line minimum
    /// </summary>
    /// <param name="tag">Candidate tag</param>
    /// <param name="expected">Whether the candidate is kept</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow("18.9-alpine", true)]
    [DataRow("18.9-bookworm", true)]
    [DataRow("18.9", true)]
    [DataRow("18-trixie", true)]
    [DataRow("latest", true)]
    [DataRow("18.9-trixie", false)]
    [DataRow("19.1-trixie", true)]
    public void RegistryTagQueryHelperShouldKeepVersionCandidateKeepsOtherFamilyAndForms(string tag, bool expected)
    {
        var keeps = RegistryTagQueryHelper.ShouldKeepVersionCandidate(tag, "19.1-trixie");

        Assert.AreEqual(expected,
                        keeps,
                        $"'{tag}' against the minimum '19.1-trixie' must be {(expected ? "kept" : "dropped")}");
    }

    #endregion // Methods
}