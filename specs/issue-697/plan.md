# Plan: Two-part version tags such as 19.0-trixie are reported as Manual review required

Source: Issue #697
Tier: standard — the update evaluation changes its result for version line tags without patch tags and for the review rule; no security control is created or changed.
Security areas touched: none

## Problem / root cause

`UpdateDetectionService.Evaluate` (`src/DockerUpdateGuard/Images/UpdateDetectionService.cs:803-862`) resolves a
version line tag only through rule 6 (`EvaluateResolvedDigestUpdate`, l. 716-754), which needs a semantic tag of the
line carrying the running digest (`TryResolveCurrentVersionFromDigest`, l. 308-346). PostgreSQL publishes none, so
the evaluation falls to `CreateReviewOrUpToDateResult` (l. 563-599), whose filter (l. 567-571) drops only the current
tag's name and tags without a digest — the aliases of the running image stay in. Two defects, as the issue says:
the review rule offers the running image, and a version line tag is never compared with other version line tags.

Related defect found on the way (not fixed here, follow-up issue below): `DockerHubClient.CreateTagData`
(`src/DockerUpdateGuard/DockerHub/DockerHubClient.cs:217`) reads a tag-level `last_pushed` that Docker Hub's tag
record does not carry, so every Docker Hub tag has no publication time. That is why the issue saw the detail "The
current tag is not semantic, …" (l. 587-588) and why no publication filter removed anything.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | `19.0-trixie` is a version line tag; `19.0.1`, `19-trixie`, `19rc2-trixie` are not | `NumericVersionLineTagExpression` `^[vV]?(\d+)\.(\d+)(-.+)?$`, `VersionTagResolutionHelper.cs:55` | confirmed |
| 2 | Rule 6 resolves only to a semantic tag with the running digest, so it fails for PostgreSQL | `UpdateDetectionService.cs:321-327`; live listing (#5) has no three-part tag among its newest 100 | confirmed |
| 3 | Rule 7 does not exclude tags carrying the running digest | `UpdateDetectionService.cs:567-571` | confirmed |
| 4 | Docker Hub tags never get a publication time | `DockerHubClient.cs:217` reads `last_pushed`; probe 2026-12-19 of `hub.docker.com/v2/namespaces/library/repositories/postgres/tags?page_size=100` and of `.../tags/19.0-trixie`: the tag record has `tag_last_pushed` and `last_updated`, `last_pushed` only inside `images[]` | confirmed |
| 5 | Real sample (public, no private values): `19.0-trixie`, `19.0`, `19-trixie`, `19`, `trixie`, `latest` share `sha256:f8f9045d6c44…` (the issue's digest); `19.0-alpine` = `19.0-alpine3.25` (`6b82e2d3451f`), `19.0-alpine3.24` older (`aa5f1dbf672e`); `19.0-bookworm`, `18.7-trixie`, `15-alpine` other digests; pre-releases are spelled `19rc2-trixie` | same probe | confirmed |
| 6 | PostgreSQL rebuilds every supported major in one batch (15–19 pushed within four minutes) | same probe, `tag_last_pushed` | confirmed |
| 7 | `TryCompareVersionTags` also drives the UI candidate filter, so it must not change | `UI/TagCandidateViewHelper.cs:204` | confirmed |
| 8 | The major-upgrade policy works on semantic tags only | `GetMajorLineTags` (l. 429-443) via `TryCompareVersionTags`/`ParseVersion`; `IsMajorLineInitialRelease` (l. 493-497) | confirmed |
| 9 | For a version line current tag the listing is not bounded by a minimum version, and Docker Hub lists newest first, so a newer minor is within the 250 tags; other registries inspect the first 250 names of `tags/list` | `RuntimeContainerScanOrchestrator.cs:320-334, 409-418`; `docs/areas/registries.md:107, 129` | confirmed |
| 10 | A recommended version line tag gets no *available update version* (it resolves to no semantic tag); the pages then show the status without a version | `RuntimeContainerScanOrchestrator.cs:305-311`, `ResolveAliasVersionTag` l. 108-129; `RuntimeContainers.razor:105`, `RuntimeContainerDetail.razor.cs:156` | confirmed |
| 11 | The four files the change edits carry no analyzer diagnostic on the branch head | full Release build of `f15d248` with SARIF logs in a scratch worktree: 0 unsuppressed results | confirmed |

## Acceptance criteria

Running digest `sha256:cur`, current tag `19.0-trixie`, registry digest of `19.0-trixie` = running digest, unless a
criterion says otherwise. Rule numbers as in *Approach*.

- AC1: With the issue's first example (`19.0-trixie`, `19-trixie`, `19.0`, `trixie`, `latest` with `sha256:cur`;
  `19.0-alpine`, `19.0-bookworm`, `15`, `15-alpine` with other digests) the result is *up to date*, summary
  "No newer version was found in the 19.x version line", no details, no recommended tag, no candidates.
- AC2: A newer minor of the same major and family is *update available*: recommended tag and digest are the highest
  in-line tag (`19.2-trixie` over `19.1-trixie`), summary "Newer tag '<tag>' is available", no details; candidates
  are the in-line successors highest first, then the higher-major ones highest first (`19.1-trixie`, `20.0-trixie`),
  at most 50. Among tags of the highest line the one with the current tag's own suffix comes first (`19.1-alpine`
  before `19.1-alpine3.25` for a running `19.0-alpine`).
- AC3: When only higher majors succeed, the result is *up to date*, summary "No newer version was found in the 19.x
  version line", details "Tag '<tag>' introduces a new major version and is not recommended yet" naming the first
  tag of the lowest higher major in candidate order (`20.1-trixie` when `20.0-trixie`, `20.1-trixie`, `21.0-trixie`
  exist), no recommended tag, no candidates — also with `MajorUpgradeMinimumReleaseCount` and
  `MajorUpgradeMinimumAgeDays` set to `0`.
- AC4: Never a candidate of rule 7: tags of another variant family (`19.1-alpine`, `19.1-bookworm`, `19.1`),
  pre-release line tags (`19.1-rc1-trixie`) unless the current tag is one, tags of the current line
  (`19.0-alpine3.24` for a running `19.0-alpine`), tags that are no version line tag (`19-trixie`, `20-trixie`,
  `19rc2-trixie`, `19.1.0-trixie`), tags with the running digest, and tags published before the current tag when
  both times are known. A running pre-release `19.1-rc1-trixie` gets `19.1-trixie` as its successor.
- AC5: Rule 8 never lists a tag whose digest equals the running digest (compared case-insensitively); with none
  left it is *up to date*, "No newer tags were identified". Issue rows: `stable` running with `production` (same
  digest) and `canary` → *needs review*, candidates `canary` only; `production` alone → *up to date*. With an
  unknown running digest rule 8 is unchanged.
- AC6: Unchanged: rules 1–6 and rule 8 for real alternatives. In particular a version line tag whose registry digest
  differs from the running one is a republished alias (rule 5) even when a newer line exists; one whose running
  digest matches a semantic tag of its line (`1.27-alpine` with `1.27.3-alpine`) follows rule 6; one with an unknown
  running digest follows rule 8. Every existing test stays green unchanged.
- AC7: A runtime scan of the AC1 container stores the assessment *Up to date* with the message "No newer version was
  found in the 19.x version line", no active update finding and no tag candidate, so the list and detail pages show
  no "Manual review required" and no candidate table.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `UpdateDetectionServiceVersionLineTagWithoutNewerLineReturnsUpToDate` | `src/Tests/DockerUpdateGuard.Tests/UpdateDetectionServiceTests.cs` |
| AC2 | `UpdateDetectionServiceVersionLineTagWithNewerMinorRecommendsHighestMinor`, `UpdateDetectionServiceVersionLineTagWithNewerMinorAndMajorListsMinorFirst`, `UpdateDetectionServiceVersionLineTagPrefersOwnSuffixWithinLine`; `VersionTagResolutionHelperTryCompareVersionLineTagsOrdersByMajorThenMinor`, `VersionTagResolutionHelperTryParseVersionLineTagReturnsVersionAndSuffix` | `UpdateDetectionServiceTests.cs`; `src/Tests/DockerUpdateGuard.Tests/VersionTagResolutionHelperTests.cs` |
| AC3 | `UpdateDetectionServiceVersionLineTagWithOnlyHigherMajorNamesDeferredMajor`, `UpdateDetectionServiceVersionLineTagIgnoresDisabledMajorUpgradePolicy` | `UpdateDetectionServiceTests.cs` |
| AC4 | `UpdateDetectionServiceVersionLineTagIgnoresOtherFamiliesAndPreReleases`, `UpdateDetectionServiceVersionLineTagIgnoresTagsOfCurrentLine`, `UpdateDetectionServiceVersionLineTagIgnoresCandidatePublishedBeforeCurrentTag`, `UpdateDetectionServicePreReleaseVersionLineTagRecommendsRelease`; `VersionTagResolutionHelperTryCompareVersionLineTagsRejectsOtherVariantFamily`, `VersionTagResolutionHelperTryCompareVersionLineTagsRanksReleaseAbovePreRelease`, `VersionTagResolutionHelperIsPreReleaseVersionLineTagDetectsPreReleaseSegment`, `VersionTagResolutionHelperTryParseVersionLineTagRejectsOtherTagForms` | both files above |
| AC5 | `UpdateDetectionServiceAliasTagReviewExcludesRunningDigest`, `UpdateDetectionServiceAliasTagWithOnlyRunningDigestAliasesReturnsUpToDate` | `UpdateDetectionServiceTests.cs` |
| AC6 | `UpdateDetectionServiceVersionLineTagWithChangedDigestReturnsRepublishedTag`, `UpdateDetectionServiceVersionLineTagWithPatchTagUsesResolvedVersion`, `UpdateDetectionServiceVersionLineTagWithUnknownDigestReturnsNeedsReview`; the existing suite | `UpdateDetectionServiceTests.cs` |
| AC7 | `RuntimeContainerScanOrchestratorScanAllAsyncVersionLineTagWithoutPatchTagsIsUpToDateAsync` | `src/Tests/DockerUpdateGuard.Tests/RuntimeContainerScanOrchestratorTests.cs` |

The tag lists come from the real sample (fact 5): its tag names, spelled as Docker Hub publishes them; digests may be
short placeholders. AC6's tests pass on today's code: the Tester defers them to step 6.

## Approach

Rule numbering in the area document after the change: 1–6 unchanged, **7 Version line without patch tag** (new),
**8 Anything else** (today's 7).

**Helper** (`VersionTagResolutionHelper`, three public members, *Signatures*):

- `TryParseVersionLineTag(value, out version, out suffix)`: the existing version line pattern; `version` is
  `new Version(major, minor)`, `suffix` the text after `<major>.<minor>-` (empty without one). False for every
  other form and for a component beyond `int`. It reuses the private four-argument parser.
- `TryCompareVersionLineTags(left, right, out comparison)`: true only when both are version line tags of the same
  variant family (the existing `NormalizeVariantFamilyKey`); compares major, then minor, then a release above a
  pre-release, then the pre-release segments in natural order (`ParseSuffixOrdering`, `CompareNaturalSortStrings`).
  Variant segments never order (decision 0100, option 4).
- `IsPreReleaseVersionLineTag(value)`: a version line tag with a pre-release segment (`IsPreReleaseSegment`).

`TryCompareVersionTags` and every existing member stay unchanged (fact 7).

**Rule 7** (`UpdateDetectionService`, private, `static` like its neighbours):

- `EvaluateVersionLineUpdate(currentImage, currentTagData, orderedTags)` returns null unless the current tag parses
  as a version line tag and `CurrentDigestMatches(currentImage.Digest, currentTagData?.Digest)`.
- Candidates (`GetHigherVersionLineCandidates`, returning `(DockerHubTagData Tag, Version Version)` like
  `GetHigherVersionCandidates`): `TryCompareVersionLineTags(tag, current) && comparison > 0`, not
  `IsPreReleaseVersionLineTag` unless the current tag is one, `CurrentDigestMatches(running, tag.Digest) == false`,
  `IsCandidatePublishedAfterBaseline(tag.PublishedAtUtc, currentTagData.PublishedAtUtc)`. Order: by the line
  comparison descending, then own suffix first (case-insensitive equality of `suffix`), then newest publication, then
  tag name ordinal ignoring case (deterministic).
- In-line candidates (same major) exist → `[.. inLine, .. higherMajors]` into the existing
  `CreateSemanticVersionUpdateResult(candidates, currentLineVersion)`: it already recommends the first, takes 50 and
  sets no details for an in-line recommendation. No second result builder.
- Otherwise *up to date*, summary `$"No newer version was found in the {major}.x version line"`, details
  `CreateDeferredMajorUpgradeDetails(<first candidate of the lowest higher major>)` when higher majors exist,
  otherwise none. `SelectUpgradePolicyCandidates` is not called (decision 0101).
- `Evaluate` calls it after rule 6 without growing: end with
  `return EvaluateVersionLineUpdate(...) ?? CreateReviewOrUpToDateResult(...);`.

**Rule 8**: add `&& CurrentDigestMatches(currentImage.Digest, tag.Digest) == false` to the filter of
`CreateReviewOrUpToDateResult`. Unknown running digest: `CurrentDigestMatches` is false, nothing more is dropped.

Each new method stays near its neighbours' length; the *Analyzer gate* reports RH2008/RH2009 at any severity.

Output: no new user-visible layout; the texts above are existing formats (the status chip shows no version for a
version line recommendation, fact 10, unchanged).

Early draft PR: no

## Options considered

The comparison (record 0100): (1) only fix rule 8 — the postgres container stays *needs review* with dozens of
other-line tags and 19.1 is never recommended; (2) mix line tags into the semantic comparison — a line tag and its
own patch tag would compare as different versions, and the issue excludes it; (3) chosen; (4) order same-line tags
by variant segments as rule 3 does — recommends the older `19.0-alpine3.24` to a running `19.0-alpine` (fact 5).

The major-upgrade open point (record 0101): apply the policy — its first-release and dormancy checks are written for
semantic history and never pass for lines rebuilt side by side (fact 6), while with `MajorUpgradeMinimumAgeDays` `0`
it would recommend a database major upgrade after two minors; lost against never recommending a higher major here.

Deferred-major details: the issue says "names the highest such tag"; the plan names the first tag of the lowest
higher major, as rule 3 does, so one text means one thing.

Fixing the Docker Hub publication time (fact 4) here: another area (Registries) and a behavior change for every Docker
Hub listing (the published-since stop starts to act); lost against a follow-up issue.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Images/Helper/VersionTagResolutionHelper.cs` | three public members |
| DockerUpdateGuard | `Images/UpdateDetectionService.cs` | rule 7 methods, rule 8 filter, `Evaluate` tail |

## Signatures (for the Dev's skeleton)

In `public static partial class VersionTagResolutionHelper`, region *Methods*:

- `public static bool TryParseVersionLineTag(string value, out Version version, out string suffix)`
- `public static bool TryCompareVersionLineTags(string left, string right, out int comparison)`
- `public static bool IsPreReleaseVersionLineTag(string value)`

The first overloads the private `TryParseVersionLineTag(string, out int, out int, out string)` by argument count;
existing calls use four arguments and stay unambiguous. The private methods of `UpdateDetectionService` are not
part of the skeleton.

## Test files

`src/Tests/DockerUpdateGuard.Tests/UpdateDetectionServiceTests.cs`,
`src/Tests/DockerUpdateGuard.Tests/VersionTagResolutionHelperTests.cs`,
`src/Tests/DockerUpdateGuard.Tests/RuntimeContainerScanOrchestratorTests.cs` (AC7, with
`CreateUpdateDetectionService` and the existing `GetTagsAsync`/`GetTagAsync` substitutes).

Existing test code that calls a changed signature: none.

Files no unit test can cover: none.

## Areas

- `docs/areas/update-detection.md (+260 words)` (2404 words now): *Tag formats* — a version line tag is compared as
  a version when no semantic tag of its line carries the running digest; *Variant families and ordering* — the order of
  version line tags (major, minor, release above pre-release, pre-release segments; variant segments do not order, so
  tags of one line never succeed each other); *Evaluation rules* — new rule 7, rule 8 drops tags with the running
  digest; *Major-upgrade policy* — applies to rules 3 and 6, rule 7 never recommends a higher major; *Related
  decisions* — 0100, 0101.

## Documentation updates

Dev, after the code is green, against the code as built:

- `docs/areas/update-detection.md` as *Areas* says.
- `README.md`: checked — lines 10–12 and the `MajorUpgradeMinimum*` rows stay true (a two-part tag's major is held
  back always); no change.
- `docs/ARCHITECTURE.md`: checked (l. 328-334, 654), no change. No changelog file: the PR carries the `bug` label.

## Architecture check

Evaluation and tag comparison stay pure and I/O-free (`.squad/project.md`, *Guarantees*); the major-upgrade gating
becomes stricter, not weaker, for version line tags. No layer, entity or flow changes.

## Security considerations

- [x] No limits: no byte or length limit on parsed input is added.
- [x] No new exception reaches a user: the helpers throw only on blank tags, which `OrderTagsByPublication` already
  removes and the existing code would already reject for the current tag; the regex is the existing one with its
  100 ms timeout.

## Decision records

- `docs/decisions/0100-a-version-line-tag-without-a-patch-tag-is-compared-with-the-version-line-tags-of-its-family.md` (Proposed)
- `docs/decisions/0101-a-version-line-comparison-never-recommends-a-higher-major.md` (Proposed)

## Out of scope / follow-ups

- The issue's out-of-scope items (UI tag selection, Trivy timeouts).
- Follow-up issue for the orchestrator to create — title: "Docker Hub tags never get a publication time". Body:
  "`DockerHubClient.CreateTagData` (`src/DockerUpdateGuard/DockerHub/DockerHubClient.cs:217`) reads a tag-level
  `last_pushed`, which Docker Hub's tag record (listing and single tag) does not carry: it has `tag_last_pushed` and
  `last_updated`; `last_pushed` exists only per entry of `images[]`. So every Docker Hub tag has no publication time:
  the published-since bound never stops a listing, the 'published after the current tag' filters never apply, the
  major-upgrade age conditions always defer while `MajorUpgradeMinimumAgeDays` is above 0, the review result says 'The
  current tag is not semantic, …', and rule 3 can recommend an older build of the same version under a more specific
  variant spelling (`1.27.3-alpine3.20` with an older digest for a running `1.27.3-alpine`). `docs/areas/registries.md`
  (*What can be read*) and the client's test fixtures state `last_pushed`. Found while planning #697."