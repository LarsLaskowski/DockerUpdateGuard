# Update detection

## Scope

Which update DockerUpdateGuard recommends for a running container image, given the tags its registry publishes: how
tags are parsed and compared, how floating alias tags are resolved to a concrete version, how conservative a major
upgrade is, which assessment status a runtime container gets, and how update findings with their ranked tag candidates
and the tag a user pinned per container are kept. Users rely on it to decide what to update; the UI and the
inventory metrics rely on the stored assessments and findings.

## Behavior

### Tag formats

- A **semantic version tag** has the form `[v|V]<major>.<minor>.<patch>[-<suffix>]` with decimal components, e.g.
  `1.27.3`, `v2.0.0-alpine`, `8.0.11-bookworm-slim`. A component too large for a 32-bit integer makes the tag
  non-semantic.
- A **version line tag** has the form `[v|V]<major>.<minor>[-<suffix>]`, e.g. `8.0` or `1.27-alpine`. It is treated as
  an alias of the newest patch of that line. It is never a version itself, except that it is compared with the version
  line tags of its family (rule 7) when no semantic tag of its line in the tags read carries the running digest. A
  tag with a single numeric component (`19-trixie`) or a three-part one is no version line tag.
- A **year-prefixed tag** has the form `<four digits>-<suffix>`, e.g. `2022-CU12-ubuntu-22.04`.
- Every other tag (`latest`, `stable`, `alpine`, ...) is an **alias tag**.
- Tag names are compared case-insensitively throughout. When the registry reports the same tag name twice, only the
  most recently published entry counts.

### Variant families and ordering

- The suffix of a semantic version tag is split at `-` into segments. A segment whose leading letters are one of
  `alpha`, `beta`, `rc`, `pre`, `preview`, `dev`, `snapshot`, `nightly`, `canary`, `milestone`, `ea` (any case) is a
  **pre-release segment**; all others are **variant segments**.
- The **variant family** of a semantic tag is its variant segments, each reduced to its leading letters (or kept
  whole when it has none), joined by `-`: `1.2.3-alpine3.19` and `1.2.4-alpine3.20` are both family `alpine`;
  `1.2.3-rc1` and `1.2.3` are both the plain family.
- Two semantic tags are comparable only within the same variant family. A tag of another family is never a candidate,
  so an Alpine tag is never recommended for a Debian one.
- Comparable tags order by major, minor, patch; then by their variant segments in natural order (digit runs compared
  numerically, text case-insensitively); then a release ranks above any pre-release of the same version; then
  pre-release segments in natural order (`rc2` below `rc10`).
- Year-prefixed tags are comparable only within the same year-variant family and the same year, except that two
  **calendar tags** (year-prefixed tags whose suffix contains no letter, such as `2024-12-15`) are comparable across
  years and order by year, then suffix. The year-variant family is the suffix after its leading servicing segments
  (segments that start with letters and contain a digit, such as `CU12`), lower-cased; it is empty when that rest
  contains no letter. Within a family, tags order by the natural order of the suffix. A tag with a letter in its
  suffix (`2019-CU32-ubuntu-20.04`, `2024-12-15-alpine`) names a product line and never compares with another year.

- **Version line tags** order by major, then minor, then a release above a pre-release of the same line, then
  pre-release segments in natural order. Only version line tags of the same variant family compare (`19.1-trixie`
  with `19.0-trixie`, never with `19.1-alpine` or `19.1`). Variant segments do not order, so tags of one line
  (`19.0-alpine`, `19.0-alpine3.24`) never succeed each other ([decision 0100](../decisions/0100-a-version-line-tag-without-a-patch-tag-is-compared-with-the-version-line-tags-of-its-family.md)).

### Alias resolution

- An alias or version line tag is resolved to the semantic version tag that carries the same digest. The digest is the
  running digest, or, when that is unknown, the registry digest of the alias tag. Without any digest nothing is
  resolved.
- For a version line tag only semantic tags of the same major, minor and variant family qualify.
- When several tags qualify, the order of preference is: the variant family of a given reference tag (used when
  resolving a recommended alias against the container's current version), then plain tags without a variant, then the
  most recently published, then the highest version.
- The resolved tag is stored on each container snapshot as the container's *resolved version*. When it cannot be
  resolved in a scan, the resolved version of the most recent earlier snapshot of the same container and the same
  image version is carried over, provided the running digest is known. A container whose reference spelling became
  canonical (see [Image catalog](image-catalog.md#moving-tracked-state-to-canonical-entries)) gets a new image version
  once, so nothing is carried over in that scan ([decision 0053](../decisions/0053-tracked-state-moves-to-the-canonical-catalog-entries-at-startup.md)).
- A new snapshot starts with the resolved and available update version of the container's latest earlier snapshot when
  that names the same image version, provided the running digest is known (the same applies after the move to a
  canonical image version). A completed evaluation replaces both; a
  scan whose tag lookup finds *no tag data* or is *unsupported* stores none; a failed tag lookup or a processing error
  keeps the carried ones.
- When an update is available, the snapshot also stores the *available update version*: the recommended tag itself
  when it is a semantic or year-prefixed tag, otherwise the semantic tag the recommended alias resolves to. For a
  pinned target (rules P2 and P3 of *Pinned evaluation*) it is the version the pinned tag resolves to, or the pinned
  tag itself when it is a version or resolves to none. An older pinned alias, such as `16.3` under a running `16.4.2`,
  usually cannot be resolved, because the tags read hold no older version; it then shows itself.

### Input of an evaluation

- A runtime container is evaluated against at most 250 repository tags requested from its registry for the image's
  operating system and architecture ([Registries](registries.md)). Registry tags reach an evaluation only with names
  that are valid under the tag grammar ([Registries](registries.md#what-can-be-read)).
- Before evaluation, tags are dropped that were published before the current tag or that order below the current
  version (or, for `latest`, below the version `latest` resolves to), unless they carry the running digest. For a
  version line current tag the bound is the tag itself: a tag of its variant family whose line orders below it is
  not kept (and, where tags are inspected by name, not inspected), other forms and families are unaffected
  ([Registries](registries.md#bounded-tag-listings)). The current tag itself is always kept, with the metadata of the
  direct lookup of the current tag when that succeeded.
- A container with a [pinned tag](#pinned-tag) for the repository of its image gets the pinned tag looked up directly,
  for the same operating system and architecture, after the tag listing succeeded. This is at most one additional
  lookup per container; when the pinned tag is the running tag, that lookup's result is reused. A listing that fails,
  finds no repository or is unsupported has the same outcome with and without a pin.

### Evaluation rules

An evaluation returns one of *up to date*, *update available*, *needs review* or *unknown*, a summary, optional
details, an optional recommended tag and digest, and at most **50** candidates. Without a pin, the first rule that applies wins
(a pin adds *Pinned evaluation*):

1. **No tags** — *unknown*, "No registry tag information is available".
2. **`latest` unchanged** — the current tag is `latest` and the running digest equals the registry digest of `latest`:
   *up to date*.
3. **Semantic current tag** — candidates are the comparable tags that order above the current tag, are not
   pre-releases (unless the current tag is one), do not carry the running digest and were published after the
   current tag (when both timestamps are known). They are ordered highest first, ties broken by newest publication,
   and filtered by the major-upgrade policy below. If candidates remain, the first is recommended (*update
   available*). Otherwise, if the current tag was republished with a different digest, that is the update; otherwise
   *up to date*.
4. **Year-prefixed current tag** — candidates are the tags of the same year-variant family that order above the
   current tag, with the same digest and publication conditions; highest first. They are of the same year or, when
   the current tag and the candidate are both calendar tags, of any later year. No major-upgrade policy applies, and a
   later year is recommended only between calendar tags. Without candidates, a republished current tag is the update;
   otherwise *up to date*.
5. **Republished alias** — the registry digest of the current tag differs from the running digest: *update available*
   recommending the current tag with its new digest. Its candidates are the tags carrying that new digest: the
   current tag first, then tags of the same version line, then semantic tags, then newest and highest.
6. **Version line alias** — the running digest matches a semantic tag of the line: that tag is the current version and
   rule 3 is applied to it. The resolved current version is added to the candidates. Without a successor the result is
   *up to date*, "The running digest matches version tag '…'".
7. **Version line without patch tag** — the current tag is a version line tag, its registry digest equals the running
   digest, and no semantic tag of its line in the tags read carries that digest (so also when the line's patch tag
   fell outside the tags read). Candidates are the version line tags of the same variant family that order above the
   current tag, are not pre-releases (unless the current tag is one), do not carry the running digest and, when the
   current tag's publication time is known, were published after it (a candidate without a time is dropped). They
   are ordered by line, highest first, then the tag with the current tag's own suffix first, then newest publication,
   then name. Candidates of the current major are the in-line successors; the others are higher majors.
   - With a known publication time of the current tag and in-line successors: *update available* recommending the
     first of them, "Newer tag '…' is available", candidates the in-line successors followed by the higher majors
     (at most 50).
   - With in-line successors and an unknown publication time of the current tag (Docker Hub tags carry none today):
     *needs review*, "Newer version line tags are available and require manual review", details "Publication times
     are unknown, so a newer version line cannot be recommended", the same candidates, nothing recommended.
   - Otherwise *up to date*, "No newer version was found in the `<major>.x` version line". When higher majors exist,
     the details are "Tag '…' introduces a new major version and is not recommended yet", naming the first tag of the
     lowest higher major; there is no recommended tag and no candidate.
8. **Anything else** — every other tag that has a digest, does not carry the running digest (compared
   case-insensitively; an unknown running digest drops nothing) and was published after the current tag (when both
   timestamps are known; newest first, at most 50) is a candidate for *needs review*, "Alternative tags are
   available and require manual review". With no such tag the result is *up to date*, "No newer tags were identified".

### Major-upgrade policy

- When a successor exists in the current major line, the highest of them is recommended. Higher majors are kept as
  further candidates but are never recommended.
- When the only successors are in higher majors, only the **next** major (the lowest one above the current) can be
  recommended, and only when all of the following hold:
  - the next major has at least `DockerUpdateGuard:Scanning:MajorUpgradeMinimumReleaseCount` distinct candidate
    versions (default `2`, range `0`–`100`, `0` disables this condition);
  - and, unless `DockerUpdateGuard:Scanning:MajorUpgradeMinimumAgeDays` is `0` (default `30`, range `0`–`3650`):
    - the earliest known release of the next major (same variant family, with a publication timestamp) is exactly
      `<major>.0.0`, so a truncated tag history defers the upgrade;
    - that first release was published at least the configured number of days ago;
    - the most recent release of the current major line is known, at least that many days old, and not later than the
      first release of the next major (the current line is dormant, not maintained next to the new one).
- The policy applies to rules 3 and 6; a pinned tag is not restricted by it. Rule 7 never recommends a higher major and ignores the policy settings
  ([decision 0101](../decisions/0101-a-version-line-comparison-never-recommends-a-higher-major.md)).
- A recommended major upgrade carries the details "No newer version is available in the `<major>.x` version line".
- A deferred major upgrade yields *up to date*, "No newer version was found in the `<major>.x` version line", with the
  details "Tag '…' introduces a new major version and is not recommended yet". A republished current tag (rule 3)
  takes precedence over this result.
- The age conditions are measured against the application's clock at evaluation time and are inclusive: a release
  published exactly the configured number of days before counts as old enough. A deferred upgrade becomes a
  recommendation in a later scan without any other change.

### Pinned evaluation

With a pin that applies, the evaluation above runs first and only supplies further candidates; the result follows the
first of these rules. The registry answer is that of the direct lookup of the pinned tag. Digests are compared trimmed
and case-insensitively. P5 is decided by the scan, without any evaluation.

| Rule | Situation | Status | Recommended | Summary; details |
| --- | --- | --- | --- | --- |
| P1 | The tag exists and the running digest equals its registry digest, or the pinned digest when the registry reports none | *up to date* | none | `Running the pinned tag '<tag>'` |
| P2 | The tag exists, did not move and is not running (P1) | *update available* | the tag with its registry digest, else the pinned one | `Pinned tag '<tag>' is the update target`; `Pinned by the user on <yyyy-MM-dd>` (UTC), for a downgrade followed by `. This is a downgrade from '<running tag>'` |
| P3 | The tag exists, is not running (P1), and its registry digest differs from the pinned digest (both known) | *needs review* | the tag with the new digest | `Pinned tag '<tag>' now points to a different digest`; `The pinned digest was '<old>', the registry now reports '<new>'. Pin the tag again to confirm the new digest` |
| P4 | The registry answers *not found* for the tag | *needs review* | none | `Pinned tag '<tag>' is no longer available in the registry`; `Clear or change the pin` |
| P5 | The lookup of the pinned tag fails otherwise | assessment *Failed* | none | the registry's message |

- P4 applies also while the container runs the pinned digest, since the tag can no longer be pulled. An unknown running
  digest never matches P1.
- **Downgrade.** Two version line tags of one variant family compare by line. Otherwise the versions of both tags, or
  those their digests resolve to among the tags read and the pinned tag, compare by semantic version order or, for
  year-prefixed tags of one year-variant family and line, by their order. Tags these rules do not order get no note.
- **Candidates.** P2 and P3 list the pinned target first, with the pinned summary as reason, then the candidates of the
  normal evaluation without the pinned tag, at most 50 in all. A target without any digest is not listed. P4 lists the
  candidates of the normal evaluation. These carry the summary of the normal evaluation as reason. P1 has none.

### Runtime container assessment

Each container snapshot ([Docker instances](docker-instances.md)) carries an update assessment status and a message
(the summary, followed by the details when present). The message of a container evaluated with a pin, and of a failed
lookup of its pinned tag (P5), starts with `Pinned: `:

| Status | When |
| --- | --- |
| Not evaluated | Initial value of a new snapshot |
| Up to date | Evaluation result *up to date* |
| Update available | Evaluation result *update available* |
| Manual review required | Evaluation result *needs review*, which includes the pinned rules P3 and P4 |
| No tag data | Evaluation result *unknown*, or the registry reports the repository as not found |
| Unsupported | No registry client supports the image's registry |
| Failed | The tag lookup, that of a pinned tag included (P5), failed for any other reason, or processing the container raised an error; the message is the failure message |

A container that ends *Failed*, *Unsupported* or with *No tag data* because of the registry answer makes its runtime
scan run *partial*, with the message added to the run ([Scan engine](scan-engine.md)).

### Update findings and tag candidates

- For *update available* a finding of type *runtime image update* is created, for *needs review* one of type *tag
  recommendation*. Each finding references the scan run, the container snapshot, the image version it is about and,
  when a tag is recommended, the catalog image version of the recommended tag and digest
  ([Image catalog](image-catalog.md)).
- The candidates of the evaluation are stored as tag candidates with tag, digest, publication time, the candidate's own
  reason (*Pinned evaluation*) or else the evaluation summary, a rank equal to the candidate's 1-based position in the evaluation and a *recommended* flag on the
  candidate whose tag equals the recommended tag (case-sensitively for a pinned result). Candidates without a digest are not stored, since they offer no
  reliable update target; a finding can therefore hold fewer candidates than the evaluation produced, and ranks may
  have gaps.
  A finding holds each tag/digest pair at most once.
- Whenever a container was evaluated (including *no tag data* and *unsupported*), all active findings of the same
  container on the same Docker instance, except those of type *derived base runtime update*, are first deactivated: they
  become inactive, get a resolution timestamp and lose their tag candidates. Derived findings are replaced by the
  runtime check ([Base images](base-images.md#release-feeds-and-runtime-findings)). When the tag lookup failed, or processing the container raised an error (its snapshot is the fallback one of [Docker instances](docker-instances.md#container-snapshots) when its image version could not be determined), every finding of the container still active at that point stays active, keeps its tag candidates and moves to the container's new snapshot, which the pages read; findings the failed processing had already deactivated or created stay as they are.
- After a runtime scan of an instance, the active findings of containers that were no longer discovered are
  deactivated the same way.
- Findings of type *derived base runtime update* are owned by [Base images](base-images.md). A stored finding of the
  retired type 1 (*base image update*) is shown with its number as the type text.

### Pinned tag

- A user can pin one tag, with its digest, per runtime container (Docker instance and container id), and clear it
  again. A new pin replaces the previous one; tag and digest are stored trimmed, together with the registry repository
  of the container's latest snapshot and the time. Clearing a container without a pin does nothing. Pins stored by
  earlier versions are used as they are. A pin is removed together with its Docker instance or registry repository.
- A pin **applies** while the container runs an image of the repository it was made for. It then decides the update
  target of the next runtime scan (*Pinned evaluation*). For another repository it is kept and the evaluation is the
  normal one. Saving or clearing a pin starts no scan, changes no finding and triggers no container action.
- **Moving to a replacement.** A scan reads the pins of its Docker instance with one query before it evaluates any
  container. When a pin belongs to a container the discovery no longer finds, the scan moves it to a replacement:
  a discovered container without a pin and without any stored snapshot, whose direct predecessor (the container ID of
  the latest snapshot of the same name on the instance, names compared exactly) is that one. Only the container ID
  changes, and the move is saved at once. A pin cleared meanwhile is not moved. A replacement under another name, or
  one found while its predecessor still exists, starts without a pin.
- **State.** The state is derived from the pin and the container's latest snapshot, with no stored column: *none*
  (no pin), *other repository*, *not checked yet* (the snapshot has no scan run, the pin was saved after that run
  started, or the snapshot is *Failed* or not evaluated with a pin), *tag moved* (*Manual review required* with an
  available version), *tag missing* (*Manual review required* without one), else *applies*.
- **Effective update target.** A query returns the recommended tag and digest of the latest snapshot's active *runtime
  image update* finding only while the state is *applies* and the status is *Update available*; otherwise nothing. No
  action uses it yet ([Container actions](container-actions.md#actions)).
- A scan writes no pin except for the move, and no pin is changed or removed by evaluation. A pin changed or cleared
  after a scan has read the pins stays as made and takes effect with the next one.

## Limits and errors

- At most 250 tags per runtime container evaluation and at most 50 candidates per finding.
- Stored lengths: tag candidate tag 200 characters, digest 255, reason 500; finding summary 500, details 2000;
  resolved and available update version 200; assessment message 2000.
- Pinning a tag for a container that has no snapshot fails with "Runtime container '<instance id>/<container id>'
  was not found"; nothing is stored.
- Evaluation itself performs no I/O and has no failure state of its own; registry failures reach it only as missing
  tags and are reported through the assessment status above, with the registry's failure message.

## Related decisions

- [0043](../decisions/0043-runtime-findings-kept-through-a-failed-container-evaluation-move-to-its-new-snapshot.md):
  runtime findings kept through a failed container evaluation move to its new snapshot.
- [0044](../decisions/0044-a-runtime-container-whose-processing-fails-takes-what-it-could-not-determine-from-its-latest-earlier-snapshot.md):
  a runtime container whose processing fails takes what it could not determine from its latest earlier snapshot.
- [0061](../decisions/0061-calendar-year-prefixed-tags-are-compared-across-years.md): calendar year-prefixed tags are
  compared across years.
- [0100](../decisions/0100-a-version-line-tag-without-a-patch-tag-is-compared-with-the-version-line-tags-of-its-family.md):
  a version line tag without a patch tag is compared with the version line tags of its family.
- [0101](../decisions/0101-a-version-line-comparison-never-recommends-a-higher-major.md): a version line comparison
  never recommends a higher major.
- [0111](../decisions/0111-a-pinned-tag-replaces-the-update-target-and-the-major-upgrade-policy.md): a pinned tag
  replaces the update target and the major-upgrade policy.
- [0112](../decisions/0112-a-pin-moves-to-the-direct-replacement-of-its-container-by-name.md): a pin moves to the direct
  replacement of its container, by name.
- [0113](../decisions/0113-the-state-of-a-pin-is-derived-from-the-latest-snapshot.md): the state of a pin is derived from
  the latest snapshot.

## Not here

- Fetching tags, digests and publication times and registry support: [Registries](registries.md); retries:
  [Integration failures](integration-failures.md).
- Parsing and normalizing image references, the image version catalog: [Image catalog](image-catalog.md).
- Base-image resolution, derived .NET/nginx runtime findings and observed-image findings: [Base images](base-images.md).
- When runtime scans run, scan runs, retention and cleanup of findings and candidates: [Scan engine](scan-engine.md).
- Container discovery and snapshots: [Docker instances](docker-instances.md).
- Applying an update through Portainer: [Container actions](container-actions.md).
- How findings, candidates and the pin are displayed: [Web UI](web-ui.md).
