# 0110: The image lists hold the status and its actions in one column and narrow the cell padding below 1200 px

- **Status:** Proposed
- **Date:** 2026-12-24
- **Area:** List pages
- **Source:** Issue #282
- **Supersedes:** 0088 — amends it for My Images and Observed Images only: narrower cell padding in the narrow table layout, and the
  chip `Missing from account` may wrap; 0088 stays unedited

## Context

My Images and Observed Images get a status with the actions *Disable*, *Enable* and *Delete*. Their six columns already
use the whole width at a 961 px window (about 880 px), sized by
[0088](0088-list-table-columns-are-sized-for-their-longest-fixed-value-at-a-961-px-window.md) for the longest fixed
value. Measured with the shipped Inter, the chip `Missing from account` needs 142 px on one line and 92 px on two, and
the vulnerability cell needs 193 px for its chip beside the rescan button.

## Options considered

1. **A status column and an actions column** — two more columns take about a quarter of the table; names and
   references keep a few characters per line.
2. **Status and actions below the name** — no new column, but the issue asks for a *Status* column.
3. **One status column with the chip and the actions below it, with the present padding** — name and image together keep
   22 % at 961 px, too little for either.
4. **The same column with 8 px instead of 16 px of inner cell padding between 961 and 1199 px and a chip that wraps at
   its spaces** — name and image keep 30 %; the two tables look denser there than the other lists, as the detail page
   tables already do. Chosen.
5. **Actions behind a menu button** — narrower, but hides *Disable* and *Delete* behind another click.

## Decision

Both tables show the state chip and its action buttons in one *Status* column; below 1200 px their cells use 8 px of
inner padding, and the status chip is the one chip of a list table that may wrap at its spaces. The shares are in
[List pages](../areas/list-pages.md#layout).

## Consequences

The rule of 0088 still holds for every other value of the two tables. A longer status text or a third action in a row
needs a new measurement.
