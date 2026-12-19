using System.Globalization;
using System.Text.RegularExpressions;

using DockerUpdateGuard.Images.Data;

namespace DockerUpdateGuard.Images.Helper;

/// <summary>
/// Helper for resolving semantic version tags behind alias tags
/// </summary>
public static partial class VersionTagResolutionHelper
{
    #region Const fields

    /// <summary>
    /// Regular-expression group name for the variant suffix
    /// </summary>
    private const string SuffixGroupName = "suffix";

    /// <summary>
    /// Known pre-release identifiers that order below their general-availability release
    /// </summary>
    private static readonly HashSet<string> _preReleaseIdentifiers = [
                                                                         with(StringComparer.OrdinalIgnoreCase),
                                                                         "alpha",
                                                                         "beta",
                                                                         "rc",
                                                                         "pre",
                                                                         "preview",
                                                                         "dev",
                                                                         "snapshot",
                                                                         "nightly",
                                                                         "canary",
                                                                         "milestone",
                                                                         "ea"
                                                                     ];

    #endregion // Const fields

    #region Regular expressions

    /// <summary>
    /// Strict numeric version-tag pattern
    /// </summary>
    /// <returns>Compiled regular expression</returns>
    [GeneratedRegex("^[vV]?(?<major>\\d+)\\.(?<minor>\\d+)\\.(?<patch>\\d+)(?<suffix>-.+)?$",
                    RegexOptions.CultureInvariant,
                    100)]
    private static partial Regex NumericVersionTagExpression();

    /// <summary>
    /// Numeric version-line tag pattern
    /// </summary>
    /// <returns>Compiled regular expression</returns>
    [GeneratedRegex("^[vV]?(?<major>\\d+)\\.(?<minor>\\d+)(?<suffix>-.+)?$",
                    RegexOptions.CultureInvariant,
                    100)]
    private static partial Regex NumericVersionLineTagExpression();

    /// <summary>
    /// Year-prefixed version-tag pattern
    /// </summary>
    /// <returns>Compiled regular expression</returns>
    [GeneratedRegex("^(?<year>\\d{4})-(?<suffix>.+)$",
                    RegexOptions.CultureInvariant | RegexOptions.IgnoreCase,
                    100)]
    private static partial Regex YearPrefixedTagExpression();

    #endregion // Regular expressions

    #region Methods

    /// <summary>
    /// Resolve the semantic version tag behind an alias tag with the same digest
    /// </summary>
    /// <param name="currentTag">Current tag</param>
    /// <param name="currentDigest">Current digest</param>
    /// <param name="candidates">Available candidates</param>
    /// <param name="preferredVariantFamilySourceTag">Optional concrete tag whose variant family is preferred among digest-matching candidates</param>
    /// <returns>Resolved semantic version tag or null</returns>
    public static string? ResolveAliasVersionTag(string currentTag,
                                                 string? currentDigest,
                                                 IEnumerable<VersionTagCandidateData> candidates,
                                                 string? preferredVariantFamilySourceTag = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currentTag);
        ArgumentNullException.ThrowIfNull(candidates);

        if (TryParseVersionTag(currentTag, out _))
        {
            return null;
        }

        var candidateList = candidates.Where(entity => string.IsNullOrWhiteSpace(entity.Tag) == false)
                                      .ToList();
        var currentTagCandidate = candidateList.FirstOrDefault(entity => string.Equals(entity.Tag,
                                                                                       currentTag,
                                                                                       StringComparison.OrdinalIgnoreCase)
                                                                         && string.Equals(entity.Digest ?? string.Empty,
                                                                                          currentDigest ?? string.Empty,
                                                                                          StringComparison.OrdinalIgnoreCase))
                                      ?? candidateList.FirstOrDefault(entity => string.Equals(entity.Tag,
                                                                                              currentTag,
                                                                                              StringComparison.OrdinalIgnoreCase));
        var digest = string.IsNullOrWhiteSpace(currentDigest) == false
                         ? currentDigest
                         : currentTagCandidate?.Digest;
        var restrictToVersionLine = TryParseVersionLineTag(currentTag,
                                                           out _,
                                                           out _,
                                                           out _);

        if (string.IsNullOrWhiteSpace(digest))
        {
            return null;
        }

        var preferredVariantFamilyKey = ResolvePreferredVariantFamilyKey(preferredVariantFamilySourceTag);

        return candidateList.Where(entity => string.Equals(entity.Digest,
                                                           digest,
                                                           StringComparison.OrdinalIgnoreCase)
                                             && string.Equals(entity.Tag,
                                                              currentTag,
                                                              StringComparison.OrdinalIgnoreCase) == false
                                             && TryParseVersionTag(entity.Tag,
                                                                   out _)
                                             && (restrictToVersionLine == false
                                                 || IsMatchingVersionLineTag(currentTag, entity.Tag)))
                            .Select(entity => new
                                              {
                                                  Candidate = entity,
                                                  Version = ParseVersionTag(entity.Tag),
                                              })
                            .OrderByDescending(entity => IsPreferredVariantFamilyCandidate(entity.Candidate.Tag, preferredVariantFamilyKey))
                            .ThenByDescending(entity => IsPlainVersionTagCandidate(entity.Candidate.Tag))
                            .ThenByDescending(entity => entity.Candidate.PublishedAtUtc)
                            .ThenByDescending(entity => entity.Version)
                            .Select(entity => entity.Candidate.Tag)
                            .FirstOrDefault();
    }

    /// <summary>
    /// Resolve a version tag suitable for UI display
    /// </summary>
    /// <param name="tag">Tag to display</param>
    /// <param name="digest">Digest to display</param>
    /// <param name="candidates">Available candidates</param>
    /// <param name="preferredVariantFamilySourceTag">Optional concrete tag whose variant family is preferred among digest-matching candidates</param>
    /// <returns>Displayable semantic version tag or null</returns>
    public static string? ResolveDisplayVersionTag(string tag,
                                                   string? digest,
                                                   IEnumerable<VersionTagCandidateData> candidates,
                                                   string? preferredVariantFamilySourceTag = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);
        ArgumentNullException.ThrowIfNull(candidates);

        return IsDisplayableSpecificVersionTag(tag)
                   ? tag
                   : ResolveAliasVersionTag(tag,
                                            digest,
                                            candidates,
                                            preferredVariantFamilySourceTag);
    }

    /// <summary>
    /// Determine whether a tag can be displayed as a concrete version tag
    /// </summary>
    /// <param name="value">Candidate tag value</param>
    /// <returns>True when the tag is a supported concrete version tag</returns>
    public static bool IsDisplayableSpecificVersionTag(string value)
    {
        return TryParseVersionTag(value, out _)
               || TryParseYearPrefixedTag(value, out _, out _);
    }

    /// <summary>
    /// Determine whether a concrete version tag carries a pre-release identifier
    /// </summary>
    /// <param name="value">Candidate tag value</param>
    /// <returns>True when the tag is a recognized pre-release version tag</returns>
    public static bool IsPreReleaseVersionTag(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        var match = NumericVersionTagExpression().Match(value.Trim());

        if (match.Success == false)
        {
            return false;
        }

        ParseSuffixOrdering(match.Groups[SuffixGroupName].Value,
                            out _,
                            out var hasPreRelease,
                            out _);

        return hasPreRelease;
    }

    /// <summary>
    /// Determine whether a concrete version tag belongs to the same version line
    /// </summary>
    /// <param name="tag">Current exact or channel tag</param>
    /// <param name="candidateTag">Candidate concrete tag</param>
    /// <returns>True when the candidate belongs to the same version line and variant family</returns>
    public static bool IsMatchingVersionLineTag(string tag, string candidateTag)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);
        ArgumentException.ThrowIfNullOrWhiteSpace(candidateTag);

        if (TryParseVersionTagComponents(tag, out var version, out var variantFamilyKey))
        {
            return TryParseVersionTagComponents(candidateTag, out var candidateVersion, out var candidateVariantFamilyKey)
                   && candidateVersion.Major == version.Major
                   && candidateVersion.Minor == version.Minor
                   && string.Equals(candidateVariantFamilyKey,
                                    variantFamilyKey,
                                    StringComparison.OrdinalIgnoreCase);
        }

        return TryParseVersionLineTag(tag, out var major, out var minor, out variantFamilyKey)
               && TryParseVersionTagComponents(candidateTag, out var lineCandidateVersion, out var lineCandidateVariantFamilyKey)
               && lineCandidateVersion.Major == major
               && lineCandidateVersion.Minor == minor
               && string.Equals(lineCandidateVariantFamilyKey,
                                variantFamilyKey,
                                StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Compare two concrete version tags from the same variant family
    /// </summary>
    /// <param name="left">Left concrete tag</param>
    /// <param name="right">Right concrete tag</param>
    /// <param name="comparison">Comparison result</param>
    /// <returns>True when both tags are concrete versions from the same family</returns>
    public static bool TryCompareVersionTags(string left, string right, out int comparison)
    {
        comparison = 0;

        ArgumentException.ThrowIfNullOrWhiteSpace(left);
        ArgumentException.ThrowIfNullOrWhiteSpace(right);

        if (TryParseVersionTagComponents(left, out var leftVersion, out var leftVariantFamilyKey) == false
            || TryParseVersionTagComponents(right, out var rightVersion, out var rightVariantFamilyKey) == false
            || string.Equals(leftVariantFamilyKey,
                             rightVariantFamilyKey,
                             StringComparison.OrdinalIgnoreCase) == false)
        {
            return false;
        }

        comparison = leftVersion.CompareTo(rightVersion);

        if (comparison != 0)
        {
            return true;
        }

        comparison = CompareVariantSuffixes(GetVersionTagSuffix(left), GetVersionTagSuffix(right));

        return true;
    }

    /// <summary>
    /// Attempt to parse a numeric version line tag such as 19.0-trixie into its version and raw suffix
    /// </summary>
    /// <param name="value">Candidate tag value</param>
    /// <param name="version">Parsed major and minor version</param>
    /// <param name="suffix">Raw suffix without its leading dash, empty when the tag has none</param>
    /// <returns>True when the value is a version line tag</returns>
    public static bool TryParseVersionLineTag(string value, out Version version, out string suffix)
    {
        version = new Version();
        suffix = string.Empty;

        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        var match = NumericVersionLineTagExpression().Match(value.Trim());

        if (match.Success == false
            || int.TryParse(match.Groups["major"].Value, out var major) == false
            || int.TryParse(match.Groups["minor"].Value, out var minor) == false)
        {
            return false;
        }

        version = new Version(major, minor);
        suffix = match.Groups[SuffixGroupName].Value.TrimStart('-');

        return true;
    }

    /// <summary>
    /// Compare two version line tags of the same variant family by major, minor and pre-release state
    /// </summary>
    /// <param name="left">Left version line tag</param>
    /// <param name="right">Right version line tag</param>
    /// <param name="comparison">Comparison result</param>
    /// <returns>True when both tags are version line tags of the same variant family</returns>
    public static bool TryCompareVersionLineTags(string left, string right, out int comparison)
    {
        comparison = 0;

        ArgumentException.ThrowIfNullOrWhiteSpace(left);
        ArgumentException.ThrowIfNullOrWhiteSpace(right);

        if (TryParseVersionLineTag(left, out _, out _, out var leftVariantFamilyKey) == false
            || TryParseVersionLineTag(right, out _, out _, out var rightVariantFamilyKey) == false
            || string.Equals(leftVariantFamilyKey,
                             rightVariantFamilyKey,
                             StringComparison.OrdinalIgnoreCase) == false
            || TryParseVersionLineTag(left, out var leftVersion, out var leftSuffix) == false
            || TryParseVersionLineTag(right, out var rightVersion, out var rightSuffix) == false)
        {
            return false;
        }

        comparison = leftVersion.CompareTo(rightVersion);

        if (comparison != 0)
        {
            return true;
        }

        ParseSuffixOrdering(leftSuffix,
                            out _,
                            out var leftHasPreRelease,
                            out var leftPreReleaseOrdering);
        ParseSuffixOrdering(rightSuffix,
                            out _,
                            out var rightHasPreRelease,
                            out var rightPreReleaseOrdering);

        if (leftHasPreRelease != rightHasPreRelease)
        {
            comparison = leftHasPreRelease ? -1 : 1;

            return true;
        }

        comparison = CompareNaturalSortStrings(leftPreReleaseOrdering, rightPreReleaseOrdering);

        return true;
    }

    /// <summary>
    /// Determine whether a tag is a version line tag with a pre-release segment
    /// </summary>
    /// <param name="value">Candidate tag value</param>
    /// <returns>True when the tag is a pre-release version line tag</returns>
    public static bool IsPreReleaseVersionLineTag(string value)
    {
        if (TryParseVersionLineTag(value, out _, out var suffix) == false)
        {
            return false;
        }

        ParseSuffixOrdering(suffix,
                            out _,
                            out var hasPreRelease,
                            out _);

        return hasPreRelease;
    }

    /// <summary>
    /// Compare two supported display-version tags
    /// </summary>
    /// <param name="left">Left display tag</param>
    /// <param name="right">Right display tag</param>
    /// <param name="comparison">Comparison result</param>
    /// <returns>True when both tags can be compared</returns>
    public static bool TryCompareDisplayVersionTags(string left, string right, out int comparison)
    {
        comparison = 0;

        ArgumentException.ThrowIfNullOrWhiteSpace(left);
        ArgumentException.ThrowIfNullOrWhiteSpace(right);

        if (TryCompareVersionTags(left, right, out comparison))
        {
            return true;
        }

        if (TryParseYearPrefixedTag(left, out _, out _)
            && TryParseYearPrefixedTag(right, out _, out _))
        {
            comparison = CompareYearPrefixedTags(left, right);

            return true;
        }

        return false;
    }

    /// <summary>
    /// Attempt to parse a semantic version tag
    /// </summary>
    /// <param name="value">Candidate tag value</param>
    /// <param name="version">Parsed version</param>
    /// <returns>True when parsing succeeded</returns>
    public static bool TryParseVersionTag(string value, out Version version)
    {
        return TryParseVersionTagComponents(value, out version, out _);
    }

    /// <summary>
    /// Parse a semantic version tag
    /// </summary>
    /// <param name="value">Candidate tag value</param>
    /// <returns>Parsed version</returns>
    public static Version ParseVersionTag(string value)
    {
        return TryParseVersionTag(value, out var version)
                   ? version
                   : throw new FormatException($"Tag '{value}' is not a supported numeric version tag");
    }

    /// <summary>
    /// Attempt to parse a year-prefixed tag
    /// </summary>
    /// <param name="value">Candidate tag value</param>
    /// <param name="year">Parsed major year</param>
    /// <param name="suffix">Parsed suffix after the leading year</param>
    /// <returns>True when parsing succeeded</returns>
    public static bool TryParseYearPrefixedTag(string value,
                                               out int year,
                                               out string suffix)
    {
        year = 0;
        suffix = string.Empty;

        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        var match = YearPrefixedTagExpression().Match(value.Trim());

        if (match.Success == false)
        {
            return false;
        }

        year = int.Parse(match.Groups["year"].Value, CultureInfo.InvariantCulture);
        suffix = match.Groups[SuffixGroupName].Value;

        return true;
    }

    /// <summary>
    /// Compare two year-prefixed tags
    /// </summary>
    /// <param name="left">Left tag</param>
    /// <param name="right">Right tag</param>
    /// <returns>Comparison result</returns>
    public static int CompareYearPrefixedTags(string left, string right)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(left);
        ArgumentException.ThrowIfNullOrWhiteSpace(right);

        if (TryParseYearPrefixedTag(left, out var leftYear, out var leftSuffix) == false
            || TryParseYearPrefixedTag(right, out var rightYear, out var rightSuffix) == false)
        {
            throw new FormatException("Both values must be year-prefixed tags");
        }

        var yearComparison = leftYear.CompareTo(rightYear);

        return yearComparison != 0
                   ? yearComparison
                   : CompareNaturalSortStrings(leftSuffix, rightSuffix);
    }

    /// <summary>
    /// Determine whether two year-prefixed tags belong to the same variant family
    /// </summary>
    /// <param name="tag">Current year-prefixed tag</param>
    /// <param name="candidateTag">Candidate year-prefixed tag</param>
    /// <returns>True when both tags describe the same variant family</returns>
    public static bool IsMatchingYearPrefixedVariantFamily(string tag, string candidateTag)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);
        ArgumentException.ThrowIfNullOrWhiteSpace(candidateTag);

        if (TryParseYearPrefixedTag(tag, out _, out var suffix) == false
            || TryParseYearPrefixedTag(candidateTag, out _, out var candidateSuffix) == false)
        {
            return false;
        }

        return string.Equals(ResolveYearPrefixedVariantFamilyKey(suffix),
                             ResolveYearPrefixedVariantFamilyKey(candidateSuffix),
                             StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Determine whether two year-prefixed tags belong to the same year line
    /// Tags of the same year always match; tags of different years match only when both are calendar tags
    /// without a letter in the suffix
    /// </summary>
    /// <param name="tag">Current year-prefixed tag</param>
    /// <param name="candidateTag">Candidate year-prefixed tag</param>
    /// <returns>True when the candidate tag belongs to the year line of the current tag</returns>
    public static bool IsMatchingYearPrefixedLine(string tag, string candidateTag)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);
        ArgumentException.ThrowIfNullOrWhiteSpace(candidateTag);

        if (TryParseYearPrefixedTag(tag, out var year, out var suffix) == false
            || TryParseYearPrefixedTag(candidateTag, out var candidateYear, out var candidateSuffix) == false)
        {
            return false;
        }

        return year == candidateYear
               || (suffix.Any(char.IsLetter) == false && candidateSuffix.Any(char.IsLetter) == false);
    }

    /// <summary>
    /// Resolve the variant-family key of a year-prefixed tag suffix
    /// The leading servicing segments such as 'CU32' or 'GDR10' describe the update level inside a
    /// family, while the remaining segments such as 'ubuntu-20.04' or 'latest' identify the family
    /// itself; a remainder without any letter is treated as part of the update level so that
    /// calendar-style suffixes stay comparable
    /// </summary>
    /// <param name="suffix">Suffix after the leading year</param>
    /// <returns>Normalized variant-family key</returns>
    private static string ResolveYearPrefixedVariantFamilyKey(string suffix)
    {
        var segments = suffix.Split('-', StringSplitOptions.RemoveEmptyEntries);
        var variantIndex = 0;

        while (variantIndex < segments.Length && IsYearPrefixedServicingSegment(segments[variantIndex]))
        {
            variantIndex++;
        }

        var variantPart = string.Join('-', segments.Skip(variantIndex));

        return variantPart.Any(char.IsLetter)
                   ? variantPart.ToLowerInvariant()
                   : string.Empty;
    }

    /// <summary>
    /// Determine whether a year-prefixed suffix segment describes a servicing level
    /// </summary>
    /// <param name="segment">Raw suffix segment</param>
    /// <returns>True when the segment combines a leading identifier with a numeric level</returns>
    private static bool IsYearPrefixedServicingSegment(string segment)
    {
        return string.IsNullOrEmpty(GetLeadingLetters(segment)) == false
               && segment.Any(char.IsDigit);
    }

    /// <summary>
    /// Attempt to parse a numeric version-line tag
    /// </summary>
    /// <param name="value">Candidate tag value</param>
    /// <param name="major">Parsed major value</param>
    /// <param name="minor">Parsed minor value</param>
    /// <param name="variantFamilyKey">Normalized variant-family key</param>
    /// <returns>True when parsing succeeded</returns>
    private static bool TryParseVersionLineTag(string value,
                                               out int major,
                                               out int minor,
                                               out string variantFamilyKey)
    {
        major = 0;
        minor = 0;
        variantFamilyKey = string.Empty;

        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        var match = NumericVersionLineTagExpression().Match(value.Trim());

        if (match.Success == false)
        {
            return false;
        }

        if (int.TryParse(match.Groups["major"].Value, out var parsedMajor) == false
            || int.TryParse(match.Groups["minor"].Value, out var parsedMinor) == false)
        {
            return false;
        }

        major = parsedMajor;
        minor = parsedMinor;
        variantFamilyKey = NormalizeVariantFamilyKey(match.Groups[SuffixGroupName].Value);

        return true;
    }

    /// <summary>
    /// Attempt to parse a concrete version tag together with its variant-family key
    /// </summary>
    /// <param name="value">Candidate tag value</param>
    /// <param name="version">Parsed version</param>
    /// <param name="variantFamilyKey">Normalized variant-family key</param>
    /// <returns>True when parsing succeeded</returns>
    private static bool TryParseVersionTagComponents(string value,
                                                     out Version version,
                                                     out string variantFamilyKey)
    {
        version = new Version();
        variantFamilyKey = string.Empty;

        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        var match = NumericVersionTagExpression().Match(value.Trim());

        if (match.Success == false)
        {
            return false;
        }

        if (int.TryParse(match.Groups["major"].Value, out var major) == false
            || int.TryParse(match.Groups["minor"].Value, out var minor) == false
            || int.TryParse(match.Groups["patch"].Value, out var patch) == false)
        {
            return false;
        }

        version = new Version(major, minor, patch);
        variantFamilyKey = NormalizeVariantFamilyKey(match.Groups[SuffixGroupName].Value);

        return true;
    }

    /// <summary>
    /// Resolve the preferred variant-family key from an optional concrete source tag
    /// </summary>
    /// <param name="preferredVariantFamilySourceTag">Optional concrete source tag</param>
    /// <returns>Preferred variant-family key or null when no concrete source tag is available</returns>
    private static string? ResolvePreferredVariantFamilyKey(string? preferredVariantFamilySourceTag)
    {
        if (string.IsNullOrWhiteSpace(preferredVariantFamilySourceTag)
            || TryParseVersionTagComponents(preferredVariantFamilySourceTag, out _, out var variantFamilyKey) == false)
        {
            return null;
        }

        return variantFamilyKey;
    }

    /// <summary>
    /// Determine whether a candidate tag is a plain version tag without a variant suffix
    /// </summary>
    /// <param name="candidateTag">Candidate tag value</param>
    /// <returns>True when the candidate carries no variant family</returns>
    private static bool IsPlainVersionTagCandidate(string candidateTag)
    {
        return TryParseVersionTagComponents(candidateTag, out _, out var variantFamilyKey)
               && string.IsNullOrEmpty(variantFamilyKey);
    }

    /// <summary>
    /// Determine whether a candidate tag belongs to the preferred variant family
    /// </summary>
    /// <param name="candidateTag">Candidate tag value</param>
    /// <param name="preferredVariantFamilyKey">Preferred variant-family key</param>
    /// <returns>True when the candidate matches the preferred variant family</returns>
    private static bool IsPreferredVariantFamilyCandidate(string candidateTag, string? preferredVariantFamilyKey)
    {
        return preferredVariantFamilyKey is not null
               && TryParseVersionTagComponents(candidateTag, out _, out var candidateVariantFamilyKey)
               && string.Equals(candidateVariantFamilyKey,
                                preferredVariantFamilyKey,
                                StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Normalize a variant suffix into a comparable family key
    /// </summary>
    /// <param name="suffix">Raw variant suffix</param>
    /// <returns>Normalized family key</returns>
    private static string NormalizeVariantFamilyKey(string? suffix)
    {
        if (string.IsNullOrWhiteSpace(suffix))
        {
            return string.Empty;
        }

        var trimmedSuffix = suffix.Trim().TrimStart('-');

        if (string.IsNullOrWhiteSpace(trimmedSuffix))
        {
            return string.Empty;
        }

        return string.Join('-',
                           trimmedSuffix.Split('-', StringSplitOptions.RemoveEmptyEntries)
                                        .Where(segment => IsPreReleaseSegment(segment) == false)
                                        .Select(NormalizeVariantSegment)
                                        .Where(entity => string.IsNullOrWhiteSpace(entity) == false));
    }

    /// <summary>
    /// Normalize a single variant segment
    /// </summary>
    /// <param name="segment">Raw variant segment</param>
    /// <returns>Normalized segment</returns>
    private static string NormalizeVariantSegment(string segment)
    {
        var leadingLetters = GetLeadingLetters(segment);

        return string.IsNullOrEmpty(leadingLetters)
                   ? segment.Trim().ToLowerInvariant()
                   : leadingLetters;
    }

    /// <summary>
    /// Compare the ordering-relevant parts of two variant suffixes
    /// </summary>
    /// <param name="leftSuffix">Left raw suffix</param>
    /// <param name="rightSuffix">Right raw suffix</param>
    /// <returns>Comparison result</returns>
    private static int CompareVariantSuffixes(string leftSuffix, string rightSuffix)
    {
        ParseSuffixOrdering(leftSuffix,
                            out var leftVariantOrdering,
                            out var leftHasPreRelease,
                            out var leftPreReleaseOrdering);
        ParseSuffixOrdering(rightSuffix,
                            out var rightVariantOrdering,
                            out var rightHasPreRelease,
                            out var rightPreReleaseOrdering);

        var variantComparison = CompareNaturalSortStrings(leftVariantOrdering, rightVariantOrdering);

        if (variantComparison != 0)
        {
            return variantComparison;
        }

        if (leftHasPreRelease != rightHasPreRelease)
        {
            return leftHasPreRelease ? -1 : 1;
        }

        return CompareNaturalSortStrings(leftPreReleaseOrdering, rightPreReleaseOrdering);
    }

    /// <summary>
    /// Split a variant suffix into its variant-ordering and pre-release-ordering parts
    /// </summary>
    /// <param name="suffix">Raw variant suffix</param>
    /// <param name="variantOrdering">Ordering-relevant variant segments</param>
    /// <param name="hasPreRelease">Whether the suffix contains a pre-release segment</param>
    /// <param name="preReleaseOrdering">Ordering-relevant pre-release segments</param>
    private static void ParseSuffixOrdering(string? suffix,
                                            out string variantOrdering,
                                            out bool hasPreRelease,
                                            out string preReleaseOrdering)
    {
        variantOrdering = string.Empty;
        hasPreRelease = false;
        preReleaseOrdering = string.Empty;

        if (string.IsNullOrWhiteSpace(suffix))
        {
            return;
        }

        var trimmedSuffix = suffix.Trim().TrimStart('-');

        if (string.IsNullOrWhiteSpace(trimmedSuffix))
        {
            return;
        }

        var segments = trimmedSuffix.Split('-', StringSplitOptions.RemoveEmptyEntries);
        var variantSegments = segments.Where(segment => IsPreReleaseSegment(segment) == false)
                                      .Select(segment => segment.Trim().ToLowerInvariant());
        var preReleaseSegments = segments.Where(IsPreReleaseSegment)
                                         .Select(segment => segment.Trim().ToLowerInvariant())
                                         .ToList();

        variantOrdering = string.Join('-', variantSegments);
        hasPreRelease = preReleaseSegments.Count > 0;
        preReleaseOrdering = string.Join('-', preReleaseSegments);
    }

    /// <summary>
    /// Determine whether a suffix segment is a known pre-release identifier
    /// Only segments whose leading letters exactly match a known identifier
    /// (such as 'rc' or 'beta') count as pre-releases; any other leading word
    /// (for example 'alpine' or 'previewfoo') is treated as a build variant
    /// </summary>
    /// <param name="segment">Raw variant segment</param>
    /// <returns>True when the segment denotes a pre-release</returns>
    private static bool IsPreReleaseSegment(string segment)
    {
        var leadingLetters = GetLeadingLetters(segment);

        return string.IsNullOrEmpty(leadingLetters) == false
               && _preReleaseIdentifiers.Contains(leadingLetters);
    }

    /// <summary>
    /// Extract the leading lower-cased letters of a suffix segment
    /// </summary>
    /// <param name="segment">Raw variant segment</param>
    /// <returns>Leading letters of the segment</returns>
    private static string GetLeadingLetters(string segment)
    {
        var trimmedSegment = segment.Trim().ToLowerInvariant();
        var letterCount = 0;

        while (letterCount < trimmedSegment.Length && char.IsLetter(trimmedSegment[letterCount]))
        {
            letterCount++;
        }

        return trimmedSegment[..letterCount];
    }

    /// <summary>
    /// Extract the raw variant suffix of a concrete version tag
    /// </summary>
    /// <param name="value">Candidate tag value</param>
    /// <returns>Raw suffix including its leading dash or an empty string</returns>
    private static string GetVersionTagSuffix(string value)
    {
        var match = NumericVersionTagExpression().Match(value.Trim());

        return match.Success
                   ? match.Groups[SuffixGroupName].Value
                   : string.Empty;
    }

    /// <summary>
    /// Compare strings using a simple natural sort order
    /// </summary>
    /// <param name="left">Left value</param>
    /// <param name="right">Right value</param>
    /// <returns>Comparison result</returns>
    private static int CompareNaturalSortStrings(string left, string right)
    {
        var leftIndex = 0;
        var rightIndex = 0;

        while (leftIndex < left.Length && rightIndex < right.Length)
        {
            var segmentComparison = char.IsDigit(left[leftIndex]) && char.IsDigit(right[rightIndex])
                                        ? CompareNumberSegments(left, right, ref leftIndex, ref rightIndex)
                                        : CompareTextSegments(left, right, ref leftIndex, ref rightIndex);

            if (segmentComparison != 0)
            {
                return segmentComparison;
            }
        }

        return left.Length.CompareTo(right.Length);
    }

    /// <summary>
    /// Compare the numeric segments starting at the current positions and advance both positions
    /// </summary>
    /// <param name="left">Left value</param>
    /// <param name="right">Right value</param>
    /// <param name="leftIndex">Current position within the left value</param>
    /// <param name="rightIndex">Current position within the right value</param>
    /// <returns>Comparison result</returns>
    private static int CompareNumberSegments(string left, string right, ref int leftIndex, ref int rightIndex)
    {
        var leftNumber = NormalizeNumberSegment(ReadNumberSegment(left, ref leftIndex));
        var rightNumber = NormalizeNumberSegment(ReadNumberSegment(right, ref rightIndex));
        var lengthComparison = leftNumber.Length.CompareTo(rightNumber.Length);

        if (lengthComparison != 0)
        {
            return lengthComparison;
        }

        return string.Compare(leftNumber, rightNumber, StringComparison.Ordinal);
    }

    /// <summary>
    /// Compare the non-numeric segments starting at the current positions and advance both positions
    /// </summary>
    /// <param name="left">Left value</param>
    /// <param name="right">Right value</param>
    /// <param name="leftIndex">Current position within the left value</param>
    /// <param name="rightIndex">Current position within the right value</param>
    /// <returns>Comparison result</returns>
    private static int CompareTextSegments(string left, string right, ref int leftIndex, ref int rightIndex)
    {
        var leftText = ReadTextSegment(left, ref leftIndex);
        var rightText = ReadTextSegment(right, ref rightIndex);

        return string.Compare(leftText, rightText, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Read the digit sequence starting at the current position and advance the position
    /// </summary>
    /// <param name="value">Value to read from</param>
    /// <param name="index">Current position within the value</param>
    /// <returns>Digit sequence</returns>
    private static string ReadNumberSegment(string value, ref int index)
    {
        var start = index;

        while (index < value.Length && char.IsDigit(value[index]))
        {
            index++;
        }

        return value[start..index];
    }

    /// <summary>
    /// Read the non-digit sequence starting at the current position and advance the position
    /// </summary>
    /// <param name="value">Value to read from</param>
    /// <param name="index">Current position within the value</param>
    /// <returns>Non-digit sequence</returns>
    private static string ReadTextSegment(string value, ref int index)
    {
        var start = index;

        while (index < value.Length && char.IsDigit(value[index]) == false)
        {
            index++;
        }

        return value[start..index];
    }

    /// <summary>
    /// Normalize a numeric segment by removing its leading zeros
    /// </summary>
    /// <param name="value">Numeric segment</param>
    /// <returns>Normalized numeric segment</returns>
    private static string NormalizeNumberSegment(string value)
    {
        var trimmedValue = value.TrimStart('0');

        return string.IsNullOrWhiteSpace(trimmedValue) ? "0" : trimmedValue;
    }

    #endregion // Methods
}