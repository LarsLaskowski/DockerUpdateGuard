# 0111: A pinned tag replaces the update target and the major-upgrade policy

- **Status:** Accepted
- **Date:** 2026-12-24
- **Area:** Update detection
- **Source:** Issue #291
- **Supersedes:** —

## Context

The tag a user selected for a runtime container had no effect on its evaluation. Issue #291 decides that the selection
becomes a pin: the evaluation of that container uses it as its target. The evaluation compares tags of one variant
family upwards and holds back major upgrades deliberately, and the tag list it gets is filtered to tags at or above
the running one, so neither an older pin nor one of another variant fits into it.

## Options considered

1. **Rules of their own for a pinned container, on the registry's direct answer for the pinned tag** — works for older
   tags and other variants and tells a deleted tag from an unlisted one; costs one lookup per pinned container. Chosen.
2. **Add the pinned tag to the list and prefer it in the existing rules** — the ordering and policy rules would have to
   be bypassed one by one, and a missing tag looks like one that was not read.
3. **Apply the major-upgrade policy to pins as well** — a user who chose a major explicitly would be told to wait. The
   Product Manager decided that the user's choice wins.
4. **Follow a republished pinned tag silently** — the pin names a digest the user saw; accepting another one unseen
   defeats it. The user confirms a moved tag.

## Decision

A runtime container with an applying pin is evaluated against that pin alone, whatever version order, variant family
and major-upgrade policy say; the normal evaluation only supplies further candidates. The rules are in
[Update detection](../areas/update-detection.md).

## Consequences

- The evaluation stays free of I/O; the scan looks the pinned tag up and passes plain data.
- Newer releases, security fixes included, do not change the status of a container that runs its pinned tag.
- Selections stored before this change become pins with the first scan after the upgrade.
- An update action can take the pin as its target
  ([#474](https://github.com/LarsLaskowski/DockerUpdateGuard/issues/474)).
