using System.Globalization;

using DockerUpdateGuard.DockerHub;
using DockerUpdateGuard.Images.Data;
using DockerUpdateGuard.Images.Enums;
using DockerUpdateGuard.Images.Helper;

namespace DockerUpdateGuard.Images;

/// <summary>
/// Evaluation of a runtime container with a pinned tag
/// </summary>
internal static class PinnedUpdateEvaluator
{
    #region Static methods

    /// <summary>
    /// Evaluate the update state of an image against its pinned tag
    /// </summary>
    /// <param name="currentImage">Current image reference</param>
    /// <param name="availableTags">Available tags</param>
    /// <param name="pin">Pinned tag</param>
    /// <param name="unpinnedResult">Result of the evaluation without the pin</param>
    /// <param name="maximumCandidateCount">Maximum number of tag candidates</param>
    /// <returns>Evaluation result</returns>
    public static UpdateEvaluationResult Evaluate(ImageReference currentImage,
                                                  IReadOnlyList<DockerHubTagData> availableTags,
                                                  UpdatePinData pin,
                                                  UpdateEvaluationResult unpinnedResult,
                                                  int maximumCandidateCount)
    {
        var registryTag = pin.RegistryTag;

        if (registryTag is null)
        {
            return new UpdateEvaluationResult
                   {
                       Status = UpdateEvaluationStatus.NeedsReview,
                       Summary = $"Pinned tag '{pin.Tag}' is no longer available in the registry",
                       Details = "Clear or change the pin",
                       Candidates = [
                                        .. CreateUnpinnedCandidates(unpinnedResult).Take(maximumCandidateCount)
                                    ],
                       IsPinned = true,
                   };
        }

        var registryDigest = NormalizeDigest(registryTag.Digest);
        var pinnedDigest = NormalizeDigest(pin.Digest);
        var targetDigest = registryDigest ?? pinnedDigest;

        if (DigestsMatch(NormalizeDigest(currentImage.Digest), targetDigest))
        {
            return new UpdateEvaluationResult
                   {
                       Status = UpdateEvaluationStatus.UpToDate,
                       Summary = $"Running the pinned tag '{pin.Tag}'",
                       IsPinned = true,
                   };
        }

        UpdateEvaluationResult result;

        if (registryDigest is not null
            && pinnedDigest is not null
            && DigestsMatch(registryDigest, pinnedDigest) == false)
        {
            result = new UpdateEvaluationResult
                     {
                         Status = UpdateEvaluationStatus.NeedsReview,
                         Summary = $"Pinned tag '{pin.Tag}' now points to a different digest",
                         Details = $"The pinned digest was '{pinnedDigest}', the registry now reports '{registryDigest}'. Pin the tag again to confirm the new digest",
                     };
        }
        else
        {
            result = new UpdateEvaluationResult
                     {
                         Status = UpdateEvaluationStatus.UpdateAvailable,
                         Summary = $"Pinned tag '{pin.Tag}' is the update target",
                         Details = CreateTargetDetails(currentImage,
                                                       [.. availableTags, registryTag],
                                                       pin,
                                                       targetDigest),
                     };
        }

        result.RecommendedTag = pin.Tag;
        result.RecommendedDigest = targetDigest;
        result.Candidates = CreatePinnedCandidates(pin,
                                                   registryTag,
                                                   targetDigest,
                                                   result.Summary,
                                                   unpinnedResult,
                                                   maximumCandidateCount);
        result.IsPinned = true;

        return result;
    }

    /// <summary>
    /// Trim a digest, treating a blank one as unknown
    /// </summary>
    /// <param name="digest">Digest</param>
    /// <returns>Trimmed digest, or null when unknown</returns>
    private static string? NormalizeDigest(string? digest)
    {
        return string.IsNullOrWhiteSpace(digest)
                   ? null
                   : digest.Trim();
    }

    /// <summary>
    /// Determine whether two known digests are equal
    /// </summary>
    /// <param name="left">Left digest</param>
    /// <param name="right">Right digest</param>
    /// <returns>True when both digests are known and equal</returns>
    private static bool DigestsMatch(string? left, string? right)
    {
        return left is not null
               && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Copy the candidates of the evaluation without the pin and state why each of them is listed
    /// </summary>
    /// <param name="unpinnedResult">Result of the evaluation without the pin</param>
    /// <returns>Candidates with their reason</returns>
    private static IEnumerable<UpdateCandidateData> CreateUnpinnedCandidates(UpdateEvaluationResult unpinnedResult)
    {
        return unpinnedResult.Candidates.Select(candidate => new UpdateCandidateData
                                                             {
                                                                 Tag = candidate.Tag,
                                                                 Digest = candidate.Digest,
                                                                 PublishedAtUtc = candidate.PublishedAtUtc,
                                                                 Reason = unpinnedResult.Summary,
                                                             });
    }

    /// <summary>
    /// Create the candidate list led by the pinned target
    /// </summary>
    /// <param name="pin">Pinned tag</param>
    /// <param name="registryTag">Registry data of the pinned tag</param>
    /// <param name="targetDigest">Digest of the pinned target, null when unknown</param>
    /// <param name="summary">Summary of the pinned evaluation</param>
    /// <param name="unpinnedResult">Result of the evaluation without the pin</param>
    /// <param name="maximumCandidateCount">Maximum number of tag candidates</param>
    /// <returns>Candidate list</returns>
    private static List<UpdateCandidateData> CreatePinnedCandidates(UpdatePinData pin,
                                                                    DockerHubTagData registryTag,
                                                                    string? targetDigest,
                                                                    string summary,
                                                                    UpdateEvaluationResult unpinnedResult,
                                                                    int maximumCandidateCount)
    {
        List<UpdateCandidateData> candidates = [];

        if (targetDigest is not null)
        {
            candidates.Add(new UpdateCandidateData
                           {
                               Tag = pin.Tag,
                               Digest = targetDigest,
                               PublishedAtUtc = registryTag.PublishedAtUtc,
                               Reason = summary,
                           });
        }

        candidates.AddRange(CreateUnpinnedCandidates(unpinnedResult).Where(candidate => string.Equals(candidate.Tag, pin.Tag, StringComparison.Ordinal) == false));

        return [.. candidates.Take(maximumCandidateCount)];
    }

    /// <summary>
    /// Create the details of a pinned update target
    /// </summary>
    /// <param name="currentImage">Current image reference</param>
    /// <param name="availableTags">Available tags including the registry data of the pinned tag</param>
    /// <param name="pin">Pinned tag</param>
    /// <param name="targetDigest">Digest of the pinned target, null when unknown</param>
    /// <returns>Details text</returns>
    private static string CreateTargetDetails(ImageReference currentImage,
                                              IReadOnlyList<DockerHubTagData> availableTags,
                                              UpdatePinData pin,
                                              string? targetDigest)
    {
        var details = $"Pinned by the user on {pin.PinnedAtUtc.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";

        return IsDowngrade(currentImage, availableTags, pin, targetDigest)
                   ? $"{details}. This is a downgrade from '{currentImage.Tag}'"
                   : details;
    }

    /// <summary>
    /// Determine whether the pinned tag orders below the running tag
    /// </summary>
    /// <param name="currentImage">Current image reference</param>
    /// <param name="availableTags">Available tags including the registry data of the pinned tag</param>
    /// <param name="pin">Pinned tag</param>
    /// <param name="targetDigest">Digest of the pinned target, null when unknown</param>
    /// <returns>True when both tags can be ordered and the pinned one is lower</returns>
    private static bool IsDowngrade(ImageReference currentImage,
                                    IReadOnlyList<DockerHubTagData> availableTags,
                                    UpdatePinData pin,
                                    string? targetDigest)
    {
        if (VersionTagResolutionHelper.TryCompareVersionLineTags(pin.Tag, currentImage.Tag, out var lineComparison))
        {
            return lineComparison < 0;
        }

        List<VersionTagCandidateData> candidates = [
                                                       .. availableTags.Select(tag => new VersionTagCandidateData
                                                                                      {
                                                                                          Tag = tag.Tag,
                                                                                          Digest = tag.Digest,
                                                                                          PublishedAtUtc = tag.PublishedAtUtc,
                                                                                      })
                                                   ];
        var currentVersionTag = VersionTagResolutionHelper.ResolveDisplayVersionTag(currentImage.Tag, currentImage.Digest, candidates);
        var pinnedVersionTag = VersionTagResolutionHelper.ResolveDisplayVersionTag(pin.Tag, targetDigest, candidates);

        if (currentVersionTag is null || pinnedVersionTag is null)
        {
            return false;
        }

        if (VersionTagResolutionHelper.TryCompareVersionTags(pinnedVersionTag, currentVersionTag, out var comparison))
        {
            return comparison < 0;
        }

        return VersionTagResolutionHelper.IsMatchingYearPrefixedVariantFamily(currentVersionTag, pinnedVersionTag)
               && VersionTagResolutionHelper.IsMatchingYearPrefixedLine(currentVersionTag, pinnedVersionTag)
               && VersionTagResolutionHelper.CompareYearPrefixedTags(pinnedVersionTag, currentVersionTag) < 0;
    }

    #endregion // Static methods
}