# 0089: The usage cells stand in one row only when the wide layout gives them room for all three

- **Status:** Proposed
- **Date:** 2026-12-05
- **Area:** Detail pages
- **Source:** Issue #633
- **Supersedes:** —

## Context

The three resource usage cells (`CPU`, `Memory`, `Network`) are one component shared by the Runtime Container
detail, the Docker Instance detail and the single-instance panel of the Docker Instances list. Their grid fitted as
many 220 px columns as the panel held (`auto-fit`) and stacked them below 960 px (#456). Beside the 320 px *Details*
column of the Runtime Container detail the panel holds only two such columns between 960 px and about 1110 px, so
*Network* fell to a second row, kept its left hairline and indent, and no line parted the rows. The room the cells
get at a given window width differs per page: on the two Docker Instance pages the panel is about 340 px wider.

## Options considered

1. **Keep `auto-fit`, fix the borders** — no selector knows which cell starts a row, so the hairlines of a 2 + 1
   grid cannot be drawn right.
2. **Window breakpoints per page** — three columns from 960 px in general and from about 1110 px inside the
   two-column detail layout; the second value depends on the page padding, the *Details* width, the panel padding
   and the scrollbar, and goes stale when one of them changes.
3. **A container query alone** — one row whenever the cells' own width holds three 220 px cells; simple, but on the
   one-column layout below 960 px the cells would stand in a row again, against the stacking #456 approved.
4. **A container query inside the wide layout (chosen)** — one row only from 960 px and only when the cells' own
   width holds three 220 px cells, stacked otherwise; the threshold follows the room the page really gives.

## Decision

The usage cells are their own size container: they stand in one row, parted by vertical hairlines, only from a
960 px window and when they are at least 660 px wide together, and otherwise stack, parted by horizontal hairlines;
the layout is in [Detail pages](../areas/detail-pages.md#layout).

## Consequences

No mixed 2 + 1 grid can occur on any page that shows the cells. The Runtime Container detail stacks them up to
about 1110 px (more with a classic scrollbar). A browser without container queries shows them stacked at every
width. Another page that shows the cells gets the same rule without a new breakpoint.