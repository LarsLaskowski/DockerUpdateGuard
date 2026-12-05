# Plan: List table cells overflow into the next column between 960 and 1250 px

Source: Issue #632
Tier: standard — changes how five pages lay out their tables above 960 px (stylesheet and one Razor cell), a visible behavior change with no security control.
Security areas touched: none

## Problem / root cause

`src/DockerUpdateGuard/wwwroot/app.css:967-982` (the issue's line 948 is stale): the base rule
`.dug-list-table .mud-table-cell` sets only `min-width: 0`, while `@media (min-width: 960.02px)` makes the tables
`table-layout: fixed`. `overflow-wrap: anywhere` stands only on `__stacked` cells and the image, base-image, endpoint,
error and base-image line cells (`app.css:971-975`, `1698-1728`, `1743-1749`), so every other body cell and every head
lets an unbreakable word overflow into its neighbour. Two cells cannot wrap at all: the Docker Instances network cell
is `white-space: nowrap` (`app.css:1751-1753`) and every `.dug-chip` is (`app.css:488-497`). The shares
(`app.css:1827-1971`) leave several columns narrower than their fixed values at a 961 px window (*Verified facts*).

Related defect found: on My Images and Observed Images the `Base images affected` chip (141 px) is wider than the
details track beside the 44 px rescan button at 961 px (24 % column), so it covers the button inside its own cell.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | Base rule sets only `min-width: 0`; fixed layout from 960.02 px | `app.css:967-982` | confirmed |
| 2 | The cells the issue lists and all heads have no wrap rule | `app.css` sweep for `overflow-wrap` (lines above) | confirmed |
| 3 | `MudTh` renders `th.mud-table-cell`, so the base rule reaches heads; MudBlazor 9.14.0 sets no `white-space` on cells | MudBlazor.min.css (`… th.mud-table-cell`, `.mud-table-cell{display:table-cell;padding…}`); `ListPageAssert.GetHeads` reads `thead th` | confirmed |
| 4 | Type cell renders `scanRun.Type.ToString()`; `RuntimeContainer` is 118.5 px at 14 px Inter | `UI/ApplicationViewService.cs:1092`; Chrome probe below | confirmed |
| 5 | Built shares are the issue's "Built" column; Scan History 12/12/11/20/17/28 | `app.css:1827-1971` | confirmed |
| 6 | #458's proportions as percentages: My Images 13.5/20.3/20.3/8.1/17.6/20.3, Observed 13.3/22.7/18.7/10.7/14.7/20, Base 19/28.6/23.8/11.1/17.5, Docker 10.5/19.8/9.3/14/7/16.3/15.1/8.1, Scan History 14.3/12.9/11.4/18.6/14.3/28.6 | #458 *Scope* ratios (1 : 1.5 : …) | confirmed |
| 7 | #458's plan promised those proportions; nothing records the deviation | #458 working record (plan, *CSS*); `list-pages.md:147-149` says only "fixed shares" | confirmed |
| 8 | Network value is `{rx} ↓ / {tx} ↑`, each rate up to `1023.9 KB/s` | `UI/ResourceUsageFormatter.cs:54-77,104-109` | confirmed |
| 9 | At a 961 px window the table is about 880 px wide: page padding 2×32, panel border 2×1, classic 15 px scrollbar; cell padding 2×16 | `app.css:287-292`, `713-718`, `467-477`; computed (overlay scrollbars give 895 px) | confirmed |
| 10 | Text widths in Chrome headless with the shipped `InterVariable.woff2`: heads (13 px/500) Containers 67.8, Connection 71.5, Updates 52.0, Observed 60.8, Endpoint 55.1, Memory 51.6; values (14 px) RuntimeContainer 118.5, NamedPipe 76.5, NotScanned 81.8, containers 69.7, `1023.9 KB/s ↓ /` 103.6, whole network value 178.0 typical / 208.5 worst; (13 px) Scheduled 65.4, `2026-12-05` 73.2; chip (12 px/600) `Base images affected` 124.8 + 16 padding, `Findings detected` 104.1 + 16 | probe page in the scratchpad measuring `getBoundingClientRect` of spans | confirmed |
| 11 | Today at 961 px the network cell (23 % → 170 px content) overflows into *Containers* with a typical value | computed from facts 9, 10 | confirmed |
| 12 | Rescan cell: details track `minmax(0, 1fr)`, gap 0.35rem, 44 px button | `app.css:417-422`, `825-829` | confirmed |
| 13 | The real pages show no overlap at the planned shares | to verify: AC4 manual check by the Product Manager, step 7 (so far computed from facts 9, 10, 14) | unverified |
| 14 | Above 960 px the first and last cell of every `.section-table` row (head and body) has 20 px instead of 16 px on its outer side | `app.css:1321-1337` | confirmed |

## Acceptance criteria

- AC1: Head and body cells of the five list tables carry `overflow-wrap: anywhere` from the top-level rule
  `.dug-list-table .mud-table-cell`, and no rule of those tables sets `white-space: nowrap` on a cell (a column class the pages put on
  `MudTh`/`MudTd`; the span class `docker-instances-table__rate` is none) at the top level or above 960 px, nor
  another `overflow-wrap` value.
- AC2: Above 960 px the column shares are exactly those of the table in *Approach*, per page and for the
  single-instance modifier.
- AC3: The Docker Instances network cell shows each rate as its own one-line span (`docker-instances-table__rate`,
  `white-space: nowrap`), its text unchanged (`ResourceUsageFormatter.FormatCurrentNetwork`), and `n/a` without
  spans when there is no usage.
- AC4: At 961, 1024, 1100, 1280 and 1400 px no head and no cell content overlaps a neighbouring cell or the rescan
  button on the five pages, with a Scan History `RuntimeContainer` run, two Docker instances one of which has a
  single-word name of at least 30 characters, and where available an image with `Base images affected`.
- AC5: `docs/areas/list-pages.md` states the shares and the reason they differ from #458 (decision 0088).

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `AppStylesheetListPagesCellsBreakWordsAnywhere`, `AppStylesheetListPagesCellsSetNoNowrap` | `AppStylesheetListPagesTests.cs` |
| AC2 | `AppStylesheetListPagesColumnSharesFrom960Px` (one `DataRow` per table and the single modifier, the expected shares in column order) | `AppStylesheetListPagesTests.cs` |
| AC3 | `AppStylesheetListPagesNetworkRateStaysOnOneLine`; `DockerInstancesRenderNetworkCellKeepsEachRateTogether`, `DockerInstancesRenderNetworkCellWithoutUsageShowsNotAvailable` | `AppStylesheetListPagesTests.cs`, `DockerInstancesRenderTests.cs` |
| AC4 | manual: the Product Manager, on a local run of the branch head (`README.md`, *Running the application*), step 7 Manual test; result recorded in the PR | — |
| AC5 | check: the Reviewer compares the area document with `app.css` in step 8 | — |

## Approach

**Wrap rule.** Add `overflow-wrap: anywhere` to the existing top-level `.dug-list-table .mud-table-cell` block
(`app.css:967`), no new block (`css:S4666`). It is inherited by links, status texts and secondary spans. The per-column
`overflow-wrap` declarations stay (they carry other properties); no list-table rule may set another value.

**Network.** In `DockerInstances.razor:75` the cell renders, when `CurrentResourceUsage` is not null,
`<span class="docker-instances-table__rate">{rx} ↓</span> / <span class="docker-instances-table__rate">{tx} ↑</span>`
with `ResourceUsageFormatter.FormatBytesPerSecond`, so its text equals `FormatCurrentNetwork`; otherwise
`FormatCurrentNetwork(null)` (`n/a`). The rule `.docker-instances-table .docker-instances-table__network { white-space:
nowrap; }` (`app.css:1751`) becomes `.docker-instances-table .docker-instances-table__rate { white-space: nowrap; }` in
place. Below the width of both rates the line breaks at the separator; each rate stays whole.

**Shares.** Rule: from 961 px every column is at least (longest head word or longest fixed value + its padding) /
880 px, the padding being 32 px, or 36 px for the first and last column (fact 14); free-text columns take the rest.
No table keeps #458's proportions exactly. Minimum → planned (%):

| Table | Columns in order | Minimum | Planned |
| ----- | ---------------- | ------- | ------- |
| My Images | name, image, scan, running, runtime, vulnerabilities | 8.2 / 8 / 14.8 / 11.6 / 9.3 / 25.7 | 14 / 20 / 15 / 12 / 13 / 26 |
| Observed Images | name, image, scan, updates, runtime, vulnerabilities | 8.2 / 8 / 14.8 / 9.5 / 9.3 / 25.7 | 14 / 21 / 15 / 10 / 14 / 26 |
| Base Images | base-image, parents, containers, observed, vulnerabilities | 8.4 / 8.8 / 11.4 / 10.5 / 17.7 | 19 / 28.2 / 23.7 / 11.1 / 18 |
| Docker Instances | name, endpoint, connection, scan, cpu, memory, network, containers | 8.2 / 9.9 / 12.3 / 14 / 9.7 / 9.5 / 15.4 / 11.8 | 10 / 13.5 / 12.5 / 14 / 10 / 10 / 18 / 12 |
| Docker Instances single | name, endpoint, connection, scan, containers | 8.2 / 9.9 / 12.3 / 14 / 11.8 | 18 / 30 / 14 / 22 / 16 (unchanged) |
| Scan History | type, status, trigger, target, started, error | 17.6 / 14 / 11.1 / 8.2 / 12 / 7.6 | 18 / 14 / 11.5 / 16.5 / 13 / 27 |

Each row sums to 100. Vulnerabilities on My Images and Observed Images: chip 140.8 + gap 5.6 + button 44 + 36; Base Images: chip 120.1 + 36.
Started may wrap between date and time. The Dev edits only the `width` values at `app.css:1827-1971`.

No new user-visible text.

Early draft PR: no — the manual check runs on a local build

## Options considered

1. #458's proportions everywhere — type, connection, CPU, containers, running and vulnerability columns fall below
   their minimum (table above): words break inside and the chip covers the rescan button.
2. Keep the shipped shares, add only the wrap rule (the issue's minimal fix) — 8 % heads and `RuntimeContainer`
   still break inside words; the nowrap network value still overflows into *Containers* at 961 px (fact 11).
3. Whole network value on one line — needs 27.4 %; the seven other minima then sum to more than the remaining 72.6 %.
4. Network `white-space: normal` without spans — no markup change, but from about 1110 px a rate splits
   (`… / 1023.9` | `KB/s ↑`).
5. Narrower cell padding or wrapping chips in list tables — changes the spacing and chips #458 fixed on every page.

Chosen: wrap rule, rate spans, shares above (decision 0088).

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `wwwroot/app.css` | wrap rule, rate rule, shares |
| DockerUpdateGuard | `Components/Pages/DockerInstances.razor` | network cell spans |

## Signatures (for the Dev's skeleton)

None: no API member changes; the Razor markup uses the existing public `ResourceUsageFormatter.FormatBytesPerSecond`
and `FormatCurrentNetwork`. No skeleton.

## Test files

`src/Tests/DockerUpdateGuard.Tests/AppStylesheetListPagesTests.cs` and
`src/Tests/DockerUpdateGuard.Tests/DockerInstancesRenderTests.cs` (new tests only). The existing
`AppStylesheetListPagesTablesStayInsidePanelFrom960Px` and `AppStylesheetListPagesCardCellsWrapLongValues` stay
unchanged: their inputs still hold. Existing call sites of a changed signature: none.

Files no unit test can cover: none.

## Areas

`docs/areas/list-pages.md` (2035 words, +~170 words): *Docker Instances* — *Network* "(one line)" becomes "each
rate on one line; the two rates break at the separator when the column is too narrow for both". *Layout* — the
"fixed shares" sentence gains the share table above (planned column only), the rule (every column at least as wide
as its head's longest word and longest fixed value at a 961 px window, outer padding included; all five tables deviate from #458 for that reason), and that heads and
values break anywhere at every width instead of overlapping.
*Related decisions* — link 0088.

## Documentation updates

- `docs/areas/list-pages.md` — as *Areas*, Dev, after the code is green.
- `docs/ARCHITECTURE.md`, `README.md`, `web-ui.md:70` — swept, nothing changes (no list-table widths there).
- Image build check (`.squad/stack.md`): a `.razor` file and a static web asset change — Dev, before step 7.

## Architecture check

No guarantee of `docs/ARCHITECTURE.md` or `.squad/project.md` is touched: stylesheet and markup of one page only.

## Security considerations

- [x] no limits
- [x] none: no exception reaches a message

## Decision records

- `docs/decisions/0088-list-table-columns-are-sized-for-their-longest-fixed-value-at-a-961-px-window.md` (Proposed)

## Challenge

- **Major 1 (outer padding 20 px):** accepted. `app.css:1321-1337` gives the first and last cell 20 px on the outer
  side above 960 px (fact 14). Minima recomputed with 36 px for those columns, the single modifier included; new
  shares: Scan History type 18 (target 16.5), Docker Instances containers 12 (endpoint 13.5), My Images and Observed
  Images vulnerabilities 26 (runtime 13 / 14), Base Images vulnerabilities 18 (parents 28.2, containers 23.7). Base
  Images now deviates from #458 too; *Approach*, *Areas* and decision 0088 say so. AC2 and AC5 refer to the table and
  need no new wording.
- **Minor 2 (wrap rule at every width):** accepted. The rule is in the top-level block and so applies to the cards
  as well, where card cells already wrapped; decision 0088 and the *Areas* text now say "at every width".

## Out of scope / follow-ups

Runtime Containers and the Vulnerabilities table are not `.dug-list-table` tables and are not changed.