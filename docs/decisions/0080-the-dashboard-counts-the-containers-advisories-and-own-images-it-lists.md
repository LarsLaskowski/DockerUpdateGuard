# 0080: The dashboard counts the containers, advisories and own images it lists

- **Status:** Proposed
- **Date:** 2026-11-29
- **Area:** Web UI
- **Source:** Issue #453
- **Supersedes:** —

## Context

The dashboard of the flat refresh (#450) lists concrete items under a headline sentence: running containers with an
available update, advisories that affect running containers, and own images with a base runtime alert. Until now it
showed counts of findings: every active update finding (of all types, also of images no container runs), the active
vulnerability findings of running containers (one advisory counted once per image version), and the active
derived-runtime findings of own images. A finding count beside a list of other things cannot agree with the list's
length or with its "N more" link. The issue left the choice to the spec.

## Options considered

1. **Count what is listed (chosen)** — the headline, the panel count and the "more" figure are one number per list;
   update findings of images no container runs and findings of image versions no container runs no longer appear on
   the dashboard, only on Observed Images, My Images and Vulnerabilities.
2. **Keep the finding counts and give each list a second figure for its length** — nothing disappears from the
   dashboard, but every panel shows two numbers that differ for reasons the user cannot see there, and the headline
   names neither.

## Decision

The dashboard's counts are the number of running containers in the update state *Update available*, the number of
distinct active advisories affecting at least one running container, and the number of own images with a base
runtime alert; its lists show the first entries of the same sets, with the values the Runtime Containers,
Vulnerabilities and My Images pages compute for them. The rules are stated in [Web UI](../areas/web-ui.md).

## Consequences

The headline can read *Everything is up to date.* while an observed image no container runs has an update finding;
the all-clear text therefore speaks of available updates, not of update findings. An advisory row shows the severity,
packages and fixed versions of all its active findings, as the Vulnerabilities page does, also when some come from
image versions no container runs. Showing findings of non-running images on the dashboard again needs a list of its
own, not a change of these counts.
