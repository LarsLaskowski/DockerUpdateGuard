# 0088: List table columns are sized for their longest fixed value at a 961 px window

- **Status:** Proposed
- **Date:** 2026-12-05
- **Area:** List pages
- **Source:** Issue #632
- **Supersedes:** —

## Context

Above 960 px the tables of My Images, Observed Images, Base Images, Docker Instances and Scan History are
fixed-layout (#458, PR #612), so a cell no longer widens its column, and only some cells broke long words: text wider than the column runs into the next
cell. #458 gave each table column proportions; the shipped shares differ from them without a recorded reason. At a
961 px window under a classic 15 px scrollbar the tables are about 880 px wide, the first and last column with 20 px
instead of 16 px of outer padding, and measured in Chrome with the
shipped Inter several values do not fit their column: the Scan History type `RuntimeContainer` (12 %), the Docker
Instances network rates on one line (23 %), the headers of the 8 % columns, and on My Images and Observed Images the
`Base images affected` chip beside the rescan button (24 %). Some of #458's proportions are narrower still (type
14.3 %, connection 9.3 %, CPU 7 %, network 15.1 % with the whole value on one line).

## Options considered

1. **#458's proportions everywhere** — follows the design, but the type, connection, CPU, containers, running and
   vulnerability columns fall below what their fixed values need, so words break inside and the chip covers the
   rescan button.
2. **Keep the shipped shares and only let every cell wrap** — the smallest change, but the 8 % heads and the type
   still break inside words, and the one-line network value still overflows into *Containers*.
3. **The whole network value on one line** — needs 27.4 % of the Docker Instances table; the seven other columns
   then cannot hold their heads and values.
4. **Every column at least as wide as its longest fixed value at a 961 px window, padding included, the network
   rates on one line each (chosen)** — no word of a head or a fixed value breaks from 961 px; the shares of all five
   tables differ from #458.
5. **Narrower cell padding or wrapping chips** — would make room, but changes the spacing and the chips of every list
   page, which #458 fixed.

## Decision

At every width every list table cell, head included, breaks a word anywhere rather than overflow, and above 960 px
each column's share is at least what its head's longest word and its longest fixed value (an enum name, a status with its dot, a
chip beside the rescan button, one network rate) need at a 961 px window; the shares and the rule are in
[List pages](../areas/list-pages.md#layout).

## Consequences

All five tables differ from #458's proportions, Base Images only slightly; the free-text columns (names,
references, endpoints, errors) give up the width. A longer enum name, status, chip text or a new column needs a new
measurement and possibly new shares. Free text still breaks inside words when it has no break opportunity, by design.