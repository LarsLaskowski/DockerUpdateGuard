# 0092: Tag candidate chips carry no tooltip, because their reason is the finding's summary

- **Status:** Proposed
- **Date:** 2026-12-06
- **Area:** Detail pages
- **Source:** Issue #637
- **Supersedes:** —

## Context

The *Update findings* table of the detail pages showed each tag candidate as a chip whose reason appeared only in a
tooltip on mouse hover; the chip cannot take the focus, so keyboard and touch users could not read it (#637). The
update scan stores the evaluation's summary both as the finding's summary and as the reason of each of its candidates
([Update detection](../areas/update-detection.md#update-findings-and-tag-candidates)), and the table already shows the
finding's summary as text in the same row.

## Options considered

1. **Drop the tooltip (chosen)** — the reason stays readable for every user as the row's summary; nothing is added.
2. **A muted reason line under each chip** — repeats the row's summary once per candidate, up to 50 times.
3. **A focusable chip described by the reason (`aria-describedby`)** — reaches keyboard and screen reader users but
   not touch users, adds a tab stop per candidate that does nothing, and announces the summary again for each.
4. **Show a candidate's reason only where it differs from the summary** — the single write path never makes them
   differ, so the branch would be dead code.

## Decision

The table shows the candidates' chips without a tooltip; the reason is read as the finding's summary in the same row.
The resulting display is described in [Detail pages](../areas/detail-pages.md#image-detail-pages).

## Consequences

- If a later change gives candidates a reason of their own, the table needs a visible place for it, and this record is
  revisited.
- The *Available tag candidates* panel of the Runtime Container detail keeps its own `Reason` column.