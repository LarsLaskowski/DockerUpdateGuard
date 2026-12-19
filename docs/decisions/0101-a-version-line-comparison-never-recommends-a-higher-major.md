# 0101: A version line comparison never recommends a higher major

- **Status:** Accepted
- **Date:** 2026-12-19
- **Area:** Update detection
- **Source:** Issue #697
- **Supersedes:** —

## Context

The comparison of version line tags ([0100](0100-a-version-line-tag-without-a-patch-tag-is-compared-with-the-version-line-tags-of-its-family.md))
finds successors in higher majors as well (`20.0-trixie` for `19.0-trixie`). For semantic tags the major-upgrade
policy recommends the next major once it has enough releases, its first release `<major>.0.0` is old enough and the
current line has gone dormant. The images that publish only two-part tags, PostgreSQL first among them, maintain
several majors side by side and rebuild all of them together, and a major upgrade of such an image (a database) needs
a data migration.

## Options considered

1. **Apply the major-upgrade policy** — one rule for both tag kinds, but its checks are written for semantic history:
   the first release would have to become `<major>.0`, and the dormancy condition never holds for lines rebuilt side
   by side, so it would defer forever with the default settings and recommend a database major upgrade after two
   minors once `MajorUpgradeMinimumAgeDays` is `0`.
2. **Never recommend a higher major in the version line comparison** — the higher major is named in the details of
   the *up to date* result, as a deferred major upgrade is.

## Decision

Option 2: the version line comparison recommends only successors of the current major; a higher major is never
recommended and is named in the details, and the `MajorUpgradeMinimumReleaseCount` / `MajorUpgradeMinimumAgeDays`
settings do not apply to it ([Update detection](../areas/update-detection.md#major-upgrade-policy)).

## Consequences

- An operator who switched the policy's conditions off still gets no major recommendation for a two-part tag; the
  details name the new major instead.
- Revisit when an image appears that publishes only two-part tags and retires a major once the next one is out.