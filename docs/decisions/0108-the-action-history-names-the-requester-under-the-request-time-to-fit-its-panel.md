# 0108: The action history names the requester under the request time to fit its panel

- **Status:** Proposed
- **Date:** 2026-12-23
- **Area:** Detail pages
- **Source:** Issue #734
- **Supersedes:** —

## Context

At a 961 px window the action history of *Container actions* has 494 to 501 px, depending on the scrollbar. Its six
columns need 503 px with dates broken at their hyphens and 553 px with whole dates (#734). Heads, chips and dates hold
the columns open, so the reference wrapping of
[0107](0107-the-detail-pages-reference-tables-keep-the-auto-layout-and-break-only-their-references.md) does not help.
*Requested by* takes 78 px for a value that is always `UI`
([0035](0035-action-runs-are-an-audit-history-written-before-portainer-is-contacted.md)). The date column minimum of
0107 included the cell padding, so from 1200 px, where the padding is wider, a long message still broke the date.

## Options considered

1. **Requester as a muted line under the request time, date minimum without padding (chosen)** — five columns fit with
   whole dates at every width, and the requester stays visible; its own head is gone.
2. **Only the date column class on both date columns** — smallest change, but the table then needs 585 px.
3. **Completion time under the request time** — also saves a column, but two times in one cell need labels, and a
   run's end is harder to scan than a requester that never varies.
4. **Leave the requester out** — saves the same width, but hides a recorded part of the audit history.
5. **Fixed layout as [0106](0106-the-vulnerability-findings-table-sizes-its-fixed-values-in-pixels.md)** — never
   scrolls, but the six columns need more than the panel has, so heads, chips or dates would break.
6. **Two date minimums, below and from 1200 px** — works, but each new cell padding needs another value.

## Decision

The action history shows the requester as a muted line in the *Requested* cell instead of a column of its own, and the
minimum width of a date column counts the date alone, without the cell padding. The rules are in
[Web UI](../areas/web-ui.md#container-actions-section) and [Detail pages](../areas/detail-pages.md#layout).

## Consequences

- At a 961 px window the five columns need about 480 px; a longer status text or a sixth column needs a new measurement.
- Near 961 px *Message* is about 100 px wide, so a long message makes a tall row.
- A requester longer than a date, possible only once the application has a sign-in, widens the column.
- *Published* and the first column of *Running containers* keep their dates whole from 1200 px as well.
