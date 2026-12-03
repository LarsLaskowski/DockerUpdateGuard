# Plan: Tables show neither head nor card at exactly 960 px

Source: Issue #623
Tier: standard — a visible behavior change (how every table renders at a viewport of exactly 960 px) in the shipped stylesheet, without any security control.
Security areas touched: none

## Problem / root cause

MudBlazor 9.14.0 switches a `Breakpoint.Sm` table (class `mud-sm-table`) to its small-device layout with
`@media(max-width: 960px)`: the head is hidden and every cell becomes a flex cell with its `data-label`. The app's
own card styling in `src/DockerUpdateGuard/wwwroot/app.css` sits in `@media (max-width: 959.98px)` (line 1325, the
shared `.section-table` cards with the Runtime Containers and list-table stacking; line 900, the Vulnerabilities
card adjustments), and the table-layout rules sit in `@media (min-width: 960px)` (line 958, fixed layout of
`.dug-list-table`; line 1273, the 20 px edge padding of `.section-table`; line 1762, the column widths of the five
list tables, in one block with the register form). At exactly 960 px MudBlazor's small layout is active while
neither the app's cards apply and the table-layout rules do: header-less cells without card styling, with the edge
padding and fixed column widths of the table. Only the Runtime Containers column widths (line 1291) already start
at `min-width: 960.02px`.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | MudBlazor 9.14.0 hides the head and turns cells into flex cells up to and including 960 px | `~/.nuget/packages/mudblazor/9.14.0/staticwebassets/MudBlazor.min.css`: `@media(max-width: 960px){.mud-sm-table .mud-table-root .mud-table-head .mud-table-row,…{display:none}` and `.mud-sm-table .mud-table-cell{display:flex;…}`, `:before{content:attr(data-label)…}`; version pinned in `Directory.Packages.props:19` | confirmed |
| 2 | Every table of the app is `Breakpoint.Sm` with class `section-table` | grep `Breakpoint=` in `Components/`: 14 `MudTable`s, all `Breakpoint.Sm`, all `section-table` (Vulnerabilities through its `Class` attribute) | confirmed |
| 3 | The app's card rules of tables are in `@media (max-width: 959.98px)` | `app.css:900-914` (Vulnerabilities), `1325-1388` (shared cards) | confirmed |
| 4 | The table-layout rules start at `min-width: 960px` | `app.css:958-963`, `1273-1289`, `1762-1916` (register form lines 1763-1771, column widths of My Images, Observed Images, Base Images, Docker Instances, Scan History after it) | confirmed |
| 5 | Runtime Containers' widths already start at 960.02 px | `app.css:1291` `@media (min-width: 960.02px)` | confirmed |
| 6 | Every other 959.98 / 960 px block names no table class and is not driven by MudBlazor: panel title group (730), Vulnerabilities filters (869), detail grid (1055), usage cells (1169), page padding (1266, already `max-width: 960px`), dashboard columns (1630), register form stack (1918) | read of each block | confirmed |
| 7 | No other stylesheet holds a 959.98 / 960 breakpoint | grep `959\|960` over `src/**/*.css`, `*.razor`: only `app.css` | confirmed |
| 8 | Stylesheet tests pin the old contexts | `AppStylesheetTests.cs:39`, `AppStylesheetSharedComponentsTests.cs:33,38,305`, `AppStylesheetRuntimeContainersTests.cs:26`, `AppStylesheetListPagesTests.cs:28` (cards line 222 and register form line 98 share it), `AppStylesheetVulnerabilitiesTests.cs:21` (table rules and filters at line 80 share it) | confirmed |

## Acceptance criteria

- AC1: No rule of `app.css` whose selector names a table class (a class token containing `-table`:
  `section-table`, `dug-list-table`, the page tables and their `__` elements) stands in `@media (max-width:
  959.98px)`; the card rules of the tables — the `.section-table` row card, cell, label and hidden head, the Runtime
  Containers and `.dug-list-table__stacked` stacking, the Vulnerabilities spacer, value and detail-content rules —
  stand in `@media (max-width: 960px)`, the query MudBlazor uses.
- AC2: No rule whose selector names a table class stands in `@media (min-width: 960px)`; the `.section-table` edge
  padding, the fixed layout of `.dug-list-table` and the column widths of the five list tables stand in
  `@media (min-width: 960.02px)`, like the Runtime Containers widths.
- AC3: Rules naming no table class keep their breakpoints: the register form is one grid row in `@media
  (min-width: 960px)` and stacks in `@media (max-width: 959.98px)`; the Vulnerabilities filters keep their fixed
  widths outside and their full width in `@media (max-width: 959.98px)`.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | new `AppStylesheetTableRulesAreNotInOldCardBreakpoint`; adapted `AppStylesheetRowCardsBelowBreakpointAreFlatSurfaceCards`, the RowCardContext tests of the shared components, `AppStylesheetVulnerabilitiesDetailContentIsBlockBelow960Pixels` and the other CardContext tests there, the stacked-cell test of the list pages (line 222), `AppStylesheetRuntimeContainersCardCellsStackTheirLines` | `AppStylesheetSharedComponentsTests.cs`, `AppStylesheetTests.cs`, `AppStylesheetVulnerabilitiesTests.cs`, `AppStylesheetListPagesTests.cs`, `AppStylesheetRuntimeContainersTests.cs` |
| AC2 | new `AppStylesheetTableRulesAreNotInOldTableBreakpoint`; adapted `AppStylesheetFirstAndLastCellPaddingDoesNotReachRowCards` (WideContext) | `AppStylesheetSharedComponentsTests.cs` |
| AC3 | adapted `AppStylesheetListPagesRegisterFormIsOneRowFrom960Px` (context exactly `@media (min-width: 960px)` instead of the prefix), `AppStylesheetListPagesRegisterFormStacksBelow960Px`, `AppStylesheetVulnerabilitiesFiltersTakeFullWidthBelow960Pixels` (each on its own 959.98 constant) | `AppStylesheetListPagesTests.cs`, `AppStylesheetVulnerabilitiesTests.cs` |

The two new tests read every rule through the existing `GetEntries()` of `AppStylesheetSharedComponentsTests`
and match a table class with `-table` in the selector entry; each fails on today's `app.css` (lines 900, 1325
for AC1; 958, 1273, 1762 for AC2).
## Approach

`app.css` only, no markup:

1. Line 900 (Vulnerabilities card adjustments) and line 1325 (shared cards): `@media (max-width: 959.98px)` →
   `@media (max-width: 960px)`.
2. Lines 958 and 1273: `@media (min-width: 960px)` → `@media (min-width: 960.02px)`.
3. Line 1762: the two register form rules (1763-1771) stay in a `@media (min-width: 960px)` block of their own; the
   column widths after them move to the existing block's header changed to `@media (min-width: 960.02px)`. Register
   form block first, then the widths block, at the same place in the file.
4. Every other breakpoint (fact 6) stays. The resulting gap for table rules is 960–960.02 px, below any device
   pixel ratio's width step, the pattern Runtime Containers uses.

No new user-visible output. No image build check: the change edits an existing static web asset and adds or
removes no file the restore decides on.

Early draft PR: no

## Options considered

One option: MudBlazor fixes its query at `max-width: 960px`, so the app's card rules must use the same query and the
table-layout rules must start strictly above it; 960.02 px is the complement the stylesheet already uses for
Runtime Containers.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `wwwroot/app.css` | media queries as in *Approach* |
| DockerUpdateGuard.Tests | the five stylesheet test files | constants and new tests as in *Test files* |

## Signatures (for the Dev's skeleton)

None: the change has no API; no skeleton (step 4 skipped).

## Test files

- `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs` — the two new tests; `RowCardContext` →
  `@media (max-width: 960px)`, `WideContext` → `@media (min-width: 960.02px)`, the message at line 305 built from
  `WideContext` (Tester).
- `src/Tests/DockerUpdateGuard.Tests/AppStylesheetTests.cs` — `RowCardContext` → `@media (max-width: 960px)` (Tester).
- `src/Tests/DockerUpdateGuard.Tests/AppStylesheetRuntimeContainersTests.cs` — `RowCardContext` → `@media
  (max-width: 960px)`; its summary no longer "below 960 px" but "up to 960 px" (Tester).
- `src/Tests/DockerUpdateGuard.Tests/AppStylesheetListPagesTests.cs` — `CardContext` → `@media (max-width: 960px)`
  for the stacked cells; a new constant `@media (max-width: 959.98px)` for the register form stack; the one-row
  test matches `@media (min-width: 960px)` exactly (Tester).
- `src/Tests/DockerUpdateGuard.Tests/AppStylesheetVulnerabilitiesTests.cs` — `CardContext` → `@media (max-width:
  960px)` for the table rules; a new constant `@media (max-width: 959.98px)` for the filters test (Tester).

Existing test code that calls a changed signature: none. The render tests that assert `mud-sm-table`
(`…SwitchesToCardsBelow960Px`, `ListPageAssert`, `DetailPageAssert`) keep their inputs and pass unchanged.

Files of the change no unit test can cover: none (CSS has no coverage; the stylesheet tests read it).

## Areas

- `docs/areas/list-pages.md (+2 words)` — line 7 "cards below 960 px" → "cards up to 960 px"; line 141 "Below 960 px
  each row" → "Up to 960 px each row"; line 144 "From 960 px the tables of My Images …" → "Above 960 px the tables
  of …", the Vulnerabilities field widths stay "from 960 px" and the filters full width "below 960 px".
- `docs/areas/web-ui.md (+1 word)` — line 66 "Below 960 px each row is a bordered card" → "Up to 960 px …".
- `docs/areas/detail-pages.md (+5 words)` — line 31: tables show as cards up to 960 px, the usage cells stack below
  960 px, above 960 px every table shows with its head.

## Documentation updates

The three area documents above (Dev, after the code is green). No changelog file exists (release notes come from
the PR label, `bug`). `README.md`, `docs/ARCHITECTURE.md`: none. `docs/ui-concept/` is the design concept, not a
statement of today: unchanged.

## Architecture check

No guarantee of `docs/ARCHITECTURE.md` or `.squad/project.md` is touched; the UI layer keeps MudBlazor's responsive
table and the app's styling on top of it.

## Security considerations

- [x] Every byte or length limit on parsed input says whether it applies before or after decoding — no limits.
- [x] Every exception that can reach a user-visible failure reason or message is listed — none.

## Decision records

- none: no decision beyond the obvious fix, which follows the existing Runtime Containers pattern.

## Out of scope / follow-ups

- Renaming the render tests `…SwitchesToCardsBelow960Px` and their summaries; they assert the `mud-sm-table` class,
  not the width, and stay true in substance.
