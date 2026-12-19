# 0100: A version line tag without a patch tag is compared with the version line tags of its family

- **Status:** Proposed
- **Date:** 2026-12-19
- **Area:** Update detection
- **Source:** Issue #697
- **Supersedes:** —

## Context

A version line tag (`<major>.<minor>[-<suffix>]`, such as `19.0-trixie`) was treated only as an alias of the newest
patch of its line: the evaluation resolved it to the semantic tag carrying the running digest and compared that one.
PostgreSQL publishes no patch component (`19.0`, `19.1`, ...), so the resolution failed and the container fell through
to the review rule, which offered every other tag — the tag's own aliases with the running digest among them — as
*Manual review required*. A newer minor such as `19.1-trixie` would never have been recommended. The registry listing
of such an image mixes the line tags of several variant families (`trixie`, `bookworm`, `alpine`, `alpine3.24`),
single-component aliases (`19-trixie`) and pre-release tags (`19rc2-trixie`).

## Options considered

1. **Only drop the running digest from the review candidates** — the aliases disappear, but every tag of another
   line or family still makes the container *needs review*, and a newer minor is never recommended.
2. **Mix version line tags into the semantic comparison** (`19.0` as `19.0.0`) — one ordering for both kinds, but a
   line tag and the patch tag it currently aliases (`1.27-alpine`, `1.27.3-alpine`) would compare as different
   versions, and images that publish patch tags would get line tags as successors.
3. **Compare version line tags among themselves by major and minor, only when no patch tag carries the running
   digest** — images with patch tags keep the alias resolution; images without them get a version comparison.
4. **As 3, but also order tags of the same line by their variant segments**, as semantic tags are — the more specific
   spellings of one line (`19.0-alpine3.24` beside `19.0-alpine`) name older builds of the same release, so a running
   `19.0-alpine` would be told to "update" to an older image.

## Decision

Option 3: when the current tag is a version line tag whose registry digest equals the running digest and no semantic
tag of its line carries that digest, it is compared with the version line tags of its variant family by major, then
minor, a release above a pre-release of the same line; the variant segments never order tags of one line. The rules
are in [Update detection](../areas/update-detection.md#evaluation-rules).

## Consequences

- A container on `19.0-trixie` is *up to date* until `19.1-trixie` appears, which is then recommended.
- Two tags of the same line in one family never succeed each other, also when the more specific one is newer; a
  rebuild of the running tag still shows up as a republished alias.
- A newer line beyond the 250 tags read from a registry that lists names alphabetically is not seen, as for semantic
  tags.
- A higher major is handled by [0101](0101-a-version-line-comparison-never-recommends-a-higher-major.md).