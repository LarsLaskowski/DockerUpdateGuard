# Plan: Vulnerabilities page with a severity bar and without row rails

Source: Issue #457 | [spec.md](spec.md)
Tier: standard — a user-visible page rework with a shared component extension, two new formatters and a decision record, touching no security area.
Security areas touched: none

## Problem / root cause

See [spec.md](spec.md), *Problem*.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The rails are four top-level rules; only the page uses them | `app.css:994-1009`; `Vulnerabilities.razor:65` (`RowClassFunc`), `.razor.cs:116` (`GetSeverityRailClass`); `VulnerabilitiesTests.cs:164` | confirmed |
| 1a | The issue: rail rules exist in the mobile card layout | no `.dug-rail-*` rule inside a media query in `app.css` | refuted |
| 2 | The advisory link already appears only for absolute `http`/`https` | `ApplicationViewService.cs:1289` → `VulnerabilityViewMapper.SanitizeHttpUrl` (`:121-139`) | confirmed |
| 3 | An advisory's severity is the highest `VulnerabilitySeverity` name: `Critical`, `High`, `Medium`, `Low`, `NotSet` | `ApplicationViewService.cs:1287`; `VulnerabilitySeverity.cs` | confirmed |
| 4 | `SeverityBar` adds `OtherCount` to low, renders nothing for an empty summary and has no width parameter | `SeverityBar.razor.cs:38-41`; `SeverityBar.razor:1` | confirmed |
| 5 | `VulnerabilityViewMapper.CreateSeveritySummary` maps enum/count pairs, anything but the four to `OtherCount` | `VulnerabilityViewMapper.cs:60-100` | confirmed |
| 6 | `SectionPanel` renders `Title` as plain text in its `h2` and `HeaderContent` (else `Meta`) as a sibling; header is `flex-wrap` with `space-between` | `SectionPanel.razor`; `app.css:869-892` | confirmed |
| 7 | `MudTablePager` 9.14.0 has first/last buttons and a hyphen range; `CurrentPage`/`RowsPerPage` are documented as requiring a `MudTablePager` | `MudBlazor.xml` 9.14.0: `MudTablePager.FirstIcon`, `.LastIcon`, `.InfoFormat`; `MudTableBase.CurrentPage`, `.RowsPerPage` | confirmed |
| 8 | A `MudTable` without `PagerContent` renders every item it gets | to verify: the Tester's `VulnerabilitiesPageSizeChangeShowsFirstPageWithMoreRows` (50 rows of 60 shown), step 5 (by reading: `RuntimeContainers.razor:54` has no pager and lists every container); if refuted, the Dev sets `RowsPerPage` to `_pageSize` | unverified |
| 9 | Attributes splat onto `MudIconButton`'s button element | `MainLayout.razor:16` (`aria-label`), asserted in `MainLayoutRenderTests.cs:132` | confirmed |
| 10 | `VulnerabilityDisplayFormatter.GetSeverityColor` has one production caller, the page | grep: `Vulnerabilities.razor.cs:108`; test `VulnerabilityDisplayFormatterTests.cs:32` | confirmed |
| 11 | `.section-table .mud-table-body .mud-icon-button` gives table icon buttons 44 × 44 px with a border; `.dug-icon-button` the same | `app.css:958-968` | confirmed |
| 12 | `web-ui.md` has 4,994 words (limit 5,000) | `plan-check.py` `base_words` on the merge base | confirmed |
| 13 | The dashboard's severity summary counts only advisories of running containers | `ApplicationViewService.cs:1965-1990` | confirmed |
| 14 | MudBlazor 9.14.0 gives `mud-md-table` its card cells and hides its header up to 1280 px (`@media(max-width: 1280px)`), `mud-sm-table` up to 960 px; the app's card styling starts below 960 px | `MudBlazor.min.css` 9.14.0 (package `staticwebassets`); `app.css:1479` | confirmed |
| 15 | Step 7 failure: a card cell is a flex container whose value keeps `min-width: auto`, so an unbreakable value (package name, image reference) keeps its full width, widens the table and pushes every card's content, the expand button included, past the viewport | `app.css:1493-1500`; Product Manager's 390 px screenshot; that the G3 rules remove it: manual test (G3) | confirmed |
| 16 | The card rule `.section-table .mud-table-body .mud-table-cell { display: flex }` comes after the page rules, so a page rule overriding `display` needs four classes | `app.css:1072`, `:1493` | confirmed |

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `VulnerabilitiesRendersPageHeaderAndOnePanelWithFilters` | `VulnerabilitiesRenderTests.cs` |
| AC1 | `SectionPanelTitleAndSubtitleContentRenderBesideAndBelowTitle`, `SectionPanelWithoutTitleFragmentsRendersHeadingAlone` | `SectionPanelTests.cs` |
| AC2 | `VulnerabilitiesTitleCountWithoutFilterShowsTotal`, `VulnerabilitiesTitleCountWithHidingFilterShowsMatchingOfTotal`, `VulnerabilitiesTitleCountWithFilterHidingNothingShowsTotal` | `VulnerabilitiesRenderTests.cs` |
| AC2 | `VulnerabilityOverviewFormatterFormatAdvisoryCountReturnsExpectedText` (DataRows 31/31, 4/31, 0/31) | `VulnerabilityOverviewFormatterTests.cs` |
| AC3 | `VulnerabilitiesSeverityBarCountsAllAdvisoriesWhileFiltered` | `VulnerabilitiesRenderTests.cs` |
| AC3 | `VulnerabilityOverviewFormatterCreateSeveritySummaryMixedListCountsEachSeverity` (`NotSet` and an unknown text → `OtherCount`) | `VulnerabilityOverviewFormatterTests.cs` |
| AC4 | `VulnerabilitiesRowsCarryNoRailClass` (replaces `VulnerabilitiesCriticalAdvisoryRendersSeverityRailClass`), `VulnerabilitiesRowShowsSeverityChipAndCells`, `VulnerabilitiesUnknownSeverityShowsUnknownLowChip` | `VulnerabilitiesTests.cs`, `VulnerabilitiesRenderTests.cs` |
| AC4 | `VulnerabilityOverviewFormatterFormatSeverityReturnsExpectedText` | `VulnerabilityOverviewFormatterTests.cs` |
| AC4 | `AppStylesheetVulnerabilitiesHasNoRailRule` | `AppStylesheetVulnerabilitiesTests.cs` |
| AC5 | `VulnerabilitiesExpandButtonCollapsedIsNamedShowAffectedImages`, `VulnerabilitiesExpandButtonExpandedIsNamedHideAndShowsDetail` (linked observed image, plain other image, expanded row class) | `VulnerabilitiesRenderTests.cs` |
| AC5 | `AppStylesheetVulnerabilitiesExpandedRowAndDetailUseSubtleSurface` | `AppStylesheetVulnerabilitiesTests.cs` |
| AC6 | existing `VulnerabilitiesFreeTextFilterHidesNonMatchingAdvisories` (adapted), `VulnerabilitiesNoActiveFindingsShowsEmptyState`, `VulnerabilitiesLoadFailureShowsFixedErrorAndLogs`, `VulnerabilitiesRestoresFromPersistentState`, `VulnerabilitiesPersistsLoadedStateForPrerender`; new `VulnerabilitiesSeverityFilterListsOnlyThatSeverity`, `VulnerabilitiesListsAdvisoriesInServiceOrder`, `VulnerabilitiesLinksOnlyAdvisoryWithReference`, `VulnerabilitiesEmptyFilterShowsNoMatchText` | `VulnerabilitiesTests.cs`, `VulnerabilitiesPersistentStateTests.cs`, `VulnerabilitiesRenderTests.cs` |
| AC7 | `VulnerabilitiesPagerHiddenAtTwentyFiveMatches`, `VulnerabilitiesPagerShownAboveTwentyFiveMatchesWithTwoNamedButtons`, `VulnerabilitiesNextPageShowsRemainingRows`, `VulnerabilitiesFilterChangeOnLaterPageShowsFirstPage`, `VulnerabilitiesPageSizeChangeShowsFirstPageWithMoreRows`, `VulnerabilitiesUnlistedPageSizeIsIgnored` | `VulnerabilitiesRenderTests.cs` |
| AC7 | `TablePagingFormatterFormatRangeReturnsExpectedText`, `TablePagingFormatterIsLastPageReturnsExpectedResult` | `TablePagingFormatterTests.cs` |
| AC8 | `AppStylesheetVulnerabilitiesFiltersTakeFullWidthBelow960Pixels`, `AppStylesheetVulnerabilitiesButtonsAreFortyFourPixels`, `VulnerabilitiesRendersCardLayoutBreakpointWithExpandButton` (G3: adapted to `mud-sm-table`, no `mud-md-table`) | `AppStylesheetVulnerabilitiesTests.cs`, `VulnerabilitiesRenderTests.cs` |
| AC8 | G3: `AppStylesheetVulnerabilitiesCardCellsWrapLongValues` (card context: cell `min-width: 0` and `overflow-wrap: anywhere`, label `flex-shrink: 0`, value group `min-width: 0` and `text-align: end`), `AppStylesheetVulnerabilitiesDetailContentIsBlockBelow960Pixels` (the exact four-class selector of *Card layout*, `display: block`, card context only); `VulnerabilitiesAdvisoryAndSeverityCellsGroupTheirValues` (one `div.vulnerabilities-table__value` per Advisory and Severity cell, holding link and title, chip and CVSS), `VulnerabilitiesExpandedDetailContentCellCarriesBlockClass` | `AppStylesheetVulnerabilitiesTests.cs`, `VulnerabilitiesRenderTests.cs` |
| AC8 | manual: the Product Manager opens `/vulnerabilities` with more than 25 advisories at 390, 768 and 1280 px, one row expanded, on a local run of the branch head (*Running the application* in `README.md`), step 7 Manual test; after G3 again, with an advisory whose package is `Microsoft.AspNetCore.App.Runtime.linux-x64` expanded | — |
| AC9 | check: the Reviewer reads `docs/areas/list-pages.md` and the `/vulnerabilities` row of `docs/areas/web-ui.md` against AC9, step 8 | — |

## Approach

Layout as the issue's *Scope* and the spec's scenarios state it; the remaining choices:

- **Page header:** `PageHeader Title="Vulnerabilities"` with the spec's description; no eyebrow. The browser title stays.
- **Panel:** `SectionPanel Title="Active advisories" Flush="true"`, extended (below) by two optional fragments:
  - `TitleContent`: `<span class="vulnerabilities-count">· {count}</span>` (muted, 13 px), outside the `h2`, so the
    heading's name stays `Active advisories`; `{count}` from `VulnerabilityOverviewFormatter.FormatAdvisoryCount`.
  - `SubtitleContent`: `<div class="vulnerabilities-severity"><SeverityBar … /></div>`, `max-width: 360px`; the summary
    from `VulnerabilityOverviewFormatter.CreateSeveritySummary(_items)`, always the unfiltered list.
  - `HeaderContent`: `<div class="vulnerabilities-filters">` with the `MudTextField` (`Label="Filter"`, `Placeholder="Advisory,
    title or package"`, `Clearable`, `Immediate`, search adornment) and the `MudSelect` (`Label="Severity"`) — labels
    are MudBlazor's shrunk labels above the field (both always have a placeholder or value), set to 13 px / 500 by a
    page rule; widths 260 px and 150 px from 960 px, `flex-basis: 100%` each below 960 px.
- **`SectionPanel` change:** with `TitleContent` or `SubtitleContent` set, the `h2` is wrapped in
  `div.dug-panel__title-group` > `div.dug-panel__title-row` (`h2` + `TitleContent`, baseline-aligned), then
  `SubtitleContent`; with neither, the markup is exactly today's. Below 960 px
  `.dug-panel__title-group ~ .dug-panel__header-content { flex-basis: 100%; }` lets the filters take the full width
  without touching panels that have no title group.
- **Table:** `MudTable Items="pageItems" Breakpoint="Breakpoint.Sm" Class="section-table vulnerabilities-table"`, no
  `RowsPerPage`, no `PagerContent`. `RowClassFunc` stays only for `vulnerabilities-table__row--expanded` (the rail
  function is deleted). Cells `vertical-align: middle`, 8 px vertical padding.
  - Expand cell: `MudIconButton` with `Class="vulnerabilities-table__expand"`, chevron icons as today,
    `aria-label="@(expanded ? "Hide affected images" : "Show affected images")"`, `aria-expanded="@(expanded ? "true" :
    "false")"` (strings: a `bool` attribute would render empty or vanish); a page rule removes the border the
    table-icon-button rule gives.
  - Advisory: `MudLink` `table-link` as today, else `span.vulnerabilities-table__id` (600); title `table-secondary`.
  - Severity: `StatusChip Text="@VulnerabilityOverviewFormatter.FormatSeverity(item.Severity)"
    Tone="@StatusToneFormatter.GetSeverityTone(item.Severity)"`, CVSS line as today (`F1`).
  - Package, Fixed version, counts: as today.
  - Detail (`ChildRowContent`, expanded only): `MudTr Class="vulnerabilities-table__detail"` with an empty first `MudTd`
    (`vulnerabilities-table__detail-spacer`, hidden below 960 px) and `MudTd colspan="6"`: `span.table-secondary`
    `Affected images`, then the references one per line with today's link rule. Expanded row and detail:
    `background: var(--dug-surface-subtle)`.
  - `NoRecordsContent`: `No advisories match the current filter.` as today.
- **Card layout (G3, after the failed step 7):** `Breakpoint.Sm`, so MudBlazor's card cells start where the app's do
  (fact 14; `Md` hid the header up to 1280 px). Markup: the Advisory and Severity cells wrap their contents in one
  `div.vulnerabilities-table__value` (from 960 px it renders as today); the detail's content cell is
  `MudTd Class="vulnerabilities-table__detail-content" colspan="6"`. Rules in the page's `@media (max-width: 959.98px)`:
  - `.vulnerabilities-table .mud-table-body .mud-table-cell`: `min-width: 0; overflow-wrap: anywhere;` (fact 15);
  - `.vulnerabilities-table .mud-table-body .mud-table-cell::before`: `flex-shrink: 0;` (the label keeps its width);
  - `.vulnerabilities-table .mud-table-body .vulnerabilities-table__value`: `min-width: 0; text-align: end;` — label
    left, value group right, chip above the CVSS line;
  - `.vulnerabilities-table .mud-table-body .mud-table-cell.vulnerabilities-table__detail-content`: `display: block;`
    (four classes, fact 16; the spacer lacks the class and stays hidden) — the label line is gone and the references
    take the card's width, one per line, wrapping at any character.
  Nothing from 960 px changes but the breakpoint; the expand button stays at the right of the card's first line.
- **Paging** ([0084](../../docs/decisions/0084-the-vulnerabilities-page-pages-its-advisories-itself-and-draws-its-own-pager.md)):
  the page holds `_pageIndex` (0) and `_pageSize` (25); `pageItems = filtered.Skip(_pageIndex * _pageSize).Take(_pageSize)`.
  `ShowFirstPage()` sets `_pageIndex = 0` and runs as `@bind-Value:after` of both filter fields and after a page size
  change. `ChangePageSize(ChangeEventArgs)` accepts only a value of `_pageSizeOptions` (25, 50, 100) parsed with
  `int.TryParse`, anything else is ignored. `ShowPreviousPage()` / `ShowNextPage()` move by one within bounds.
- **Pager layout** (shown when `filtered.Count > _pageSizeOptions[0]`), below the table inside the panel body:
  `div.dug-pager` (`display: flex`, `justify-content: flex-end`, `align-items: center`, `flex-wrap: wrap`, gap 16 px,
  `border-top: 1px solid var(--dug-border)`, padding 8 px 20px), in this order: `label.dug-pager__size` holding the
  text `Rows per page` and a native `select.dug-pager__select` (44 px high, options 25, 50, 100); `span.dug-pager__range`
  with `TablePagingFormatter.FormatRange` (`1–25 of 31`, U+2013); two `MudIconButton`s `Class="dug-icon-button
  dug-pager__button"`, chevron left/right, `aria-label` `Previous page` / `Next page`, `Disabled` on the first page /
  when `TablePagingFormatter.IsLastPage`; `.dug-pager__button:disabled` keeps the 1 px border with
  `color: var(--dug-text-muted)`.
- **Removed:** the eyebrow, the section description, the `MudGrid` of filters, `GetSeverityColor`, `GetSeverityRailClass`,
  the four `.dug-rail-*` rules, `VulnerabilityDisplayFormatter.GetSeverityColor` (its summary then speaks of statuses only).
- **Loading, empty and error states:** unchanged (`TableSkeleton Title="Active advisories"`, empty panel, alert).
- **Formatters:** `VulnerabilityOverviewFormatter` parses a severity text with `Enum.TryParse<VulnerabilitySeverity>`
  (ignore case) in one private helper; `CreateSeveritySummary` groups the parsed values and hands them to
  `VulnerabilityViewMapper.CreateSeveritySummary` (no second severity switch); `FormatSeverity` returns the parsed name
  for the four severities and `Unknown` otherwise. `FormatAdvisoryCount` returns `{total}` when equal, else
  `{matching} of {total}`.

Early draft PR: no

## Options considered

1. **Pager: own pager over page-held paging (chosen), restyled `MudTablePager`, or a custom pager bound to MudTable's
   paging** — see decision 0084.
2. **Panel header: extend `SectionPanel` (chosen) or render the panel's markup in the page** — the issue asks for one
   `SectionPanel`, and a copy of its markup would drift from the shared component; the extension is two optional
   fragments that leave every current panel unchanged.
3. **`NotSet` chip text: `Unknown` (chosen) or the raw `NotSet`** — the runtime container list and
   `VulnerabilitySeverityChips` show `Unknown`; the raw enum name is no word a user reads (spec, *Challenge* 1).
4. **Bar summary: computed by the page from its list (chosen) or by `ApplicationViewService`** — the list the page
   loads and persists already holds every advisory and its severity; a service field would add persisted state for
   a derived value.
5. **Area document: split `web-ui.md` (chosen) or add to it** — it has 4,994 of 5,000 words; the 8/9 list pages need
   the same home.
6. **Card overflow (G3): page-scoped wrap rules (chosen), the same rules on the shared `.section-table` card layout,
   or ellipsis truncation** — the shared rules would change 14 other tables no criterion or manual test of this
   feature covers (follow-up issue); an ellipsis hides the package and image names the card exists to show.
7. **Breakpoint (G3): `Sm` (chosen) or `Md` with page rules for 960–1280 px** — `Md` shows header-less flex cells up
   to 1280 px, against the spec's "below 960 px"; `Sm` matches the app's card context, as the runtime container list.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Components/Pages/Vulnerabilities.razor`, `.razor.cs` | rework as *Approach*; paging state and methods |
| DockerUpdateGuard | `Components/Common/SectionPanel.razor`, `.razor.cs` | two optional fragments |
| DockerUpdateGuard | `UI/VulnerabilityOverviewFormatter.cs` | new |
| DockerUpdateGuard | `UI/TablePagingFormatter.cs` | new |
| DockerUpdateGuard | `UI/VulnerabilityDisplayFormatter.cs` | `GetSeverityColor` deleted |
| DockerUpdateGuard | `wwwroot/app.css` | rails removed; title group, `vulnerabilities-*`, `dug-pager*` rules |

## Signatures (for the Dev's skeleton)

`SectionPanel` (`Components/Common/SectionPanel.razor.cs`):

- `SectionPanel.TitleContent`: a component parameter, public RenderFragment? with get and set, null by default
- `SectionPanel.SubtitleContent`: the same

`internal static class VulnerabilityOverviewFormatter` (`UI/VulnerabilityOverviewFormatter.cs`, namespace `DockerUpdateGuard.UI`):

- `public static VulnerabilitySeveritySummaryViewData CreateSeveritySummary(IEnumerable<VulnerabilityOverviewItemData> items)`
- `public static string FormatAdvisoryCount(int matchingCount, int totalCount)`
- `public static string FormatSeverity(string? severity)`

`internal static class TablePagingFormatter` (`UI/TablePagingFormatter.cs`, namespace `DockerUpdateGuard.UI`):

- `public static string FormatRange(int pageIndex, int pageSize, int totalCount)`
- `public static bool IsLastPage(int pageIndex, int pageSize, int totalCount)`

Deleted: `VulnerabilityDisplayFormatter.GetSeverityColor(string?)`.
Deleted: `Vulnerabilities.GetSeverityColor` and `Vulnerabilities.GetSeverityRailClass` (private).

The page's new members are private (*Approach*). Names checked against *Writing code*: no nested types, at most three
parameters, no keyword names. The skeleton holds nothing for real; the Tester defers no test.

## Test files

`src/Tests/DockerUpdateGuard.Tests/`: `VulnerabilitiesRenderTests.cs` (new), `VulnerabilitiesTests.cs`,
`VulnerabilitiesPersistentStateTests.cs`, `SectionPanelTests.cs`, `VulnerabilityOverviewFormatterTests.cs` (new),
`TablePagingFormatterTests.cs` (new), `AppStylesheetVulnerabilitiesTests.cs` (new), `VulnerabilityDisplayFormatterTests.cs`.

Existing test code a change affects, adapted by the Tester: `VulnerabilityDisplayFormatterTests.cs:32` (test of the
deleted `GetSeverityColor`, removed); `VulnerabilitiesTests.cs:131` (old placeholder selector) and `:142-165` (rail
test, replaced by AC4's); G3: `VulnerabilitiesRenderTests.cs:534` (breakpoint, now `mud-sm-table`). `VulnerabilitiesPersistentStateTests.cs` and the other `SectionPanelTests` keep their inputs
unchanged.

Files no unit test can cover: none.

## Areas

- `docs/areas/web-ui.md` (-35 words): the Vulnerabilities bullet of *Pages and routes* moves out; the
  `/vulnerabilities` row adds the severity overview and a link to *List pages*; *Not here* adds the list page layouts.
- `docs/areas/list-pages.md` (+380 words), new area *List pages*: the layout and contents of the list pages, so far the
  Vulnerabilities page; not here: routes, actions, shared display and errors (Web UI), detail pages (Detail pages),
  how values are computed (the feature areas).

## Documentation updates

All by the Dev, once the code is green:

- `docs/areas/list-pages.md`: new, structured like `detail-pages.md` (Scope, Behavior, Limits and errors, Related
  decisions with 0084, Not here). States the panel header (count `{n}` / `{matching} of {all}`, the bar of all
  advisories — one per advisory at its highest severity, unknown as low, regardless of the filter), the filters and
  rules moved from `web-ui.md`, the columns with the `Unknown` chip, the expand button's names and the detail's link
  rule, the pager (above 25 matches, first page after a filter or size change, unlisted sizes ignored) and the
  card layout below 960 px; G3: the card bullet adds that long values (package, image references) wrap inside the card.
- `docs/areas/web-ui.md`: as *Areas*.
- `docs/areas/README.md`: index row for *List pages*, beside *Detail pages*.
- `docs/ARCHITECTURE.md` §9: "Pages, routes and what each page shows or triggers are specified in Web UI" adds the
  list and detail page layouts ([List pages], [Detail pages]); the *Components\Common* bullet no longer says the
  vulnerability widgets are shared with the Vulnerabilities page (it uses none of them — a stale claim today).
- No changelog file; the release-notes label is set on the PR.

## Architecture check

No guarantee of `.squad/project.md` is touched: the page still reads only through `IApplicationViewService`, persists
the same state, and renders no new external link; the link rule stays in `VulnerabilityViewMapper.SanitizeHttpUrl`.

## Security considerations

- [x] No limits on parsed input; the client-sent page size is accepted only from the three options.
- [x] None: no new exception reaches the user; a load failure keeps today's fixed alert.

## Decision records

- `docs/decisions/0084-the-vulnerabilities-page-pages-its-advisories-itself-and-draws-its-own-pager.md` (Proposed)

## Out of scope / follow-ups

- The other `MudTablePager` users (`VulnerabilityFindingsTable`) keep MudBlazor's pager until their refresh issue.
- `docs/ui-concept/README.md` keeps the concept's rails: it records the concept, not today's behavior
- The other `Breakpoint.Md` tables (header hidden at 960–1280 px) and long values in the shared card layout: follow-up
  issue (G3)

## Challenge notes

Devil's Advocate, mode `plan`, for specs/feature-457-vulnerabilities-severity-bar/ (issue #457).

I checked the plan's claims against the code and they hold:
- **Rails:** the four `.dug-rail-*` rules are top-level (`src/DockerUpdateGuard/wwwroot/app.css:994-1009`). Their only users are `Vulnerabilities.razor:66` and `Vulnerabilities.razor.cs` (`GetSeverityRailClass`) and the test assertion at `VulnerabilitiesTests.cs:164`.
- **`GetSeverityColor`:** its only production caller is the page.
- **`SeverityBar`:** it adds `OtherCount` to low (`SeverityBar.razor.cs:53`) and renders nothing when the summary is empty.
- **Severity summary:** `VulnerabilityViewMapper.CreateSeveritySummary` is internal in `DockerUpdateGuard.UI` and takes enum/count pairs, so the planned formatter can reuse it.
- **Unknown severity:** `StatusToneFormatter.GetSeverityTone` gives the Low tone to anything that is not critical, high or medium (`StatusToneFormatter.cs:88-106`). `VulnerabilitySeverityChips.razor:23` already shows `Unknown` in the Low tone.
- **`SectionPanel`:** today it has only `Title`, `Meta`, `HeaderContent` and `Flush`, so the two optional fragments are a real gap and not a duplicate.
- **`PageHeader`:** it already supports title and description without an eyebrow.
- **Decision 0084:** it exists and matches the *Approach*.
- **Documents:** `web-ui.md:96-99` is the bullet the plan moves. `web-ui.md:322` ("not paged except the Vulnerabilities page") stays true. `ARCHITECTURE.md:435-438` does carry the stale "shared with the Vulnerabilities page" claim the plan fixes.
- **Need and scope:** the scope matches the issue and I found no simpler option. Fact 8 is still unverified, but the plan gives a fallback for it.

Objections:

1. minor — The native page-size `<select>` does not show the current size. Evidence: the plan (*Approach*, *Paging* and *Pager layout*) gives the native `select.dug-pager__select` only `ChangePageSize(ChangeEventArgs)` and binds no value. The pager is shown only while more than 25 advisories match. So if a user picks 50, filters down to 25 or fewer matches (the pager disappears) and then clears the filter, the select is created again showing its first option (25) while `_pageSize` is still 50. The same thing happens when an unlisted value is ignored. Why minor: the Dev can fix it without changing the plan. Instruction for the Dev: render the select with its current value (`value="@_pageSize"`, or `selected` on the matching option). Instruction for the Tester: in `VulnerabilitiesPageSizeChangeShowsFirstPageWithMoreRows`, or in a new test, assert that after picking 50 and setting then clearing a filter that hides the pager, the select's selected value is still 50 and the table shows 50 rows.
