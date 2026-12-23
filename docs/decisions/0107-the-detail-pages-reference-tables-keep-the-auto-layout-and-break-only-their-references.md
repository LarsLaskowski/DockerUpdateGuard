# 0107: The detail pages' reference tables keep the auto layout and break only their references

- **Status:** Accepted
- **Date:** 2026-12-23
- **Area:** Detail pages
- **Source:** Issue #726
- **Supersedes:** —

## Context

Above 960 px the base image chain, running containers, update findings and tag candidate tables use the browser's auto
layout, where a word that cannot break holds its column open. A long image reference, or a row of tag chips that could
not wrap, made them wider than their panel (#726): 1160 px and 829 px for the chain and the containers, and 2313 px for
ten tag chips, in 501 px at a 961 px window with a classic scrollbar. Unlike the vulnerability findings table
([0106](0106-the-vulnerability-findings-table-sizes-its-fixed-values-in-pixels.md)) each of them has only one to three
columns of free text beside heads, chips and dates.

## Options considered

1. **Auto layout, only the reference cells break anywhere, tighter padding below 1200 px (chosen)** — heads, chips and
   buttons stay unbreakable and so hold their column open without a width per column; the columns follow the content, so
   short references leave room for the other cells. A tag chip or an instance name too long for the panel still widens
   its table.
2. **Fixed layout with a width per column, as 0106** — never scrolls, but needs two sets of widths for each of four
   tables, a new measurement for each new chip text, and gives short values the same room as long ones; a chip wider than
   its share would run into the next cell.
3. **Break words anywhere in every cell** — one rule, but heads, chips and dates no longer hold their column open and
   break inside the word (0106, option 1).
4. **The breakable cells without the tighter padding** — smaller, but at a 961 px window a recommended tag candidate
   (503 px) and a 20 character tag chip (505 px) still widen their table past 501 px.
5. **Cut references with an ellipsis** — even rows, but hides the tag, the part of a reference the operator compares.

## Decision

The four tables and the containers table of a Docker instance keep the auto layout; only the cells that hold an image
reference, a tag or a container name break anywhere, tag chips wrap onto further lines together with their resolved
version, a date column has a minimum width, and below 1200 px every table of the main
column has the tighter cell padding of 0106. The rules are in [Detail pages](../areas/detail-pages.md#layout).

## Consequences

- A new table or column that shows a reference marks its cell as breakable; it needs no measured width.
- A tag chip longer than about 19 characters at a 961 px window (about 41 from 1200 px) still makes *Update findings*
  scroll, because chips stay whole.
- Near 961 px a long reference takes seven or more lines.
- *Container actions* has no reference and is not solved by this:
  [0108](0108-the-action-history-names-the-requester-under-the-request-time-to-fit-its-panel.md) gives it fewer columns.
