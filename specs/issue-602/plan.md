# Plan: Start-align the labels of stacked card cells; the card breakpoint is already shared

Source: Issue #602
Tier: standard — the change alters how every multi-line card cell is laid out (a visible behavior fix in `app.css`), no security control.
Security areas touched: none

## Problem / root cause

The breakpoint half of the issue is already fixed on `main` (facts 1–4): every table uses `Breakpoint.Sm`, and #625
moved the app's card blocks to `@media (max-width: 960px)`, so table, cards and frame switch at the same width, and
`web-ui.md` *Shared display* says "Up to 960 px". What remains is the label alignment.

The label alignment is a cascade defect. In the card block (`src/DockerUpdateGuard/wwwroot/app.css:1325`) the
generic cell rule `.section-table .mud-table-body .mud-table-cell` (lines 1339–1348, specificity 0,3,0) sets
`align-items: center`. The stacked-cell rules that should override it,
`.runtime-containers-table .runtime-containers-table__{container,update,vulnerabilities}` (lines 1363–1369) and
`.dug-list-table .dug-list-table__stacked` (lines 1375–1379), have specificity 0,2,0. They win for `flex-direction`
and `gap`, which the generic rule does not set, but lose `align-items: flex-start`. So every stacked cell is a column
with its items centered: the `::before` label sits centered above the lines, while a single-line cell (row direction,
`justify-content: space-between`) has the label at the start. MudBlazor's own `.mud-sm-table .mud-table-cell`
(0,2,0, `align-items: center`) would also tie with the stacked rules. The existing tests check the declarations of
the stacked rules, not whether they win, so they pass with the defect.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | "The other list pages still use `Breakpoint.Md`" | `grep Breakpoint\.` in `src/`: all 16 `MudTable`s use `Breakpoint.Sm` (pages and the shared tables of `Components/Common`); no `Breakpoint.Md` remains (fixed by #612, #615, #624) | refuted |
| 2 | "The app's card frame applies only below 960 px (`max-width: 959.98px`)" | `app.css:900`, `:1325` are `@media (max-width: 960px)`; table-layout rules start at `min-width: 960.02px` (`:958`, `:1273`, `:1291`, `:1774`); commit c7b3f6e (#625, closes #623) fixed it | refuted |
| 3 | MudBlazor 9.14.0 switches `mud-sm-table` to cards at `max-width: 960px` | `MudBlazor.min.css` of the 9.14.0 package: `@media(max-width: 960px){… .mud-sm-table .mud-table-cell{display:flex;justify-content:space-between;align-items:center;…}` | confirmed |
| 4 | `web-ui.md` *Shared display* states the card switch | `docs/areas/web-ui.md:66–68`: "Up to 960 px each row is a bordered card" — matches facts 2 and 3; it says nothing about label alignment | confirmed |
| 5 | Stacked cells center their label and lines | Specificity as in *Problem*; probe: headless Chrome at 800 px on `MudBlazor.min.css` + `app.css` with `mud-sm-table section-table` markup computes `flex-direction: column; align-items: center` for `td.runtime-containers-table__container` and `td.dug-list-table__stacked` | confirmed |
| 6 | Selectors `… .mud-table-body .mud-table-cell.<stacked class>` (0,4,0) fix it without touching the table layout | Same probe with the selectors of *Approach*: `align-items` start at 800 px, single-line cell unchanged (`row`, `center`), all cells `row`/`normal` at 1000 px | confirmed |
| 7 | MudBlazor renders `MudTd` as `td.mud-table-cell` plus its `Class`, inside `tbody.mud-table-body` | `RuntimeContainersRenderTests` finds `td.runtime-containers-table__container`; precedent selector `.vulnerabilities-table .mud-table-body .mud-table-cell.vulnerabilities-table__detail-content` (`app.css:910`) | confirmed |
| 8 | Intended alignment is the start edge | Existing tests assert `align-items: flex-start` ("must start its lines at the label's edge", `AppStylesheetRuntimeContainersTests`; "align its lines to the left", `AppStylesheetListPagesTests`) | confirmed |

## Acceptance criteria

- AC1: Up to 960 px, the Container, Update and Vulnerabilities cells of the Runtime Containers cards stack their label
  and lines at the card's start edge: the card-context rule that sets `flex-direction: column` and
  `align-items: flex-start` for each of them has a higher specificity than every card-context rule of `app.css` that
  sets `align-items` on a selector ending in `.mud-table-cell`, and than MudBlazor's `.mud-sm-table .mud-table-cell`.
- AC2: The same holds for every list-page cell with the class `dug-list-table__stacked` (My Images, Observed Images,
  Base Images, Docker Instances).
- AC3: A single-line card cell keeps its label at the start and its value at the end: the generic card cell rule
  `.section-table .mud-table-body .mud-table-cell` sets `display: flex` and `justify-content: space-between` and no
  `flex-direction: column` (regression guard; passes before the fix).
- AC4: `docs/areas/list-pages.md` *Layout* and `docs/areas/web-ui.md` *Shared display* state the start alignment of
  card labels (check: Reviewer reads them against *Documentation updates*).

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `AppStylesheetRuntimeContainersStackedCellRulesOutrankCardCellRules` (DataRow `container`, `update`, `vulnerabilities`); existing `AppStylesheetRuntimeContainersCardCellsStackTheirLines` unchanged | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetRuntimeContainersTests.cs` |
| AC2 | `AppStylesheetListPagesStackedCellRuleOutranksCardCellRules`; existing `AppStylesheetListPagesStackedCellsStackLinesAndRescanIsFullWidth` adapted to the new selector | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetListPagesTests.cs` |
| AC3 | `AppStylesheetRowCardSingleLineCellsPutLabelAtStartAndValueAtEnd` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs` |
| AC4 | check: Reviewer, step 8 | — |

The AC1 and AC2 tests fail on the unfixed head (0,2,0 is not above 0,3,0). Each compares the stacked entry's
specificity with every card-context entry (`@media (max-width: 960px)`) ending in `.mud-table-cell` whose body sets
`align-items`, and with the constant `.mud-sm-table .mud-table-cell` (MudBlazor 9.14.0's rule, named in the
constant's summary).

## Approach

1. `app.css`, card block at line 1325: rewrite the two stacked-cell selectors in place, declarations unchanged:
   ```
   .runtime-containers-table .mud-table-body .mud-table-cell.runtime-containers-table__container,
   .runtime-containers-table .mud-table-body .mud-table-cell.runtime-containers-table__update,
   .runtime-containers-table .mud-table-body .mud-table-cell.runtime-containers-table__vulnerabilities
   ```
   and `.dug-list-table .mud-table-body .mud-table-cell.dug-list-table__stacked` (both 0,4,0, the pattern of
   `app.css:910`). The rescan-control rules (`… .vulnerability-rescan-control`, width only) and the top-level rules
   of the same classes (lines 952, 965) stay as they are. No `!important`.
2. Layout decision for the cards: every label stands at the card's start edge — beside a one-line value, which is
   pushed to the end, and above the lines of a multi-line cell, which start at the same edge. No markup change.
3. Tests: a specificity helper in `StylesheetReader` (*Signatures*), used by the AC1 and AC2 tests.

Early draft PR: no

## Options considered

- Raise the stacked selectors to 0,4,0 (chosen): the fix is local to the two rules, independent of rule order and of
  MudBlazor's sheet, and follows the existing `vulnerabilities-table__detail-content` pattern.
- Center the labels of single-line cells too (the issue leaves alignment open): lost — the stacked lines would still
  start at different points than the label of the next row, values like image references wrap unevenly when centered,
  and the existing tests and both area documents already intend the start edge.
- Keep stacked cells centered and document it: lost for the same reason; the observed look is an accident of the
  cascade, not a design.
- `align-items: flex-start !important`: lost — overrides any later deliberate rule and is not used in the card block.
- Move the stacked rules after the generic rule at equal specificity (0,3,0): lost — depends on source order and still
  ties with MudBlazor at 0,2,0 only by load order.
- Move the breakpoint (issue's two options: pages to `Breakpoint.Sm`, or the card frame to MudBlazor's query): no
  longer an alternative — both ends already meet at 960 px (facts 1–2).

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `wwwroot/app.css` | four selectors in the card block |
| DockerUpdateGuard.Tests | `Helper/StylesheetReader.cs` | new specificity helper |
| DockerUpdateGuard.Tests | `AppStylesheetRuntimeContainersTests`, `AppStylesheetListPagesTests`, `AppStylesheetSharedComponentsTests` | new tests, one adapted lookup |

## Signatures (for the Dev's skeleton)

No production API changes; no skeleton. Test helper (Tester, step 5), in `StylesheetReader`, region *Methods*:

`internal static (int Ids, int Classes, int Types) GetSpecificity(string selector)` — one complex selector (no
comma); counts `#id`, classes/attribute selectors/pseudo-classes (`:x`, not `::x`), and type selectors/pseudo-elements;
the tests compare two results with `ValueTuple`'s `CompareTo` (ids, then classes, then types); no further shared
member.

## Test files

`src/Tests/DockerUpdateGuard.Tests/AppStylesheetRuntimeContainersTests.cs`,
`src/Tests/DockerUpdateGuard.Tests/AppStylesheetListPagesTests.cs`,
`src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs`,
`src/Tests/DockerUpdateGuard.Tests/Helper/StylesheetReader.cs` and
`src/Tests/DockerUpdateGuard.Tests/StylesheetReaderTests.cs` (new test `StylesheetReaderGetSpecificityCountsSelectorParts`
with DataRows, criterion AC1: `.a .b .c.d` → (0,4,0), `#x .a::before` → (1,1,1), `td.a:hover` → (0,2,1)).

Existing test code affected: `AppStylesheetListPagesStackedCellsStackLinesAndRescanIsFullWidth` looks the stacked rule
up with `EndsWith(".dug-list-table .dug-list-table__stacked")`; the Tester changes it to the new selector end
`.mud-table-cell.dug-list-table__stacked` (the rescan lookup stays). `AppStylesheetRuntimeContainersCardCellsStackTheirLines`
matches on `runtime-containers-table__{column}` and stays unchanged.

Files no unit test can cover: none (`app.css` carries no coverage; its rules are covered by the stylesheet tests).

## Areas

- `docs/areas/list-pages.md` (+25 words): *Layout*, first bullet.
- `docs/areas/web-ui.md` (+20 words): *Shared display*, the tables bullet.

## Documentation updates

Dev, once the tests are green:

- `docs/areas/list-pages.md` *Layout*, first bullet: after "a card with a label before each value" say the label
  stands at the card's start edge and a one-line value at its end; multi-line cells (add "on Runtime Containers the
  container and update cells" to the list) stack their lines under the label, starting at the same edge.
- `docs/areas/web-ui.md` *Shared display*, the bullet "Tables use …": add that every table switches to cards at the
  same width (MudBlazor's small breakpoint), and that a card's labels stand at its start edge, the lines of a
  multi-line cell below the label.
- `CHANGELOG`/release notes: none in the repository; the PR carries its release-notes label (PR template).

Sweep: `docs/ARCHITECTURE.md` and the other area documents name no card label alignment; `detail-pages.md:31`
(cards up to 960 px) holds no stacked cell and stays.

## Architecture check

No guarantee of `.squad/project.md` or `docs/ARCHITECTURE.md` is touched: stylesheet only, no component, route or data
change.

## Security considerations

- [x] No limits.
- [x] No exception reaches a user-visible message.

## Decision records

- none: the fix restores the start alignment the stylesheet and its tests already intended (#603); no new trade-off.

## Out of scope / follow-ups

- The card breakpoint itself (issue's first part): already shared at 960 px on `main` (facts 1–2); the PR body says so.
- Other `@media (max-width: 959.98px)` blocks (panel header, Vulnerabilities filters, usage grid, dashboard columns,
  register form) style no table and keep their breakpoint, as #625 decided.
