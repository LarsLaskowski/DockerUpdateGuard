# Plan: Detail pages overflow sideways just above 960 px and with long titles

Source: Issue #633
Tier: standard — the stylesheet change alters how three detail pages and every page header are laid out (behavior), and touches no security control.
Security areas touched: none

## Problem / root cause

Three stylesheet defects in `src/DockerUpdateGuard/wwwroot/app.css`:

1. `.dug-detail` (from `@media (min-width: 960px)`, line 1076) sets `grid-template-columns: minmax(560px, 1fr) 320px`
   with a 24 px gap, so the grid needs 904 px, while the page container keeps 32 px side padding down to 960 px
   (lines 287–292, 1315–1320): just above 960 px the grid is wider than the content box and runs into the right padding.
2. `.dug-page-header__title` (line 689), `.dug-page-header__breadcrumb` (664) and `.dug-page-header__description`
   (698) have no `overflow-wrap`; a name or reference without a break opportunity (`stack_service.1.<id>`,
   `ghcr.io/…:tag`) widens the page at narrow widths. The issue names only the title; the probe (fact 6, 7) shows the
   breadcrumb and the description overflow on their own.
3. `.dug-usage` (line 1154, the issue's `.dug-usage-cells`) uses `repeat(auto-fit, minmax(220px, 1fr))`; only
   `:first-child` loses the left hairline, so a 2 + 1 grid leaves *Network* with a stray hairline and indent, and no
   line parts the rows.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The two-column grid starts at `min-width: 960px` (the issue says 960.02 px) and needs 904 px | `app.css:1076-1080`; the issue's 960.02 px is corrected here | confirmed |
| 2 | Page padding is 32 px and drops to 16 px only at `max-width: 960px`; MudBlazor sets `* { box-sizing: border-box }` | `app.css:287-292`, `1315-1320`; `MudBlazor.min.css` 9.14.0 | confirmed |
| 3 | Issue: "the page scrolls sideways" from the grid alone | Probe (below): at 961 px the *Details* column ends at 936 px, `scrollWidth` 961 = viewport; with a 17 px classic scrollbar 32 + 904 = 936 < 944 client px. The grid eats up to 24 px of the right padding (right gutter 8–25 px instead of 32) but makes no scrollbar. Still a defect: uneven gutter, main column wider than its room, `detail-pages.md:29-30` untrue | refuted |
| 4 | A 50-character name in the title widens the page | Probe: `scrollWidth` 798 at 320 and 390 px, 802 at 768 px | confirmed |
| 5 | The header is shared by every page (#459) | `Components/Common/PageHeader.razor:9` | confirmed |
| 6 | With only the title fixed, the breadcrumb `Runtime Containers / {name}` still overflows at 320 px | Probe: `scrollWidth` 373 at 320 px (related defect) | confirmed |
| 7 | A long image reference or endpoint in the description line overflows at 320 and 390 px | Probe with `ghcr.io/examplecorporation/platformservices/inventoryreconciler:20261205build4711 · …`: `scrollWidth` 574 (related defect) | confirmed |
| 8 | Between 960 and about 1110 px *Network* drops to a second row with its left hairline | `app.css:1154-1176`; probe at 961–1024 px: third cell at the left edge with `border-left` 1 px | confirmed |
| 9 | The usage cells are one component used by Runtime Container detail, Docker Instance detail and the single-instance panel of Docker Instances (the issue names two) | `RuntimeContainerDetail.razor:213`, `DockerInstanceDetail.razor:15`, `DockerInstances.razor:31` | confirmed |
| 10 | Below 960 px the cells stack without hairlines | `app.css:1190-1201` | confirmed |
| 11 | A main column narrower than 560 px does not push a table past the page: MudBlazor tables scroll inside their container | `.mud-table-container{overflow-x:auto}` in `MudBlazor.min.css` 9.14.0 | confirmed |
| 12 | The planned rules (fact-checked layout of *Approach*) render as intended: no `scrollWidth` above the viewport at 320, 390, 768, 959, 960, 961, 965, 1024, 1109, 1111, 1280, 1600 px; cells stacked with top hairlines up to 1109 px beside *Details*, one row with left hairlines from 1111 px; without *Details* stacked at 959 px and one row from 960 px | Probe: a scratch copy of `app.css` with the *Approach* rules, `MudBlazor.min.css` and the detail markup, measured in Chrome for Testing 158 through the DevTools protocol (`/tmp/claude-0/s/097442084136/scratchpad/probe`); Chrome only, see 13 | confirmed |
| 13 | Firefox and Safari apply a `@container` rule nested in `@media` the same way | to verify: open the Runtime Container detail in Firefox and Safari at 1280 px (with #606, Product Manager; AC6 ran in Chromium only, amendment); a browser without container queries shows the cells stacked, the safe default | unverified |
| 14 | `StylesheetReader` does not descend into `@container` and keeps only the innermost prelude as a rule's context | `src/Tests/DockerUpdateGuard.Tests/Helper/StylesheetReader.cs:337-389` | confirmed |

## Acceptance criteria

- AC1: From 960 px `.dug-detail` is the grid `minmax(0, 1fr) 320px` with a 24 px gap, so the main column takes the
  width beside the 320 px *Details* column and has no minimum; below 960 px the page stays one column.
- AC2: The page header breaks a long word anywhere instead of widening the page: `.dug-page-header__breadcrumb`,
  `.dug-page-header__title` and `.dug-page-header__description` declare `overflow-wrap: anywhere`, and the title
  `min-width: 0`.
- AC3: Stacked usage cells (the default, and always below 960 px): `.dug-usage` is `display: flex` with
  `flex-wrap: wrap` and declares no `grid-template-columns`; each cell takes the full row (`flex: 1 1 100%`), has
  `padding: 16px 0` and `border-top: 1px solid var(--dug-border-inner)` and no left border; the first cell has
  `padding-top: 0` and `border-top: 0`, the last `padding-bottom: 0`.
- AC4: One-row usage cells: `.dug-usage` is the inline-size container `dug-usage`; only inside
  `@media (min-width: 960px)` and `@container dug-usage (min-width: 660px)` each cell has `flex-basis: 0`,
  `padding: 0 20px`, `border-top: 0` and `border-left: 1px solid var(--dug-border-inner)`; the first has
  `padding-left: 0` and `border-left: 0`, the last `padding-right: 0`. No other rule sets the cells' column count.
- AC5: `docs/areas/detail-pages.md`, `docs/areas/web-ui.md` and `docs/areas/list-pages.md` describe the layout as built.
- AC6: No horizontal scrollbar and the usage cells in one row or stacked, never 2 + 1: the Runtime Container detail
  layout with a 50-character container name at 320, 390, 768, 965, 1024 and 1280 px, in Chromium.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `AppStylesheetDetailLayoutPlacesDetailsRightFrom960Pixels` (adapted: expects `minmax(0, 1fr) 320px`, adds `[TestCategory("AC1")]` beside `AC9`) | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetRuntimeContainerDetailTests.cs` |
| AC2 | `AppStylesheetPageHeaderBreaksLongWordsAnywhere` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs` |
| AC3 | `AppStylesheetUsageCellsStackWithHairlinesBetweenRows` (replaces `AppStylesheetUsageCellsStackBelow960Pixels`) | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetRuntimeContainerDetailTests.cs` |
| AC4 | `AppStylesheetUsageCellsFormOneRowWhenThreeFitInWideLayout`; helper: `StylesheetReaderGetRulesReadsNestedContainerRules` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetRuntimeContainerDetailTests.cs`, `src/Tests/DockerUpdateGuard.Tests/StylesheetReaderTests.cs` |
| AC5 | check: Reviewer, step 8, reads the three area documents against `app.css` | — |
| AC6 | manual: Product Manager (substitute approved by the user, step 7): headless Chromium on a static page with the real `app.css` and the Runtime Container detail markup, a 50-character name, `scrollWidth == clientWidth` at each width; the result and its scope recorded in the PR | — |

## Approach

All rules in `app.css`, in place of the ones they change; no markup changes.

- **Grid.** In `@media (min-width: 960px)`, `.dug-detail` `grid-template-columns: minmax(0, 1fr) 320px`. Everything
  else of the detail layout stays.
- **Header.** `overflow-wrap: anywhere` on `.dug-page-header__breadcrumb`, `.dug-page-header__title` and
  `.dug-page-header__description`; `min-width: 0` on the title. Each in the element's existing rule.
- **Usage cells.** The old `.dug-usage` grid, the `.dug-usage__cell` border/padding rules and the
  `@media (max-width: 959.98px)` usage block (lines 1190–1201) are replaced by:
  - `.dug-usage`: `display: flex; flex-wrap: wrap; container-type: inline-size; container-name: dug-usage;`
  - `.dug-usage__cell`: keeps `display: flex; flex-direction: column; gap: 4px; min-width: 0;`, adds
    `flex: 1 1 100%; padding: 16px 0; border-top: 1px solid var(--dug-border-inner);`; `:first-child`
    `padding-top: 0; border-top: 0;`; `:last-child` `padding-bottom: 0;`
  - `@media (min-width: 960px) { @container dug-usage (min-width: 660px) { … } }` holding the row state of AC4.
  660 px is the width the old grid needed for three 220 px columns. Layout: stacked cells are parted by a horizontal
  hairline with 16 px above and below it, one-row cells by a vertical hairline with 20 px on either side, as today.
  Result on the pages: Runtime Container detail stacked up to about 1110 px, one row above; both Docker Instance pages
  stacked below 960 px and one row from 960 px, as today.
- **Test helper.** `StylesheetReader` (Tester) descends into `@container` as it does into `@media`, and a rule inside
  nested at-rules gets as its context the preludes joined by one space, outermost first
  (`@media (min-width: 960px) @container dug-usage (min-width: 660px)`); a rule under one at-rule keeps its context
  unchanged. `app.css` has no nested at-rule today, so no existing test sees a different context.
- **Order.** Tests first (step 5) fail on the current stylesheet; then the Dev edits `app.css`, runs the *Image build
  check* (`app.css` is a static web asset, `.squad/stack.md`), and writes the documentation updates against it.

Early draft PR: no

## Options considered

- Grid: `minmax(min(560px, 100%), 1fr) 320px` (issue) — `100%` is the grid's width, at least 896 px here, so the
  minimum stays 560 px and nothing changes; lost.
- Grid: move the two-column breakpoint to about 1000 px (issue) — keeps a 560 px minimum that still fails under wider
  scrollbars or a larger padding, and adds a fourth layout band between 960 and 1000 px; lost.
- Usage cells: keep `auto-fit`, fix the borders; window breakpoints per page (the issue's "explicit breakpoints"); a
  container query without the 960 px condition — weighed in
  [0089](../../docs/decisions/0089-the-usage-cells-stand-in-one-row-only-when-the-wide-layout-gives-them-room-for-all-three.md),
  lost there.
- Header: `overflow-wrap` on `.dug-page-header` once, inherited — also reaches the chips and actions; three explicit
  rules state what wraps; lost.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `wwwroot/app.css` | grid, header and usage cell rules (*Approach*) |
| DockerUpdateGuard.Tests | `AppStylesheetRuntimeContainerDetailTests`, `AppStylesheetSharedComponentsTests`, `StylesheetReaderTests`, `Helper/StylesheetReader` | tests and helper (*Test files*) |

## Signatures (for the Dev's skeleton)

None: no API changes, no skeleton (step 4 does not run). `StylesheetReader.GetRules` keeps its signature; its
behavior changes as *Approach* says.

## Test files

- `src/Tests/DockerUpdateGuard.Tests/AppStylesheetRuntimeContainerDetailTests.cs` — AC1 adapted, AC3 replaces
  `AppStylesheetUsageCellsStackBelow960Pixels` (its `auto-fit` assertion is the defect), AC4 new; owner Tester.
- `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs` — AC2 new; owner Tester.
- `src/Tests/DockerUpdateGuard.Tests/StylesheetReaderTests.cs` — the nested `@container` case; owner Tester.
- `src/Tests/DockerUpdateGuard.Tests/Helper/StylesheetReader.cs` — `IsGroupingAtRule` takes `@container`,
  `CollectRules` joins nested contexts; owner Tester, step 5.

Existing test code that calls a changed signature: none. Tests kept unchanged: the render tests of
`ResourceUsageCells`, the detail pages and Docker Instances select `.dug-usage > *` / `.dug-usage__cell`, which keep
their markup; `AppStylesheetPageHeaderUsesDisplayFontAndMeasure` asserts properties AC2 does not change.

Files of the change no unit test can cover: none (the stylesheet is checked by the stylesheet tests and AC6).

## Areas

- `docs/areas/detail-pages.md (+40 words)`: *Layout* — the main column takes the width beside *Details*
  without a minimum (replacing "at least 560 px wide" and making the shrink sentence true); the usage cells sentence
  rewritten: one row with vertical hairlines from 960 px when the three cells have 660 px together, otherwise
  stacked with horizontal hairlines (on the Runtime Container detail up to about 1110 px); link to decision 0089
  under *Related decisions*.
- `docs/areas/web-ui.md (+20 words)`: in the shared-layout entry, the page header's breadcrumb, title and
  description break a long word anywhere rather than widen the page; about 4930 words, below `AREA_MAX_WORDS` (5000).
- `docs/areas/list-pages.md (+8 words)`: the single-instance panel's cells "laid out as on the detail pages"
  with a link to `detail-pages.md#layout`.

## Documentation updates

The three area documents above, owner Dev, after the stylesheet is green. Sweep: `docs/ARCHITECTURE.md` (line 443
names the shared cells, no layout), `README.md`, the other area documents (960 px statements of list pages and web
UI are about tables and padding, unchanged) — no further hits. No changelog file exists; the PR checklist asks only
for the area documents. The PR refers to #606 without closing it and states what AC6 covered; #606 stays open for
its own points on a running app.

## Architecture check

No guarantee of `docs/ARCHITECTURE.md` or `.squad/project.md` is touched: no component, route or data flow changes.

## Security considerations

- [x] Every byte or length limit on parsed input says whether it applies before or after decoding — no limits.
- [x] Every exception that can reach a user-visible failure reason or message is listed — none.

## Decision records

- `docs/decisions/0089-the-usage-cells-stand-in-one-row-only-when-the-wide-layout-gives-them-room-for-all-three.md`
  (Proposed, indexed)

## Out of scope / follow-ups

- Other long values outside the page header (panel meta, table cells) are covered by their own rules (#632, decision
  0088); AC6 would show a remaining overflow, which then becomes a finding.
- Not checked by AC6 (amendment): My Image and Docker Instance detail, a running app with data, Firefox and Safari
  (fact 13), a classic scrollbar, and #606's points (*Details* right after the header below 960 px, the skeleton while
  loading) — these stay with #606, which remains open.

## Challenge notes

Mode `plan`, issue #633. I checked the plan's claims against the code and found nothing wrong with its substance. There is one minor objection.

What I checked and found to hold:
- **Grid (`app.css:1076-1080`, padding at `287-292` and `1315-1320`):** `minmax(0, 1fr) 320px` is the right fix. The plan's argument against `minmax(min(560px, 100%), 1fr)` is correct: here `100%` resolves to at least 896 px. I accept the refutation of the issue's "page scrolls sideways" (fact 3): the grid runs into the 32 px right padding but not past it. Part 1 is still a defect (uneven gutter, and `detail-pages.md:29-30` says something untrue), so it is not `NO CHANGE`. `.dug-detail` is used only by `RuntimeContainerDetail.razor:43` and `DetailPageSkeleton.razor`, so the scope is right.
- **Header (`PageHeader.razor`):** `.dug-page-header__text` already has `min-width: 0` (`app.css:681-684`). The h1 is a flex item of the wrapping `.dug-page-header__title-row`, so `min-width: 0` plus `overflow-wrap: anywhere` on the title is enough. Adding the breadcrumb and the description is justified, because the plan's probe found both still overflow with only the title fixed.
- **660 px threshold:** the three cells together get the main column width minus the panel's 20 px padding and 1 px border on each side (`.dug-panel__body` at `app.css:764-766`). The issue says three cells need about 702 px of main column: 702 − 42 = 660, which matches the three 220 px columns of the old grid (`app.css:1154-1158`). The figure of about 1110 px holds.
- **Cascade order:** the row rules inside `@container` have the same specificity as the stacked `.dug-usage__cell` rule and come later in the file, so they win. The stacked rules on `:first-child` and `:last-child` set only zeros that the row state also wants, so they cannot conflict.
- **`container-type: inline-size` side effects:** it applies layout containment. That would matter only for positioned descendants, and `ResourceHistoryChart.razor` has none (inline SVG and spans only). All three hosts (`DockerInstances.razor:31`, `DockerInstanceDetail.razor:15`, `RuntimeContainerDetail.razor:213`) put `.dug-usage` in a stretched block or flex-column parent, so its width is definite and the container does not collapse.
- **Reader change (`StylesheetReader.cs:337-389`):** the only existing contexts are single `@media` blocks. `StylesheetReader.GetDeclarations` (line 200) reads only top-level rules. None of the tests that list every rule (`AppStylesheetTests.cs:543`, `562`) filter by context, so joining the nested preludes changes no existing result.
- **`docs/areas/web-ui.md`:** it has 4892 words now, so adding about 20 stays under the 5000-word limit.
- **Decision record 0089:** the options and the consequences agree with the plan's *Approach*. The stacked hairlines below 960 px change the look #456 approved, but the issue's *Expected* asks for exactly that, and no accepted record says otherwise (0086 does not cover layout).

Objections:

1. `minor`: the wide-context prefix also matches the new nested context. `AppStylesheetRuntimeContainerDetailTests.cs:21` defines `WideContextStart = "@media (min-width: 960"` and filters with `StartsWith`, as at lines 43-45. That prefix also matches the joined context `@media (min-width: 960px) @container dug-usage (min-width: 660px)`, so a filter on it would merge the one-row declarations of `.dug-usage__cell` with wide-layout rules. Instruction for the Tester: in `AppStylesheetUsageCellsFormOneRowWhenThreeFitInWideLayout`, select the row rules by the exact joined context, not by `WideContextStart`. Assert the "no other rule sets the cells' column count" part of AC4 over all contexts. In AC3, read the stacked state from the top-level rules only (`context.Length == 0`). Why minor: the plan is right, and the risk is only that a carelessly written test passes on a wrong stylesheet.

Files read: `/home/user/DockerUpdateGuard/specs/issue-633/plan.md`, `/home/user/DockerUpdateGuard/docs/decisions/0089-the-usage-cells-stand-in-one-row-only-when-the-wide-layout-gives-them-room-for-all-three.md`, `/home/user/DockerUpdateGuard/src/DockerUpdateGuard/wwwroot/app.css`, `/home/user/DockerUpdateGuard/src/Tests/DockerUpdateGuard.Tests/Helper/StylesheetReader.cs`, `/home/user/DockerUpdateGuard/src/Tests/DockerUpdateGuard.Tests/AppStylesheetRuntimeContainerDetailTests.cs`.

## Amendments

| Criterion | Change | Reason | Step | Decided by |
| --------- | ------ | ------ | ---- | ---------- |
| AC6 | narrowed to the Runtime Container detail layout in Chromium at the six widths; My Image detail, Docker Instance detail and #606's points dropped from it | the user-approved substitute check (static page, headless Chromium) covered only that; the dropped points stay with #606, which the PR no longer closes | 8 | Lead |
