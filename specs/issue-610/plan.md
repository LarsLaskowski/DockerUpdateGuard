# Plan: Detail-page tables hide their head between 960 and 1280 px; card cells overflow on long values

Source: Issue #610
Tier: standard — the change alters what users see (which tables show a head and how card cells wrap) through markup
attributes and CSS, without new logic or a security control.
Security areas touched: none

## Problem / root cause

MudBlazor 9.14.0 turns a table with `Breakpoint.Md` into header-less flex cells up to 1280 px
(`@media(max-width: 1280px){.mud-md-table … .mud-table-head .mud-table-row{display:none} … .mud-table-cell{display:flex…}}`
in `MudBlazor.min.css`), while the app styles rows as cards only in `@media (max-width: 959.98px)`
(`src/DockerUpdateGuard/wwwroot/app.css:1334`). Between 960 and 1280 px every `Breakpoint.Md` table therefore shows
neither a head nor a card. Since #612 the list pages use `Breakpoint.Sm`; eight tables, all on the detail pages, still
use `Breakpoint.Md`:

- `Components/Pages/DockerInstanceDetail.razor:27` (containers of the instance)
- `Components/Pages/RuntimeContainerDetail.razor:188` (action history) and `:244` (tag candidates)
- `Components/Common/ImageDetailView.razor:111` (linked runtime containers; My Image and Observed Image detail)
- `Components/Common/BaseImageChainTable.razor:9`, `ScanHistoryTable.razor:1`, `VulnerabilityFindingsTable.razor:30`,
  `UpdateFindingsTable.razor:9` (used on the Runtime Container, My Image and Observed Image detail pages)

The shared card cell rule (`app.css:1348`, `.section-table .mud-table-body .mud-table-cell`) sets neither
`min-width: 0` nor `overflow-wrap`, so a plain-text unbreakable value (an image reference in the base image chain, say)
keeps its full min-content width and widens the card past a phone viewport. Only the list tables
(`app.css:1381`, `.dug-list-table`) and the Vulnerabilities table (`app.css:905`) add the wrap, each for itself.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | MudBlazor 9.14.0 hides the head of `mud-md-table` up to 1280 px and of `mud-sm-table` up to 960 px, inclusive | `Directory.Packages.props:19`; `~/.nuget/packages/mudblazor/9.14.0/staticwebassets/MudBlazor.min.css`, `@media(max-width: 1280px){.mud-md-table …}` and `@media(max-width: 960px){.mud-sm-table …}` | confirmed |
| 2 | The app's card styling applies only below 960 px | `app.css:1334` `@media (max-width: 959.98px)` | confirmed |
| 3 | Issue: My Images, Observed Images, Docker Instances, Scan History and Shared Base Images still use `Breakpoint.Md` | They use `Breakpoint.Sm` since #612 (`MyImages.razor:29`, `ObservedImages.razor:92`, `DockerInstances.razor:36`, `ScanHistory.razor:63`, `SharedBaseImages.razor:29`); `ListPageAssert.AssertCardLayout` tests it; already fixed | refuted |
| 4 | Issue: the detail-page tables use `Breakpoint.Md` | The eight lines under *Problem*; `grep -rn "Breakpoint.Md" src/DockerUpdateGuard` finds exactly these | confirmed |
| 5 | Issue: the shared card cells keep `min-width: auto` and no wrap | `app.css:1348-1355`; wrap only in `app.css:905-912` (Vulnerabilities) and `:1381-1388` (list tables) | confirmed |
| 6 | `overflow-wrap: anywhere` lowers a box's min-content contribution (unlike `break-word`), so a flex item holding an unbreakable string can shrink | CSS Text Level 3, *overflow-wrap*: soft wrap opportunities of `anywhere` are considered for min-content intrinsic sizes; the same rule is in production on Vulnerabilities (#457) and the list pages (#612) | confirmed |
| 7 | A detail table wider than its column between 960 and 1280 px scrolls inside its panel instead of widening the page | `MudBlazor.min.css` `.mud-table-container{overflow-x:auto…}`; `app.css:1052-1054` `.dug-detail__aside, .dug-detail__main { min-width: 0; }` | confirmed |
| 8 | Issue: a one-pixel gap at exactly 960 px, where MudBlazor hides the head of `mud-sm-table` and the app's cards do not apply | Facts 1 and 2; closing it also moves `app.css:967`, `:1282` and the column widths of `:1777` (which shares its block with the register form); out of scope, follow-up | confirmed |
| 9 | No test asserts `mud-md-table` on a detail table | `grep -rn "mud-md-table" src/Tests` finds only `IsEmpty` asserts on list pages and Vulnerabilities | confirmed |

## Acceptance criteria

- AC1: Each of the eight tables under *Problem* renders with MudBlazor's small breakpoint (the table element carries
  `mud-sm-table` and no `mud-md-table`), so it shows as a table with its head above 960 px and as the app's card below
  960 px — never header-less between 960 and 1280 px.
- AC2: In `app.css`, inside `@media (max-width: 959.98px)`, the rule `.section-table .mud-table-body .mud-table-cell`
  declares `min-width: 0` and `overflow-wrap: anywhere`, and the rule
  `.section-table .mud-table-body .mud-table-cell::before` declares `flex-shrink: 0`, so a long value in the card of any
  table (detail tables and Runtime Containers included) wraps and its label keeps its width.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `DockerInstanceDetailContainersTableSwitchesToCardsBelow960Px` | `src/Tests/DockerUpdateGuard.Tests/DockerInstanceDetailRenderTests.cs` |
| AC1 | `RuntimeContainerDetailActionHistoryTableSwitchesToCardsBelow960PxAsync` | `src/Tests/DockerUpdateGuard.Tests/RuntimeContainerDetailTests.cs` |
| AC1 | `RuntimeContainerDetailCandidatesTableSwitchesToCardsBelow960Px` | `src/Tests/DockerUpdateGuard.Tests/RuntimeContainerDetailRenderTests.cs` |
| AC1 | `MyImageDetailLinkedContainersTableSwitchesToCardsBelow960Px` | `src/Tests/DockerUpdateGuard.Tests/MyImageDetailRenderTests.cs` |
| AC1 | `BaseImageChainTableSwitchesToCardsBelow960Px` | `src/Tests/DockerUpdateGuard.Tests/BaseImageChainTableTests.cs` |
| AC1 | `ScanHistoryTableSwitchesToCardsBelow960Px` | `src/Tests/DockerUpdateGuard.Tests/ScanHistoryTableTests.cs` |
| AC1 | `VulnerabilityFindingsTableSwitchesToCardsBelow960Px` | `src/Tests/DockerUpdateGuard.Tests/VulnerabilityFindingsTableTests.cs` |
| AC1 | `UpdateFindingsTableSwitchesToCardsBelow960Px` | `src/Tests/DockerUpdateGuard.Tests/UpdateFindingsTableTests.cs` |
| AC2 | `AppStylesheetRowCardCellsWrapLongValues` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs` |

Each AC1 test renders its table with at least one row and asserts through one shared helper (*Signatures*) that the
table element of that table carries `mud-sm-table` and that the rendered markup holds no `mud-md-table`. The AC2 test
reads the rules in the `RowCardContext` the class already defines.

## Approach

1. Razor (Dev): in the eight lines under *Problem*, `Breakpoint="Breakpoint.Md"` becomes `Breakpoint="Breakpoint.Sm"`;
   nothing else in those components changes.
2. CSS (Dev), `app.css`, card block at line 1334:
   - add `min-width: 0;` and `overflow-wrap: anywhere;` to `.section-table .mud-table-body .mud-table-cell`;
   - add `flex-shrink: 0;` to `.section-table .mud-table-body .mud-table-cell::before`;
   - delete the now duplicate rules `.dug-list-table .mud-table-body .mud-table-cell` and
     `.dug-list-table .mud-table-body .mud-table-cell::before` (lines 1381-1388) and, in the block at line 900,
     `.vulnerabilities-table .mud-table-body .mud-table-cell` and `…::before` (lines 905-912): the shared rule is the one
     home of the card cell wrap. `.dug-list-table__stacked`, `.vulnerabilities-table__value`, the top-level
     `.dug-list-table .mud-table-cell { min-width: 0; }` (line 957) and the per-column wrap rules stay.
3. Between 960 and 1280 px the detail tables now show as tables in the main column; a table wider than the column
   scrolls inside its panel (fact 7). No new user-visible text or layout element.
4. *Image build check* (`.squad/stack.md`), owned by the Dev after the implementation: the change touches `.razor`
   content items and the static web asset `app.css`.

Early draft PR: no

## Options considered

- **Chosen: `Breakpoint.Sm` and the wrap on the shared card cell rule** — matches the list pages and Vulnerabilities and
  the documented layout (`docs/areas/detail-pages.md`: "Below 960 px the tables show as cards").
- **Keep `Breakpoint.Md` and extend the app's card styling to 1280 px for these tables** — lost: a second card context
  keyed to `.mud-md-table` duplicates every card rule, and detail tables would be cards on desktop widths against the
  area document.
- **Close the one-pixel gap at exactly 960 px in the same change** (the issue's optional point) — lost here, split into
  a follow-up issue: it moves every card block to `max-width: 960px` and every table-layout rule (`app.css:967`, `:1282`
  and the list column widths at `:1777`, whose block it must split from the register form) to `960.02px`, and changes
  the context constants of five stylesheet test classes; it affects all tables, not the `Breakpoint.Md` defect.
- **Add the shared wrap and keep the per-table duplicates** — lost: three homes for one rule.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Components/Pages/DockerInstanceDetail.razor`, `Components/Pages/RuntimeContainerDetail.razor`, `Components/Common/ImageDetailView.razor`, `BaseImageChainTable.razor`, `ScanHistoryTable.razor`, `VulnerabilityFindingsTable.razor`, `UpdateFindingsTable.razor` | `Breakpoint.Sm` |
| DockerUpdateGuard | `wwwroot/app.css` | shared card cell wrap, duplicates removed |
| DockerUpdateGuard.Tests | `Helper/DetailPageAssert.cs` | new assertion helper |

## Signatures (for the Dev's skeleton)

No production API changes; step 4 is skipped. The Tester adds one test helper to the existing static class
`DockerUpdateGuard.Tests.Helper.DetailPageAssert`, in its `Methods` region:

`public static void AssertSmallCardBreakpoint<TComponent>(IRenderedComponent<TComponent> component, string tableSelector) where TComponent : IComponent`

It finds the table by `tableSelector` (a selector that matches exactly one `.mud-table` element of the component) and
asserts that it carries `mud-sm-table`, and that `component.FindAll(".mud-md-table")` is empty.

## Test files

The files of *Tests per criterion*, plus `src/Tests/DockerUpdateGuard.Tests/Helper/DetailPageAssert.cs`.

Existing tests the change affects, adapted by the Tester in step 5:

- `AppStylesheetListPagesTests.AppStylesheetListPagesCardCellsWrapLongValues`: its `card` and `label` assertions read
  the rules step 2 of *Approach* deletes; they are removed (the per-column `cell` assertion stays), AC2 covers them.
- `AppStylesheetVulnerabilitiesTests.AppStylesheetVulnerabilitiesCardCellsWrapLongValues`: its `cell` and `label`
  assertions are removed the same way (the `value` assertions stay).

Existing test call sites of a changed signature: none.

Files of the change no unit test can cover: none.

## Areas

- `docs/areas/detail-pages.md (+12 words)`: the *Layout* bullet "Below 960 px the tables show as cards …" adds that
  from 960 px every table shows as a table with its head.
- `docs/areas/web-ui.md (+16 words)`: the table bullet "Below 960 px each row is a bordered card …" adds that long
  values in a card, such as an image reference or a package name, break anywhere instead of widening the page.

## Documentation updates

Dev, written once the code is green: the two area documents above. `docs/areas/list-pages.md` *Layout* (cards below
960 px, long values wrap) stays true and is not changed; `docs/ARCHITECTURE.md`, `README.md` and the PR template's
checklist ask for nothing else (no changelog file).

## Architecture check

No guarantee of `.squad/project.md` is touched; markup attributes and CSS of the UI layer only.

## Security considerations

- [x] Byte or length limits on parsed input: no limits.
- [x] Exceptions reaching a user-visible message: none.

## Decision records

- none: no decision beyond the obvious fix — the change restores the documented layout with the breakpoint the list
  pages already use.

## Out of scope / follow-ups

- Follow-up issue for the orchestrator to create — title: `[UI] Tables show neither head nor card at exactly 960 px`;
  body: "MudBlazor 9.14.0 hides the head of `mud-sm-table` tables and turns their cells into flex cells up to and
  including 960 px (`@media(max-width: 960px)`), while the app's card styling in `app.css` applies only up to
  959.98 px and its table-layout rules (edge padding, fixed layout and column widths of the list tables) start at
  960 px. At a viewport of exactly 960 px every table shows header-less cells without card styling. Fix: move the card
  blocks of the tables to `max-width: 960px` and the table-layout rules to `min-width: 960.02px`, as the Runtime
  Containers table already does for its table-layout rules, splitting the list column widths from the register form's block. Found while
  working on #610."

## Challenge notes

I found nothing major in the plan for issue #610 (specs/issue-610/plan.md). Two minor points.

**What I checked in the code:**
- `grep Breakpoint.Md` under `/home/user/DockerUpdateGuard/src/DockerUpdateGuard` returns exactly the eight lines the plan lists. The five list pages, Runtime Containers and Vulnerabilities already use `Breakpoint.Sm`, so the plan is right to refute the issue's list-page claim.
- MudBlazor 9.14.0 (`~/.nuget/packages/mudblazor/9.14.0/staticwebassets/MudBlazor.min.css`) hides the head of `.mud-md-table` under `@media(max-width: 1280px)`. The app's card block starts at `app.css:1334` (`max-width: 959.98px`).
- The rules the plan wants to remove are at `app.css:905-912` and `:1381-1388`, and they match the shared rule it adds exactly. Every `dug-list-table` and the Vulnerabilities table also carry `section-table` (`DockerInstances.razor.cs:95-96`), so removing them changes nothing that renders.
- The Vulnerabilities detail-content rule at `app.css:919` keeps winning on specificity. The tests that read the removed rules are named correctly: `AppStylesheetListPagesTests.cs:173-174` and `AppStylesheetVulnerabilitiesTests.cs:120-121`. No existing test asserts `mud-md-table` on a detail table.
- The new test names do not clash with existing ones. `DetailPageAssert` exists as `internal static class` (`Helper/DetailPageAssert.cs:13`).
- The detail column has `min-width: 0` (`app.css:1053-1055`), and in the 960-1280 px range it sits in the `minmax(560px, 1fr) 320px` grid (`app.css:1064-1068`). A wide table there scrolls inside its own container, as the plan says. No decision record covers table breakpoints; 0081 is about the navigation only.

**Objections:**

1. **minor — the AC1 table selector cannot be told apart.** The Tester should not count on a CSS selector that uniquely names one detail table. None of the eight tables has a class of its own; all carry only `section-table` (for example `RuntimeContainerDetail.razor:188` and `:244`, `ImageDetailView.razor:111`). `SectionPanel` writes its title as text in `dug-panel__title`, which a selector cannot match.
   - On the RuntimeContainerDetail and MyImageDetail pages, fill only the target table in the fixture and leave the others empty, so `.section-table.mud-table` matches exactly one element.
   - Alternatively, have `AssertSmallCardBreakpoint` fail when the selector matches more than one table, rather than taking the first match.
   - Why minor: the page-wide check that no `.mud-md-table` is left still catches the defect, so only the per-table assertion is at risk.

2. **minor — the follow-up issue body is wrong about Runtime Containers.** It says to move the card blocks to `max-width: 960px` "as the Runtime Containers table already does". That table only moved its table-layout rules to `@media (min-width: 960.02px)` (`app.css:1300`). Its card rules are still in the `max-width: 959.98px` block (`app.css:1334`, `.runtime-containers-table .runtime-containers-table__container` …). The orchestrator should reword the body to "as the Runtime Containers table already does for its table-layout rules (`min-width: 960.02px`)". Why minor: it only affects the text of a follow-up issue, not this change.
