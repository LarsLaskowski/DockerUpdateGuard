# Plan: Two-part version tags such as 19.0-trixie are reported as Manual review required

Source: Issue #697
Tier: standard — the update evaluation changes its result for version line tags without patch tags and for the review rule, and the registry listing of such a tag gets a minimum version; no security control is created or changed.
Security areas touched: Registry and Docker Scout calls — which tags a bounded registry listing inspects (`Images/Helper/RegistryTagQueryHelper.cs`, used by `DockerHub/DockerHubClient.cs` and `Images/OciRegistryClient.cs`)
Plan size: three parts (new rule 7 with timed and untimed results, the listing bound of AC9, rule 8) and two real samples the tests are built from; the plan challenge added the listing bound and the ubuntu sample.

## Problem / root cause

`UpdateDetectionService.Evaluate` (`src/DockerUpdateGuard/Images/UpdateDetectionService.cs:803-862`) resolves a
version line tag only through rule 6 (`EvaluateResolvedDigestUpdate`, l. 716-754), which needs a semantic tag of the
line carrying the running digest (`TryResolveCurrentVersionFromDigest`, l. 308-346). PostgreSQL publishes none, so
the evaluation falls to `CreateReviewOrUpToDateResult` (l. 563-599), whose filter (l. 567-571) drops only the current
tag's name and tags without a digest — the aliases of the running image stay in. Two defects, as the issue says:
the review rule offers the running image, and a version line tag is never compared with other version line tags.

Related defect (fact 4, follow-up issue below): Docker Hub tags have no publication time, hence the issue's detail
"The current tag is not semantic, …" (l. 587-588). Rule 7 therefore recommends only with known times (0100).

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | `19.0-trixie` is a version line tag; `19.0.1`, `19-trixie`, `19rc2-trixie` are not | `NumericVersionLineTagExpression` `^[vV]?(\d+)\.(\d+)(-.+)?$`, `VersionTagResolutionHelper.cs:55` | confirmed |
| 2 | Rule 6 resolves only to a semantic tag with the running digest, so it fails for PostgreSQL | `UpdateDetectionService.cs:321-327`; live listing (#5) has no three-part tag among its newest 100 | confirmed |
| 3 | Rule 7 does not exclude tags carrying the running digest | `UpdateDetectionService.cs:567-571` | confirmed |
| 4 | Docker Hub tags never get a publication time | `DockerHubClient.cs:217` reads `last_pushed`; probe 2026-12-19 (`library/postgres` listing and `tags/19.0-trixie`): the record has `tag_last_pushed`, `last_updated`; `last_pushed` only in `images[]` | confirmed |
| 5 | Real sample (public, no private values): `19.0-trixie`, `19.0`, `19-trixie`, `19`, `trixie`, `latest` share `sha256:f8f9045d6c44…` (the issue's digest); `19.0-alpine` = `19.0-alpine3.25` (`6b82e2d3451f`), `19.0-alpine3.24` older (`aa5f1dbf672e`); `19.0-bookworm`, `18.7-trixie`, `15-alpine` other digests; pre-releases are spelled `19rc2-trixie` | same probe | confirmed |
| 6 | PostgreSQL rebuilds every supported major in one batch (15–19 pushed within four minutes) | same probe, `tag_last_pushed` | confirmed |
| 7 | `TryCompareVersionTags` also drives the UI candidate filter, so it must not change | `UI/TagCandidateViewHelper.cs:204` | confirmed |
| 8 | The major-upgrade policy works on semantic tags only | `GetMajorLineTags` (l. 429-443) via `TryCompareVersionTags`/`ParseVersion`; `IsMajorLineInitialRelease` (l. 493-497) | confirmed |
| 9 | A version line tag gets no minimum version today, so on a lexical `tags/list` lower lines use up the 250 inspections; a semantic tag's minimum skips lower names before the counter | `RuntimeContainerScanOrchestrator.cs:329-331, 414-416`; `RegistryTagQueryHelper.cs:47-71, 131-141`; `OciRegistryClient.cs:1035-1043` | confirmed |
| 12 | Real ubuntu sample (probe 2026-12-19, default listing order): `24.04` = `noble` `b70dd3c4c010` pushed 2026-12-16T07:04:17Z / 07:04:36Z; `24.10` `cdf755952ed1` 2025-07-02T11:04:21Z (position 115); `25.04` `27771fb7b40a` 2025-10-13T08:04:17Z; `25.10` `7cc5e35f6567` 2026-06-19T16:04:14Z; `26.04` = `latest` `a8417def3fc3` 2026-12-03T07:04:17Z / 07:04:30Z; `22.10` at position 219; no three-part tag. Without times rule 7 would recommend the retired `24.10` to `24.04` | `hub.docker.com/v2/namespaces/library/repositories/ubuntu/tags?page_size=100&page=1..3`, `tag_last_pushed` | confirmed |
| 13 | Docker Hub's default listing order is not by push time (`latest` before newer `jammy`); with `ordering=last_updated` it is | same probe, both orders | confirmed |
| 10 | A recommended version line tag gets no *available update version* (it resolves to no semantic tag); the pages then show the status without a version | `RuntimeContainerScanOrchestrator.cs:305-311`, `ResolveAliasVersionTag` l. 108-129; `RuntimeContainers.razor:105`, `RuntimeContainerDetail.razor.cs:156` | confirmed |
| 11 | The four files the change edits carry no analyzer diagnostic on the branch head | full Release build of `f15d248` with SARIF logs in a scratch worktree: 0 unsuppressed results | confirmed |

## Acceptance criteria

Rule 7 applies when the current tag is a version line tag, its registry digest equals the running digest, and no
semantic tag of its line in the tags read carries that digest (so also when the line's patch tag fell outside the
listing). Running digest `sha256:cur`, current tag `19.0-trixie`, publication times known and every successor
published after the current tag, unless a criterion says otherwise. Rule numbers as in *Approach*.

- AC1: With the issue's first example (`19.0-trixie`, `19-trixie`, `19.0`, `trixie`, `latest` with `sha256:cur`;
  `19.0-alpine`, `19.0-bookworm`, `15`, `15-alpine` with other digests) the result is *up to date*, summary
  "No newer version was found in the 19.x version line", no details, no recommended tag, no candidates — with and
  without publication times.
- AC2: A newer minor of the same major and family is *update available*: recommended tag and digest are the highest
  in-line tag (`19.2-trixie` over `19.1-trixie`), summary "Newer tag '<tag>' is available", no details; candidates
  are the in-line successors highest first, then the higher-major ones highest first (`19.1-trixie`, `20.0-trixie`),
  at most 50. Among tags of the highest line the one with the current tag's own suffix comes first (`19.1-alpine`
  before `19.1-alpine3.25` for a running `19.0-alpine`). A running `1.27-alpine` with no `1.27.x-alpine` in the tags
  read and `1.28-alpine` (other digest) gets `1.28-alpine`.
- AC3: When only higher majors succeed, the result is *up to date*, summary "No newer version was found in the 19.x
  version line", details "Tag '<tag>' introduces a new major version and is not recommended yet" naming the first
  tag of the lowest higher major in candidate order (`20.1-trixie` when `20.0-trixie`, `20.1-trixie`, `21.0-trixie`
  exist), no recommended tag, no candidates — also with `MajorUpgradeMinimumReleaseCount` and
  `MajorUpgradeMinimumAgeDays` set to `0`, and also without publication times.
- AC4: Never a candidate of rule 7: tags of another variant family (`19.1-alpine`, `19.1-bookworm`, `19.1`),
  pre-release line tags (`19.1-rc1-trixie`) unless the current tag is one, tags of the current line
  (`19.0-alpine3.24` for a running `19.0-alpine`), tags that are no version line tag (`19-trixie`, `20-trixie`,
  `19rc2-trixie`, `19.1.0-trixie`), tags with the running digest, and — when the current tag's time is known — tags
  without a time or published at or before it. A running pre-release `19.1-rc1-trixie` gets `19.1-trixie`.
- AC5: Rule 8 never lists a tag whose digest equals the running digest (compared case-insensitively); with none
  left it is *up to date*, "No newer tags were identified". Issue rows: `stable` running with `production` (same
  digest) and `canary` → *needs review*, candidates `canary` only; `production` alone → *up to date*. With an
  unknown running digest rule 8 is unchanged.
- AC6: Unchanged: rules 1–6 and rule 8 for real alternatives. In particular a version line tag whose registry digest
  differs from the running one is a republished alias (rule 5) even when a newer line exists; one whose running
  digest matches a semantic tag of its line (`1.27-alpine` with `1.27.3-alpine`) follows rule 6; one with an unknown
  running digest follows rule 8. Every existing test stays green unchanged.
- AC8: Without the current tag's publication time rule 7 recommends nothing: in-line successors make it *needs review*,
  summary "Newer version line tags are available and require manual review", details "Publication times are
  unknown, so a newer version line cannot be recommended", candidates the in-line successors then the higher majors
  as in AC2, no recommended tag (otherwise AC1/AC3). Real ubuntu sample (fact 12), running `24.04`: without times
  candidates `24.10`, `26.04`, `25.10`, `25.04`; with the probed times *up to date*, no details, no candidates.
- AC9: A runtime scan of a version line tag passes that tag as the listing's minimum version: a tag of its variant
  family whose line orders below it is not inspected where tags are inspected by name, and not kept unless it carries
  the running digest; other forms and families are unaffected — so `19.1-trixie` behind 300 lower `1x.y-trixie` names of a
  `tags/list` listing is still read.
- AC7: A runtime scan of the AC1 container stores the assessment *Up to date* with the message "No newer version was
  found in the 19.x version line", no active update finding and no tag candidate, so the list and detail pages show
  no "Manual review required" and no candidate table.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `UpdateDetectionServiceVersionLineTagWithoutNewerLineReturnsUpToDate`, `UpdateDetectionServiceVersionLineTagWithoutTimesAndNewerLineReturnsUpToDate` | `src/Tests/DockerUpdateGuard.Tests/UpdateDetectionServiceTests.cs` |
| AC2 | `UpdateDetectionServiceVersionLineTagWithNewerMinorRecommendsHighestMinor`, `UpdateDetectionServiceVersionLineTagWithNewerMinorAndMajorListsMinorFirst`, `UpdateDetectionServiceVersionLineTagPrefersOwnSuffixWithinLine`, `UpdateDetectionServiceVersionLineTagWithPatchTagOutsideListingComparesLines`; `VersionTagResolutionHelperTryCompareVersionLineTagsOrdersByMajorThenMinor`, `VersionTagResolutionHelperTryParseVersionLineTagReturnsVersionAndSuffix` | `UpdateDetectionServiceTests.cs`; `src/Tests/DockerUpdateGuard.Tests/VersionTagResolutionHelperTests.cs` |
| AC3 | `UpdateDetectionServiceVersionLineTagWithOnlyHigherMajorNamesDeferredMajor`, `UpdateDetectionServiceVersionLineTagIgnoresDisabledMajorUpgradePolicy`, `UpdateDetectionServiceVersionLineTagWithoutTimesAndOnlyHigherMajorNamesDeferredMajor` | `UpdateDetectionServiceTests.cs` |
| AC4 | `UpdateDetectionServiceVersionLineTagIgnoresOtherFamiliesAndPreReleases`, `UpdateDetectionServiceVersionLineTagIgnoresTagsOfCurrentLine`, `UpdateDetectionServiceVersionLineTagIgnoresCandidatePublishedBeforeCurrentTag`, `UpdateDetectionServiceVersionLineTagIgnoresCandidateWithoutTime`, `UpdateDetectionServicePreReleaseVersionLineTagRecommendsRelease`; `VersionTagResolutionHelperTryCompareVersionLineTagsRejectsOtherVariantFamily`, `VersionTagResolutionHelperTryCompareVersionLineTagsRanksReleaseAbovePreRelease`, `VersionTagResolutionHelperIsPreReleaseVersionLineTagDetectsPreReleaseSegment`, `VersionTagResolutionHelperTryParseVersionLineTagRejectsOtherTagForms` | both files above |
| AC5 | `UpdateDetectionServiceAliasTagReviewExcludesRunningDigest`, `UpdateDetectionServiceAliasTagWithOnlyRunningDigestAliasesReturnsUpToDate` | `UpdateDetectionServiceTests.cs` |
| AC6 | `UpdateDetectionServiceVersionLineTagWithChangedDigestReturnsRepublishedTag`, `UpdateDetectionServiceVersionLineTagWithPatchTagUsesResolvedVersion`, `UpdateDetectionServiceVersionLineTagWithUnknownDigestReturnsNeedsReview`; the existing suite | `UpdateDetectionServiceTests.cs` |
| AC7 | `RuntimeContainerScanOrchestratorScanAllAsyncVersionLineTagWithoutPatchTagsIsUpToDateAsync` | `src/Tests/DockerUpdateGuard.Tests/RuntimeContainerScanOrchestratorTests.cs` |
| AC8 | `UpdateDetectionServiceUbuntuReleaseWithoutTimesReturnsNeedsReview`, `UpdateDetectionServiceUbuntuReleaseWithTimesReturnsUpToDate` | `UpdateDetectionServiceTests.cs` |
| AC9 | `RegistryTagQueryHelperShouldInspectTagNameSkipsLowerVersionLineOfFamily`, `RegistryTagQueryHelperShouldKeepVersionCandidateKeepsOtherFamilyAndForms`; `OciRegistryClientGetTagsAsyncVersionLineMinimumReadsNewerLineBeyondLowerNames`; `RuntimeContainerScanOrchestratorScanAllAsyncPassesVersionLineTagAsMinimumVersionAsync` | `src/Tests/DockerUpdateGuard.Tests/RegistryTagQueryHelperTests.cs` (new); `OciRegistryClientTests.cs`; `RuntimeContainerScanOrchestratorTests.cs` |

The tag lists come from the real samples (facts 5, 12): their tag names, spelled as Docker Hub publishes them; the
ubuntu tests use the probed digests and times; elsewhere digests may be short placeholders. AC6's tests pass on today's code: the Tester defers them to step 6.

## Approach

Rule numbering in the area document after the change: 1–6 unchanged, **7 Version line without patch tag** (new),
**8 Anything else** (today's 7).

**Helper** (`VersionTagResolutionHelper`, three public members, *Signatures*):

- `TryParseVersionLineTag(value, out version, out suffix)`: matches `NumericVersionLineTagExpression` itself;
  `version` is `new Version(major, minor)`, `suffix` the raw suffix group without its leading `-` (empty without one;
  as `GetVersionTagSuffix` reads the semantic one — the private four-argument parser returns the normalized family
  key, not the raw suffix). False for every other form and for a component beyond `int`.
- `TryCompareVersionLineTags(left, right, out comparison)`: true only when both are version line tags of the same
  variant family (the existing `NormalizeVariantFamilyKey`); compares major, then minor, then a release above a
  pre-release, then the pre-release segments in natural order (`ParseSuffixOrdering`, `CompareNaturalSortStrings`).
  Variant segments never order (decision 0100, option 4).
- `IsPreReleaseVersionLineTag(value)`: a version line tag with a pre-release segment (`IsPreReleaseSegment`).

`TryCompareVersionTags` and every existing member stay unchanged (fact 7).

**Rule 7** (`UpdateDetectionService`, private, `static` like its neighbours):

- `EvaluateVersionLineUpdate(currentImage, currentTagData, orderedTags)` returns null unless the current tag parses
  as a version line tag and `CurrentDigestMatches(currentImage.Digest, currentTagData?.Digest)`. It runs after rule
  6, which already returned for a semantic tag of the line with the running digest.
- *Timed* means `currentTagData.PublishedAtUtc` is known.
- Candidates (`GetHigherVersionLineCandidates`, returning `(DockerHubTagData Tag, Version Version)` like
  `GetHigherVersionCandidates`): `TryCompareVersionLineTags(tag, current) && comparison > 0`, not
  `IsPreReleaseVersionLineTag` unless the current tag is one, `CurrentDigestMatches(running, tag.Digest) == false`,
  and when timed `tag.PublishedAtUtc > currentTagData.PublishedAtUtc` (a candidate without a time is out; not
  `IsCandidatePublishedAfterBaseline`, which lets unknown times through). Order: by the line
  comparison descending, then own suffix first (case-insensitive equality of `suffix`), then newest publication, then
  tag name ordinal ignoring case (deterministic).
- In-line candidates (same major) exist, untimed → *needs review*, the AC8 summary and details, candidates
  `[.. inLine, .. higherMajors]` taken to 50, no recommended tag.
- In-line candidates exist, timed → `[.. inLine, .. higherMajors]` into the existing
  `CreateSemanticVersionUpdateResult(candidates, currentLineVersion)`: it already recommends the first, takes 50 and
  sets no details for an in-line recommendation. No second result builder.
- Otherwise *up to date*, summary `$"No newer version was found in the {major}.x version line"`, details
  `CreateDeferredMajorUpgradeDetails(<first candidate of the lowest higher major>)` when higher majors exist,
  otherwise none. `SelectUpgradePolicyCandidates` is not called (decision 0101).
- `Evaluate` calls it after rule 6 without growing: end with
  `return EvaluateVersionLineUpdate(...) ?? CreateReviewOrUpToDateResult(...);`.

**Listing bound** (AC9): `RuntimeContainerScanOrchestrator` sets `MinimumVersionTag` to the current tag also when
it is a version line tag (both places, l. 329-331 and 414-416, through one private static
`IsListingBoundTag(string tag)`: `IsDisplayableSpecificVersionTag(tag) || TryParseVersionLineTag(tag, out _, out _)`).
`RegistryTagQueryHelper.ShouldKeepVersionCandidate` falls back to `TryCompareVersionLineTags(tag, minimum)` when
`TryCompareDisplayVersionTags` cannot compare; not comparable stays "keep". Only the runtime scan sets a minimum, so
base-image listings are unaffected.

**Rule 8**: add `&& CurrentDigestMatches(currentImage.Digest, tag.Digest) == false` to the filter of
`CreateReviewOrUpToDateResult`. Unknown running digest: `CurrentDigestMatches` is false, nothing more is dropped.

Each new method stays near its neighbours' length; the *Analyzer gate* reports RH2008/RH2009 at any severity.

Output: no new layout; the AC8 summary and details are new texts in the existing assessment message; the others are existing formats (the status chip shows no version for a
version line recommendation, fact 10, unchanged).

Early draft PR: no

## Options considered

Each with why it lost, in full in the records:

- Comparison (0100): only fix rule 8 (postgres stays *needs review*, 19.1 never recommended); mix line tags into the
  semantic comparison (a line tag and its own patch tag differ); order same-line tags by variant segments (recommends
  the older `19.0-alpine3.24` to `19.0-alpine`, fact 5).
- Unknown publication times (0100): fix the Docker Hub time here (needs a new request ordering too, fact 13: a second
  change of every Docker Hub listing; follow-up issue instead).
- Truncated listings (0100): keep the limitation (a newer line beyond 250 lexical names reads *up to date*).
- Major upgrade (0101): apply the policy (its checks never pass for lines rebuilt side by side, fact 6; with
  `MajorUpgradeMinimumAgeDays` `0` it recommends a database major upgrade after two minors).
- Deferred-major details: the issue's "highest such tag"; the plan names the first tag of the lowest higher major, as
  rule 3 does.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Images/Helper/VersionTagResolutionHelper.cs` | three public members |
| DockerUpdateGuard | `Images/UpdateDetectionService.cs` | rule 7 methods, rule 8 filter, `Evaluate` tail |
| DockerUpdateGuard | `Images/Helper/RegistryTagQueryHelper.cs` | `ShouldKeepVersionCandidate` fallback |
| DockerUpdateGuard | `Images/RuntimeContainerScanOrchestrator.cs` | `MinimumVersionTag` for version line tags |

## Signatures (for the Dev's skeleton)

In `public static partial class VersionTagResolutionHelper`, region *Methods*:

- `public static bool TryParseVersionLineTag(string value, out Version version, out string suffix)`
- `public static bool TryCompareVersionLineTags(string left, string right, out int comparison)`
- `public static bool IsPreReleaseVersionLineTag(string value)`

The first overloads the private `TryParseVersionLineTag(string, out int, out int, out string)` by argument count;
existing calls use four arguments and stay unambiguous. The private methods of `UpdateDetectionService` and
`RuntimeContainerScanOrchestrator` and the body change of `ShouldKeepVersionCandidate` are not part of the skeleton.

## Test files

`src/Tests/DockerUpdateGuard.Tests/UpdateDetectionServiceTests.cs`,
`src/Tests/DockerUpdateGuard.Tests/VersionTagResolutionHelperTests.cs`,
`src/Tests/DockerUpdateGuard.Tests/RuntimeContainerScanOrchestratorTests.cs` (AC7, AC9, with
`CreateUpdateDetectionService` and the existing `GetTagsAsync`/`GetTagAsync` substitutes; AC9 checks the
`RegistryTagQueryOptions` received), `src/Tests/DockerUpdateGuard.Tests/RegistryTagQueryHelperTests.cs` (new),
`src/Tests/DockerUpdateGuard.Tests/OciRegistryClientTests.cs` (AC9, its existing listing fakes).

Existing test code that calls a changed signature: none.

Files no unit test can cover: none.

## Areas

- `docs/areas/update-detection.md (+330 words)` (2404 words now): *Tag formats* — a version line tag is compared as
  a version when no semantic tag of its line in the tags read carries the running digest; *Input of an evaluation* —
  the minimum version also for a version line tag; *Variant families and ordering* — the order of
  version line tags (major, minor, release above pre-release, pre-release segments; variant segments do not order, so
  tags of one line never succeed each other); *Evaluation rules* — new rule 7 with its guard (including a patch tag
  outside the tags read) and its timed/untimed results, rule 8 drops tags with the running digest; *Major-upgrade policy* — applies to rules 3 and 6, rule 7 never recommends a higher major; *Related
  decisions* — 0100, 0101.
- `docs/areas/registries.md (+40 words)`: *Bounded tag listings* — a version line minimum compares with the version
  line tags of its family (major, minor); a tag it cannot compare with is kept.

## Documentation updates

Dev, after the code is green, against the code as built:

- `docs/areas/update-detection.md` and `docs/areas/registries.md` as *Areas* says.
- Checked, no change: `README.md` (l. 10–12, `MajorUpgradeMinimum*` rows), `docs/ARCHITECTURE.md` (l. 328-334,
  654). No changelog file: the PR carries the `bug` label.

## Architecture check

Evaluation and tag comparison stay pure and I/O-free (`.squad/project.md`, *Guarantees*); the major-upgrade gating
becomes stricter, not weaker, for version line tags. No layer, entity or flow changes.

## Security considerations

- [x] No byte or length limit is added; the listing bound only skips tag names before inspection (at most 250 tags
  are still inspected; a listing may read more pages before it reaches them, bounded by the unchanged 1,000-page cap,
  as with a semantic minimum today), and the 250 cap is unchanged.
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
  `last_pushed`; Docker Hub's tag record (listing and single tag) has `tag_last_pushed` and `last_updated`, and
  `last_pushed` only per `images[]` entry. So no Docker Hub tag has a publication time: the published-since bound
  never stops a listing, the 'published after the current tag' filters never apply, the major-upgrade age conditions
  always defer, rule 7 of #697 never recommends, and rule 3 can recommend an older build under a more specific variant
  spelling (`1.27.3-alpine3.20` for a running `1.27.3-alpine`). The default listing order is not by push time
  (`latest` first on `library/ubuntu`), so the request also needs `ordering=last_updated`, or the bound stops at the
  first entry. `docs/areas/registries.md` (*What can be read*) and the client's fixtures state `last_pushed`."

## Challenge

- **Major 1 (retired interim lines, ubuntu)** — accepted, option (b): rule 7 recommends only when the current tag's
  time is known, and then only successors published after it; without it, in-line successors give *needs review*
  (AC8). Option (a) lost: fixing the time alone arms the Docker Hub stop on a listing not ordered by push time
  (fact 13); the follow-up issue now says so. AC8 with the real ubuntu sample, record 0100 updated.
- **Major 2 (truncated listing)** — accepted: the listing is bounded by the version line tag (AC9,
  `ShouldKeepVersionCandidate` fallback, Registries area); fact 9 and record 0100 corrected.
- **Minor 3 (raw suffix)** — accepted: the public parser reads the regex suffix group itself (*Approach*).
- **Minor 4 (guard on the tags read)** — accepted: the guard is stated in the criteria preamble and the area text;
  AC2 adds the `1.27-alpine` case with its test.

## Security review

- **Finding 1 (non-blocking, "fewer requests, never more")** — accepted, fixed now: the *Security
  considerations* bullet carries Security's wording verbatim. Records 0100 and 0101 and the planned area text
  (*Areas*, Registries *Bounded tag listings*) make no claim about request or page counts, so nothing else changes.

## Challenge notes

Devil's Advocate challenge of the plan for issue #697 (`/home/user/DockerUpdateGuard/specs/issue-697/plan.md`, records 0100 and 0101), mode `plan`.

The plan is mostly sound. I checked these and they hold:
- The rule 8 filter location (`UpdateDetectionService.cs:567-571`).
- Facts 4 and 5. A live probe confirms that Docker Hub tag records carry `tag_last_pushed`/`last_updated`, and `last_pushed` only appears inside `images[]` (`DockerHubClient.cs:217`).
- The deviation on the deferred-major details. Rule 3 also names `nextMajorCandidates[0]`, the first candidate of the lowest higher major (`UpdateDetectionService.cs:632-643`).
- The unknown-digest path. `CurrentDigestMatches` is false for a blank digest (l. 374-379), so the evaluation falls through to rule 8 unchanged.
- `Evaluate` has only one caller (`RuntimeContainerScanOrchestrator.cs:1024`), so the version-line-bounded base-image listing in `ImageScanOrchestrator.cs:253` never reaches the new rule.

Two objections are major.

### Major

**1. The new rule 7 recommends a retired interim line for `ubuntu`, the most common image with only two-part tags.** The plan would build the wrong thing for a very common image.
- Evidence: I probed `hub.docker.com/v2/namespaces/library/repositories/ubuntu/tags` (newest 300 tags) on 2026-12-19.
  - `24.04` (`sha256:b70dd3c4c010`, pushed 2026-12-16) has no three-part tag at all; 0 of the 300 tags match `x.y.z`. So rule 6 never resolves.
  - `24.10` (EOL interim, `sha256:cdf755952ed1`, last pushed 2025-07-02) is at position 115, inside the 250 tags read.
  - `22.10` (last pushed 2023-07-04) is at position 219.
- With the plan's rule 7, a running `ubuntu:24.04` becomes *update available* with "Newer tag '24.10' is available" (same major 24, comparison > 0, other digest). `22.04` is sent to `22.10` the same way.
- The only guard in the plan against an older line with a higher number is `IsCandidatePublishedAfterBaseline`. By the plan's own fact 4 it does nothing on Docker Hub, because every `PublishedAtUtc` is null (`DockerHubClient.cs:217`; `UpdateDetectionService.cs:415-420` returns true when either time is null). Today this container is *needs review*; after the change it is a wrong recommendation.
- Instruction to the Lead, pick one of:
  - (a) Fix the publication time (`tag_last_pushed`) in this change. It is a prerequisite of rule 7, not an unrelated follow-up. With real times, `24.10` (2025-07) is dropped against `24.04` (2026-12).
  - (b) Let rule 7 recommend only when both publication times are known, and say what it returns otherwise.
- Either way, add an AC and a test built from this real ubuntu sample (`24.04`, `noble`, `24.10`, `25.04`, `25.10`, `26.04` with the probed digests and times). Record the choice in 0100.

**2. Record 0100 says a truncated listing affects version line tags "as for semantic tags". That claim is wrong, and on registries other than Docker Hub the change turns *needs review* into a wrong *up to date*.**
- Semantic current tags:
  - `CreateTagQueryOptions` sets `MinimumVersionTag` only for `IsDisplayableSpecificVersionTag` tags (`RuntimeContainerScanOrchestrator.cs:329-331`; helper `VersionTagResolutionHelper.cs:172-176` accepts only three-part or year-prefixed tags).
  - `ShouldInspectTagName` → `ShouldKeepVersionCandidate` (`RegistryTagQueryHelper.cs:63-70, 131-143`) then skips lower names before the inspection counter. `OciRegistryClient.cs:1035-1043` hits `continue` before the `MaximumTags` check.
- Version line current tags (`19.0-trixie`):
  - There is no minimum, and `TryCompareDisplayVersionTags` cannot compare line tags anyway. So every name in lexical `tags/list` order (`10`, `10-alpine`, … `15.x-*`, …) uses up the 250-tag budget.
  - A `19.1-trixie` beyond it is never inspected, and rule 7 reports *up to date* with no candidates and no finding.
- Fact 9 only shows that Docker Hub is safe (newest first). This is the truncated-list case the issue's DA notes asked about.
- Instruction to the Lead, pick one of:
  - Bound the listing for a version line current tag: pass it as the minimum and let `ShouldKeepVersionCandidate` fall back to the new `TryCompareVersionLineTags`, so lower same-family line tags are skipped by name. This touches the Registries area document (*Bounded tag listings*).
  - Or keep the limitation but correct 0100's consequence and the area text: it is worse than for semantic tags.
- Add a test for the chosen behaviour.

### Minor

**3. The new public `TryParseVersionLineTag(value, out Version, out string suffix)` cannot get the raw suffix from the private overload it is said to reuse.** This is a detail the Dev can handle without a plan change.
- The private four-argument parser returns the *normalized variant-family key*, not the suffix (`VersionTagResolutionHelper.cs:463-492`, l. 489 `NormalizeVariantFamilyKey`).
- Dev: read the regex `suffix` group yourself (as `GetVersionTagSuffix`, l. ~700, does for semantic tags) and strip the leading `-`. The "own suffix first" tie-break in AC2 (`19.1-alpine` before `19.1-alpine3.25`) needs the raw text; with the family key both would be `alpine`.

**4. The new rule's guard is "no semantic tag of the line with the running digest *in the listing*", not "the image publishes no patch tags".** That is what decision 0100 and the area text say, but no test pins it. A patch-publishing image (`nginx:1.27-alpine`) whose `1.27.x-alpine` tag has fallen out of the 250 newest now gets a rule 7 recommendation of `1.28-alpine`/`1.29-alpine` instead of today's *needs review*.
- Tester: add a test to AC6 or AC2. Use `1.27-alpine` with the running digest, no `1.27.x-alpine` in the list, and `1.28-alpine` with another digest, and assert the in-line recommendation.
- Dev: state this in the area document's *Evaluation rules* for rule 7, so the issue's note "must not be handled by the new step" is answered explicitly for the truncated case.

## Security notes

### Security review, mode `plan`: issue #697

Plan reviewed: `/home/user/DockerUpdateGuard/specs/issue-697/plan.md` (branch head `947a3f6`), with records `/home/user/DockerUpdateGuard/docs/decisions/0100-a-version-line-tag-without-a-patch-tag-is-compared-with-the-version-line-tags-of-its-family.md` and `/home/user/DockerUpdateGuard/docs/decisions/0101-a-version-line-comparison-never-recommends-a-higher-major.md`.

I ran no probes. I read the code below, and no claim needed a measurement.

#### Tier and security areas

- **Tier `standard` is correct.** The registry controls stay as they are: the 250-inspection cap (`MaxRepositoryTagScanCount`), the 1,000-page cap (`PaginationLinkGuard.MaxListingPages`), the origin check on next-page links, the request deadlines and the JSON reading. AC9 only adds another way to skip a tag name before the inspection counter. Today's semantic and year-prefixed minimums already do this (`OciRegistryClient.cs:1035-1043`). Nothing about a token, request path or origin changes.
- **The plan lists the right security area.** *Registry and Docker Scout calls* is the only one touched, through `RegistryTagQueryHelper` used by `OciRegistryClient.cs:1035` (`ShouldInspectTagName`), `OciRegistryClient.cs:714` and `DockerHubClient.cs:483` (`ShouldKeepTag`). The other edits stay out of security-area files: `UpdateDetectionService` and `VersionTagResolutionHelper` are pure evaluation code, and `RuntimeContainerScanOrchestrator` only builds the options.

#### Things I checked that hold

- **Parsing tag names from the registry:**
  - The new fallback runs `NumericVersionLineTagExpression` (`^[vV]?(?<major>\d+)\.(?<minor>\d+)(?<suffix>-.+)?$`, `VersionTagResolutionHelper.cs:55-58`, 100 ms timeout) on every listed name.
  - That regex is linear, with no nested or overlapping quantifiers.
  - `ShouldKeepVersionCandidate` → `TryCompareDisplayVersionTags` already runs the equally shaped `NumericVersionTagExpression` on the same names today, so there is no new kind of exception or cost.
  - The private parser rejects components that overflow `int.TryParse` (l. 482-486), and the plan says the public overload returns false the same way. `new Version(major, minor)` therefore cannot get a negative or overflowing value.
- **What the bound keeps:**
  - The current tag is always inspected and kept (`RegistryTagQueryHelper.cs:56-61, 88-93`).
  - Names that cannot be compared stay "keep" (l. 133-140, unchanged in the plan), which covers other families, semantic patch tags, `19-trixie` and `latest`. Rule 6 therefore still sees the patch tags of its line, and the bound cannot hide the tag that carries the running digest.
  - A lower line tag of the same family dropped by name before inspection is the same trade-off the semantic minimum already makes, and AC9 states it.
- **No new caller:** the minimum is set only in the runtime scan (`RuntimeContainerScanOrchestrator.cs:329-331, 414-416`). At l. 414 the existing `resolvedVersionTag` fallback applies only to `latest`, which is no version line tag, so it is unaffected.
- **No new log calls or remote text:** the new summary and details are fixed texts with tag names. Tag names were already shown in candidates and details.

#### Findings

1. **[NON-BLOCKING] The plan's *Security considerations* says the listing bound causes "fewer requests, never more". That is wrong for listing pages.**
   - Evidence: in `OciRegistryClient.cs:1035-1043` a skipped name `continue`s before the `MaximumTags` check. The page loop (l. 1116-1150) stops early only when `inspectedTagCount >= MaximumTags`, otherwise it follows the next link.
   - On Docker Hub (`DockerHubClient.cs:483-488`) the stop counts kept tags, and lower same-family line tags are no longer kept.
   - So for a version line tag the listing can read more pages than today before it reaches 250, up to the existing 1,000-page cap.
   - Tag inspections (manifest requests) stay at most 250, and no cap or guard changes, so this is not a defect of the code. It is a wrong claim in the plan's security record.
   - Smallest fix, replace the bullet's parenthesis verbatim with: "(at most 250 tags are still inspected; a listing may read more pages before it reaches them, bounded by the unchanged 1,000-page cap, as with a semantic minimum today)".
   - Recommendation: fix now