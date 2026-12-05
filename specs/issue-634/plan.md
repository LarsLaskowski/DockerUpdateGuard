# Plan: Row cards and table frames: double borders, centered cells, narrow sparklines

Source: Issue #634
Tier: standard — the stylesheet changes what the user sees (card inset, table frame, sparkline width), with no security control and no C# production code.
Security areas touched: none

## Problem / root cause

All in `src/DockerUpdateGuard/wwwroot/app.css` (line numbers of `main` 93fa653):

1. **Flush panels, cards on the panel border.** `.dug-panel--flush .dug-panel__body { padding: 0; }` (776) and
   `.dug-panel--flush .section-table .mud-table-container { border: none; … }` (451) leave the table edge to edge; in
   `@media (max-width: 960px)` (1386) every `.section-table .mud-table-body .mud-table-row` is a card with a 1 px border
   and the large radius, so each card's left and right border lies against the panel's border.
2. **Framed table in a framed panel.** `.section-table .mud-table-container` (445) draws a border and radius; only
   flush panels remove it (451). The head cells draw `border-top` (459), and MudBlazor's `.mud-table-root` has
   `border-spacing: 0` without `border-collapse`, so the two top borders stack into 2 px.
3. **Centered stacked cells** — already fixed on `main` by #647 (42cc628): the stacked selectors are now
   `… .mud-table-body .mud-table-cell.<class>` (0,4,0) and outrank the generic card cell (0,3,0); #602 is closed.
4. **Sparkline svg capped in cards.** `.runtime-containers-table .runtime-containers-table__sparkline svg { max-width: 96px; }`
   (1031) has no card override; the card block resets only the wrapper (1446).

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | Item 1: in card mode the card's border touches the flush panel's border | `app.css` 451, 776, 1391-1398; Chrome probe below: panel x=0 with 1 px border, card x=1 with 1 px border | confirmed |
| 2 | Item 2: container border plus head-cell `border-top` give a 2 px top line | `app.css` 445-449, 457-460; MudBlazor 9.14.0 `.mud-table-root{width:100%;border-spacing:0}`; probe: container top y=227.2 with 1 px border, head cell at y=228.2 with `border-top` 1 px | confirmed |
| 3 | Item 3: stacked card cells are centered | fixed by #647: `app.css` 1424-1440; tests `AppStylesheetRuntimeContainersStackedCellRulesOutrankCardCellRules`, `AppStylesheetListPagesStackedCellRuleOutranksCardCellRules`; probe: stacked cell `flex-direction: column`, `align-items: flex-start` | refuted |
| 4 | Item 4: the svg stays 96 px in a card | `app.css` 1031-1036, 1446-1448; probe at 500 px: wrapper 367 px, svg 96 px | confirmed |
| 5 | #602 must be closed with this issue | `gh api …/issues/602`: already closed by PR #647 | refuted |
| 6 | Every `section-table` sits inside a `SectionPanel` (`dug-panel`) | `grep section-table` in `Components/`: list pages, `DockerInstanceDetail`, `RuntimeContainerDetail`, `ImageDetailView` and the four `Common/*Table.razor` used only inside `SectionPanel`; `SectionPanel.razor.cs:58` emits `dug-panel` | confirmed |
| 7 | The fix renders as intended | Chrome probe (scratch copy of `app.css` + MudBlazor 9.14.0 CSS + the three rules of *Approach*): at 500 px card x=13 inside panel x=0 (12 px probe; 20 px probe: x=21), svg 344 px = wrapper; non-flush container border 0, head cell one 1 px top border; at 1200 px flush table unchanged (padding 0) | confirmed |
| 8 | MudBlazor's card rule `.mud-sm-table .mud-table-row .mud-table-cell:last-child` adds no line inside cards | probe: last cell `border-bottom-width: 0px` | confirmed |
| 10 | Only the flush *Vulnerability findings* panels hold body children other than the table: the filter `MudStack` and the `.empty-state-panel` box (own border, `app.css` 321-327) of `VulnerabilityFindingsTable.razor` 1-29, at x=1 on the panel border at every width; the list pages' flush panels hold only their `MudTable`, Vulnerabilities also its `.dug-pager` (`Vulnerabilities.razor` 148) | read of the flush `SectionPanel`s; Chrome probe with the AC7 rules: filter row and empty state x=21 (panel x=0), empty state 20 px above the bottom border, cards x=21 at 500 px, `.dug-pager` x=1 and full width, table x=1 at 1200 px | confirmed |
| 9 | In a card the usage cells (CPU, Memory, Network) stay one flex row: label, value, sparkline wrapper | `app.css` 1400-1409, `RuntimeContainers.razor` 69-101; probe: wrapper starts after the value | confirmed |

## Acceptance criteria

- AC1: Up to and including 960 px, the cards of a table in a flush panel stand 20 px in from the panel's left and
  right border, as in a panel with body padding: a rule in `@media (max-width: 960px)` gives `.dug-panel--flush .section-table .mud-table-container`
  `padding: 0 20px`, and no rule of the stylesheet that sets padding on a `.mud-table-container` entry (MudBlazor's
  included) overrides it. The flush body keeps `padding: 0` and no rule outside that query gives the flush container
  horizontal padding, so above 960 px the table stays edge to edge.
- AC2: Inside any `.dug-panel` a table draws no frame of its own: the top-level rule
  `.dug-panel .section-table .mud-table-container` sets `border: none`, `border-radius: 0` and
  `background: transparent`, and overrides every rule that sets a border on a `.mud-table-container` entry (the generic
  `.section-table .mud-table-container`). The head keeps exactly its own top hairline (`border-top` of
  `.section-table .mud-table-head .mud-table-cell`).
- AC3: In a card, every label stands at the card's start edge: single-line cells put the label at the start and the
  value at the end, stacked cells start their lines at the label's edge (unchanged, held by #647's tests).
- AC4: In a card, the Runtime Containers sparkline svg is as wide as its wrapper: a rule in `@media (max-width: 960px)`
  sets `max-width: 100%` on `.runtime-containers-table .runtime-containers-table__sparkline svg` and overrides the
  top-level `max-width: 96px`, which stays for the table above 960 px.
- AC5: `docs/areas/web-ui.md`, *Shared display*, describes the frameless table in a panel, its one head hairline, the
  20 px inset of cards and of other content in flush panels and the label alignment; `docs/areas/list-pages.md`, *Layout*, the sparkline width.
- AC6: At 390 and 768 px, Runtime Containers, Scan History, a detail page with a table in a non-flush panel, and at
  390 px a detail page whose *Vulnerability findings* panel shows its filter row (and one with its empty state) show no
  double border, no doubled head line, start-aligned labels and card-wide sparklines; before and after screenshots
  are in the PR.
- AC7: At every width, a child of a flush panel's body other than its table (the filter row and the empty state of
  *Vulnerability findings*) stands 20 px in from the panel's left and right border, and the last such child 20 px above
  its bottom border: top-level rules `.dug-panel--flush .dug-panel__body > :not(.section-table):not(.dug-pager)` with
  `margin-inline: 20px` and `.dug-panel--flush .dug-panel__body > :last-child:not(.section-table):not(.dug-pager)` with
  `margin-bottom: 20px`; the table (with MudBlazor's pager inside it) and the Vulnerabilities page's `.dug-pager`, a direct body child, are
  not matched and keep their full-width edge and hairline.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `AppStylesheetFlushPanelCardsAreInsetFromPanelBorder` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs` |
| AC2 | `AppStylesheetPanelTableHasNoOwnFrame` (replaces `AppStylesheetFlushPanelTableHasNoOwnFrame`), `AppStylesheetPanelTableFrameRuleOverridesTableFrame` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs` |
| AC3 | `AppStylesheetRowCardSingleLineCellsPutLabelAtStartAndValueAtEnd` (exists) | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs` |
| AC3 | `AppStylesheetRuntimeContainersStackedCellRulesOutrankCardCellRules` (exists) | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetRuntimeContainersTests.cs` |
| AC3 | `AppStylesheetListPagesStackedCellRuleOutranksCardCellRules` (exists) | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetListPagesTests.cs` |
| AC4 | `AppStylesheetRuntimeContainersCardSparklineSpansItsWrapper`; adapted `AppStylesheetRuntimeContainersSparklinesAreThinFixedSizeLines` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetRuntimeContainersTests.cs` |
| AC5 | manual: the Reviewer, step 8, reads both bullets against `app.css` | — |
| AC7 | `AppStylesheetFlushPanelNonTableContentIsInset` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs` |
| AC6 | manual: the Product Manager (fallback: the orchestrator), step 7 manual test, on the build named in *Approach* | — |

Test cases:

- AC1: the card-context rule's padding expands (the class's `ExpandBox`) to top 0, right 20px, bottom 0, left 20px;
  every other rule in any context whose entry ends in `.mud-table-container` and sets `padding`, `padding-left`,
  `padding-right` or `padding-inline` loses to it (`StylesheetReader.Overrides`, *Test files*), MudBlazor's
  `.mud-table-container` (0,1,0) added as a fixed competitor the way #647's tests add `.mud-sm-table .mud-table-cell`;
  no rule outside `@media (max-width: 960px)` gives the flush container horizontal padding; the existing
  `AppStylesheetSectionPanelIsFlatBorderedSurface` keeps the flush body at `0`.
- AC2: the declarations of `.dug-panel .section-table .mud-table-container` (border `none`/`0`, radius `0`/`0px`,
  background `none`/`transparent`); that rule overrides each rule in any context whose entry ends in
  `.mud-table-container` and sets `border` or a `border-*` side; no top-level rule `.dug-panel--flush .section-table
  .mud-table-container` sets a border any more (one rule, not two).
- AC7: both top-level rules exist with exactly those selectors (the two `:not` keep the table and the pager out) and
  values (`margin-inline` `20px`, or `margin-left`/`margin-right` `20px`; `margin-bottom` `20px`), and neither sits in
  a media query; `GetSpecificity` counts each `:not` by its one argument, (0,4,0) and (0,5,0).
- AC4: the card rule for the svg sets `max-width: 100%` and overrides the top-level svg rule (equal specificity, later
  in file order); the same for the wrapper; the adapted test reads only the top-level rules and says "in the table"
  in its summary and messages, its assertions unchanged.

## Approach

Four edits in `app.css`, nothing else in production code:

1. Line 451: the selector `.dug-panel--flush .section-table .mud-table-container` becomes
   `.dug-panel .section-table .mud-table-container`, declarations unchanged (AC2). The generic frame rule (445)
   stays, for a table outside a panel.
2. In the `@media (max-width: 960px)` block at 1386, after the row rule: a new rule
   `.dug-panel--flush .section-table .mud-table-container { padding: 0 20px; }` (AC1); 20 px matches the body padding
   of other panels, the inset of AC7 and the first cell's 20 px above 960 px. No bottom padding: the last
   card's `margin-bottom: 0.75rem` (12 px) stays inside the container, which is a scroll container (probe: container
   212 px for a 200 px card). The pager of Vulnerabilities and the MudBlazor pager of the findings table are outside
   the container and keep their full-width hairline.
3. In the same block, the wrapper rule at 1446 becomes the selector list
   `.runtime-containers-table .runtime-containers-table__sparkline, .runtime-containers-table .runtime-containers-table__sparkline svg { max-width: 100%; }`
   (AC4): equal specificity to the top-level rules and later in the file.
4. After the `.dug-panel--flush .dug-panel__body` rule (776), the two top-level rules of AC7. They match the filter
   row (`MudStack`, whose `mb-2` sets only `margin-bottom: 8px !important`, so `margin-inline` is not contested) and
   the empty-state `MudPaper` of `VulnerabilityFindingsTable.razor`; only the *Vulnerability findings* panels have
   such children (fact 10). No markup changes.

Item 3 needs no code (fact 3). Layout of the usage cells in a card stays one row (fact 9): "card width" in the issue
means the room the wrapper has beside the value.

AC6 build: the Product Manager runs the branch head locally (`dotnet run --project src/DockerUpdateGuard -c Release`
against their PostgreSQL) or builds the image from `src/DockerUpdateGuard/Dockerfile`; the orchestrator first asks
whether they can. Fallback: the orchestrator runs `main` and the head in the session against the local PostgreSQL 16
with synthetic rows (no real host names or images) and takes the 390 and 768 px screenshots with Playwright
(`/opt/node22/lib/node_modules/playwright`, as `docs/ui-concept/screenshot-before.cjs` does). Before screenshots come
from `main` 93fa653.

*Image build check* (`.squad/stack.md`): `app.css` is a static web asset — the Dev runs it before the review.

Early draft PR: no

## Options considered

- **Inset through the flush body** (`.dug-panel--flush .dug-panel__body { padding: 0 12px 12px; }`, the issue's
  proposal): lost — it also insets the Vulnerabilities pager and its hairline and the findings table's MudBlazor
  pager; padding on the table container confines the inset to the cards.
- **No card border inside flush panels** (the issue's alternative): lost — cards would look different by panel type,
  borderless cards on the panel surface run together, and `web-ui.md` says each row is a bordered card.
- **Make the *Vulnerability findings* panels non-flush** (the Devil's Advocate's alternative for AC7): lost — the
  table would lose its edge-to-edge layout above 960 px that `detail-pages.md` documents ("the findings table flush in
  the panel") and its MudBlazor pager would be inset too.
- **Classes on the filter row and empty state in `VulnerabilityFindingsTable.razor`** for AC7: lost — a markup change
  with render tests for what one stylesheet rule covers for every flush panel, a future one included.
- **Remove the frame from the generic `.section-table .mud-table-container`**: equal today (fact 6); lost because a
  future table outside a panel would lose its only frame, while the scoped rule is one selector change.
- **Left-align the generic card cell** (issue item 3 alternative): lost — #647 fixed the stacked cells by specificity,
  and moving single-line values to the start contradicts the documented "value at its end".
- **Raise the svg rule's specificity** (`… .mud-table-body …`) instead of relying on file order: lost — the wrapper
  reset already relies on order; one selector list keeps both in one rule, and the test asserts the order.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `wwwroot/app.css` | three edits of *Approach* |
| DockerUpdateGuard.Tests | `Helper/StylesheetReader.cs`, `StylesheetReaderTests.cs`, `AppStylesheetSharedComponentsTests.cs`, `AppStylesheetRuntimeContainersTests.cs` | tests of *Tests per criterion* |

## Signatures (for the Dev's skeleton)

None: no production API changes; the stylesheet edits need no skeleton. The test helper is the Tester's (*Test files*).

## Test files

- `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs` — AC1, AC2 (new tests; the existing
  `AppStylesheetFlushPanelTableHasNoOwnFrame` is renamed and adapted, Tester).
- `src/Tests/DockerUpdateGuard.Tests/AppStylesheetRuntimeContainersTests.cs` — AC4 (new test; the existing sparkline
  test adapted, Tester).
- `src/Tests/DockerUpdateGuard.Tests/Helper/StylesheetReader.cs` and `StylesheetReaderTests.cs` — one shared helper
  for the cascade comparison the AC1, AC2 and AC4 tests need in two classes, written by the Tester with its own tests
  (higher specificity wins; equal specificity, later rule wins; equal and earlier loses):
  `internal static bool Overrides(string selector, int order, string otherSelector, int otherOrder)` — order is the
  rule's index in `GetRules`. The private `GetEntries` helpers of the two classes carry that index.

Existing test code that calls a changed signature: none.

Files of the change no unit test can cover: none (`app.css` is no coverage input).

## Areas

- `docs/areas/web-ui.md` (+55 words): *Shared display*, the tables bullet.
- `docs/areas/list-pages.md` (+25 words): *Layout*, the first bullet.

## Documentation updates

Dev, once the tests are green:

- `docs/areas/web-ui.md`, *Shared display*, tables bullet: a table inside a panel draws no frame of its own, one
  hairline above and below its head; in a flush panel, content other than the table (a filter row, an empty state)
  stands 20 px in from the panel's border at every width, and up to 960 px the cards do too. The label alignment sentence stays as it is (already says it).
- `docs/areas/list-pages.md`, *Layout*, first bullet: on Runtime Containers a resource sparkline is at most 96 px wide
  in the table and as wide as the room beside its value in a card.
- No `README.md`, `ARCHITECTURE.md` or changelog file change; the PR carries its release-notes label (`bug`).

## Architecture check

Stylesheet only; no guarantee of `.squad/project.md` or flow of `docs/ARCHITECTURE.md` is touched.

## Security considerations

- [x] no limits.
- [x] none: no exception path changes.

## Decision records

- none: no decision beyond the obvious fix.

## Out of scope / follow-ups

- Stacking the usage cells (label above value and a full-card-width sparkline) in cards: a layout change no criterion
  of #455 or #634 asks for; a new issue if wanted.

## Challenge

- **Major — other bordered content of flush panels sits on the panel border (filter row and empty state of
  *Vulnerability findings*):** accepted. New AC7 with two top-level rules and the test
  `AppStylesheetFlushPanelNonTableContentIsInset`; the card inset of AC1 is 20 px instead of 12 px so cards, filter
  row and empty state share one edge; facts 10, *Approach* step 4, options and documentation updated. Making the panel
  non-flush was weighed and lost (*Options considered*).
- **Minor — add a detail page with *Vulnerability findings* at 390 px to AC6:** accepted; AC6 names it, with the
  filter row and the empty state.
