# 0113: The state of a pin is derived from the latest snapshot

- **Status:** Proposed
- **Date:** 2026-12-24
- **Area:** Update detection
- **Source:** Issue #291
- **Supersedes:** —

## Context

The pages and a later update action need to know whether a pin applies, moved, is missing or was not checked yet. Issue
#291 rules out a database migration, and the snapshot a scan stores holds the status, the message and the available
version, but nothing that says a pin was used.

## Options considered

1. **Derive the state from the pin and the latest snapshot, recognizing a pinned evaluation by the fixed prefix of the
   assessment message** — no migration, and a changed pin invalidates the state by its time alone. Chosen.
2. **Store the state in a column** — explicit, but needs a migration and has to be reset with every change of a pin.
3. **Take status and time alone** — a selection from before the upgrade is older than the latest scan and would count as
   checked, so an unpinned recommendation would be offered as the pin's target.
4. **Ask the registry when a page opens** — a page would wait for a registry, and the answer could differ from the stored
   finding.

## Decision

One helper derives the state from the pin and the latest snapshot; the scan and that helper share the constant of the
message prefix. The states are in [Update detection](../areas/update-detection.md).

## Consequences

- The prefix is part of a contract: changing it makes stored snapshots count as not checked until the next scan.
- A pin saved while a scan runs counts as not checked until the next scan, even when that scan has already used it.
- When the snapshot table changes for another reason, a stored marker can replace the prefix.
