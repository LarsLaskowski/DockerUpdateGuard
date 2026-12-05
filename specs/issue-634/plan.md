# Plan: Row cards and table frames: double borders, centered cells, narrow sparklines

Source: Issue #634
Tier: standard — the stylesheet changes what the user sees (card inset, table frame, sparkline width), with no security control and no C# production code.
Security areas touched: none

## Problem / root cause

All in `src/DockerUpdateGuard/wwwroot/app.css` (line numbers of `main` 93fa653), evidence in *Verified facts*:

1. **Cards on the panel border:** the flush body has `padding: 0` (776) and below 960 px each row is a bordered card.
2. **Framed table in a framed panel:** the container border (445) and the head cells' `border-top` (459) stack into
   2 px (`border-spacing: 0`, no `border-collapse`).
3. **Centered stacked cells:** already fixed on `main` by #647 (42cc628).
4. **Sparkline svg capped in cards:** the svg's `max-width: 96px` (1031) has no card override (1446 resets only the
   wrapper).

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
| 9 | In a card the usage cells (CPU, Memory, Network) are one flex row: label, value, sparkline wrapper; with the 20 px inset of AC1 the Network wrapper keeps ~23 px at 390 px (before: ~63 px) | `app.css` 1400-1409, `RuntimeContainers.razor` 69-101; probe: wrapper starts after the value; step 7 manual test and Reviewer probe at 390 px | confirmed |
| 11 | Letting the usage cells wrap with a 96 px minimum basis on the wrapper puts the Network sparkline on its own line at 390 px and leaves 768 px unchanged | Reviewer probe (step 8, round 1): Network wrapper 290 px on its own line, CPU 176, Memory 96 at 390 px; 768 px unchanged; `min-width` on the wrapper alone does not help (Network-only wrap; CPU and Memory re-measured in *Approach* step 5) | confirmed |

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
  top-level `max-width: 96px`, which stays for the table above 960 px. In the same query the wrapper is never narrower
  than 96 px: the CPU, Memory and Network card cells (`.runtime-containers-table .mud-table-body .mud-table-cell.runtime-containers-table__cpu`,
  `…__memory`, `…__network`) set `flex-wrap: wrap` and `.runtime-containers-table .runtime-containers-table__sparkline`
  sets `flex: 1 0 96px`, so a sparkline with less room beside its value takes its own line at the card's width.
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
| AC4 | `AppStylesheetRuntimeContainersCardSparklineSpansItsWrapper`, `AppStylesheetRuntimeContainersCardUsageCellsWrapNarrowSparkline`; adapted `AppStylesheetRuntimeContainersSparklinesAreThinFixedSizeLines` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetRuntimeContainersTests.cs` |
| AC5 | manual: the Reviewer, step 8, reads both bullets against `app.css` | — |
| AC7 | `AppStylesheetFlushPanelNonTableContentIsInset` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs` |
| AC6 | manual: the Product Manager (fallback: the orchestrator), step 7 manual test, on the build named in *Approach* | — |

Test cases:

- AC1, AC2, AC7: built in the tests named above (step 5, round 1).
- AC4: the card rule for the svg sets `max-width: 100%` and overrides the top-level svg rule (equal specificity, later
  in file order); the same for the wrapper; the adapted test reads only the top-level rules and says "in the table"
  in its summary and messages, its assertions unchanged. The new wrap test: inside `@media (max-width: 960px)` each of
  the three usage-cell selectors gets `flex-wrap: wrap` and the wrapper rule `flex: 1 0 96px` (or `flex-grow` 1,
  `flex-shrink` 0, `flex-basis` 96px); no top-level rule sets `flex-wrap` on a usage cell or `flex` on the wrapper.

## Approach

Five edits in `app.css`, nothing else in production code:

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
5. In the `@media (max-width: 960px)` block, after the rule of step 3: the selector list of the three usage cells of
   AC4 with `flex-wrap: wrap`, and `.runtime-containers-table .runtime-containers-table__sparkline { flex: 1 0 96px; }`
   (amendment of AC4, fact 11). The wrap is on all three cells, not only Network: with `flex-shrink: 0` a cell that
   could not wrap would overflow its card once its value leaves less than 96 px. While label, value and 96 px fit, the
   row stays one line and the wrapper grows into the room. The Dev re-measures at 390 and 768 px with the Reviewer's
   probe (wrapper and svg width per usage cell, no cell wider than its card) before handing back.

Item 3 needs no code (fact 3). A usage cell in a card stays one row while its sparkline gets at least 96 px beside the
value, otherwise the sparkline wraps to its own line (step 5).

AC6 build: as run in step 7 (the orchestrator, `main` 93fa653 against the head, synthetic data, Playwright at 390 and
768 px); after step 5 it reruns 390 px on Runtime Containers.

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
- **Narrow sparklines at 390 px (step 8):** a smaller card inset loses the shared 20 px edge of AC7 and still leaves
  Network narrow; accepting it in AC6 keeps a regression against `main`; wrapping only Network can overflow the other
  cells; so all three usage cells wrap (AC4, amended).
- **Raise the svg rule's specificity** (`… .mud-table-body …`) instead of relying on file order: lost — the wrapper
  reset already relies on order; one selector list keeps both in one rule, and the test asserts the order.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `wwwroot/app.css` | the edits of *Approach* |
| DockerUpdateGuard.Tests | `Helper/StylesheetReader.cs`, `StylesheetReaderTests.cs`, `AppStylesheetSharedComponentsTests.cs`, `AppStylesheetRuntimeContainersTests.cs` | tests of *Tests per criterion* |

## Signatures (for the Dev's skeleton)

None: no production API changes; the stylesheet edits need no skeleton. The test helper is the Tester's (*Test files*).

## Test files

- `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs` — AC1, AC2 (new tests; the existing
  `AppStylesheetFlushPanelTableHasNoOwnFrame` is renamed and adapted, Tester).
- `src/Tests/DockerUpdateGuard.Tests/AppStylesheetRuntimeContainersTests.cs` — AC4 (new tests, the wrap test included; the existing
  sparkline test adapted, Tester).
- `src/Tests/DockerUpdateGuard.Tests/Helper/StylesheetReader.cs` and `StylesheetReaderTests.cs` — the shared
  `StylesheetReader.Overrides` cascade helper (built, Tester).

Existing test code that calls a changed signature: none.

Files of the change no unit test can cover: none (`app.css` is no coverage input).

## Areas

- `docs/areas/web-ui.md` (+55 words): *Shared display*, the tables bullet.
- `docs/areas/list-pages.md` (+40 words): *Layout*, the first bullet.

## Documentation updates

Dev, once the tests are green:

- `docs/areas/web-ui.md`, *Shared display*, tables bullet: a table inside a panel draws no frame of its own, one
  hairline above and below its head; in a flush panel, content other than the table (a filter row, an empty state)
  stands 20 px in from the panel's border at every width, and up to 960 px the cards do too. The label alignment sentence stays as it is (already says it).
- `docs/areas/list-pages.md`, *Layout*, first bullet: on Runtime Containers a resource sparkline is at most 96 px wide
  in the table; in a card it fills the room beside its value, and where less than 96 px remain it takes its own line
  at the card's width.
- No `README.md`, `ARCHITECTURE.md` or changelog file change; the PR carries its release-notes label (`bug`).

## Architecture check

Stylesheet only; no guarantee of `.squad/project.md` or flow of `docs/ARCHITECTURE.md` is touched.

## Security considerations

- [x] no limits.
- [x] none: no exception path changes.

## Decision records

- none: no decision beyond the obvious fix.

## Out of scope / follow-ups

- Always stacking the usage cells (label above value, sparkline below) in cards: only a sparkline under 96 px wraps
  (AC4, amended); a new issue if a fixed stacked layout is wanted.

## Challenge

- **Major — other bordered content of flush panels sits on the panel border (filter row and empty state of
  *Vulnerability findings*):** accepted. New AC7 with two top-level rules and the test
  `AppStylesheetFlushPanelNonTableContentIsInset`; the card inset of AC1 is 20 px instead of 12 px so cards, filter
  row and empty state share one edge; facts 10, *Approach* step 4, options and documentation updated. Making the panel
  non-flush was weighed and lost (*Options considered*).
- **Minor — add a detail page with *Vulnerability findings* at 390 px to AC6:** accepted; AC6 names it, with the
  filter row and the empty state.

## Amendments

| Criterion | Change | Reason | Step | Decided by |
| --------- | ------ | ------ | ---- | ---------- |
| AC4 | added: usage cells wrap in cards, sparkline wrapper `flex: 1 0 96px` | the 20 px card inset of AC1 shrank the Network sparkline at 390 px to ~23 px (step 7 observation, step 8 blocking finding) | 8 | Lead |
