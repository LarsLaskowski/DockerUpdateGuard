# Plan: Findings table controls below 44 px

Source: Issue #660
Tier: standard — the findings table changes its visible paging behavior (a different pager, first page after a filter change) and gets a new shared component; no security control is touched.
Security areas touched: none

## Problem / root cause

`src/DockerUpdateGuard/Components/Common/VulnerabilityFindingsTable.razor` renders two `MudSwitch` controls (lines
20–27) and MudBlazor's `MudTablePager` (lines 84–90). No project rule reaches either:

- The 44 px rule of #637 is `.mud-button-root.mud-button { min-height: 44px; }` (`wwwroot/app.css` line 344); a
  switch is a `label.mud-switch` whose 58 × 38 px switch span and its text make a 38 px high hit area (MudBlazor 9.14.0
  `.mud-switch-span { height: 38px }`, the label `inline-flex` with `align-items: center`).
- The 44 × 44 px rule for icon buttons (`.section-table .mud-table-body .mud-icon-button, .dug-icon-button`, line 851)
  stops at the table body; `MudTablePager` renders in `div.mud-table-pagination` beside the table. Its buttons are
  MudBlazor's medium icon buttons (48 × 48 px from MudBlazor's own CSS), so the issue's size claim holds for the
  switches only — but the pager carries a related defect: its end buttons get the native `disabled` attribute, which
  loses the focus of a keyboard user exactly as decision 0091 fixed on the Vulnerabilities page; its range reads
  `1-25 of 30` (hyphen) and it shows four buttons.

Related defect found on the way: the table relies on MudTable's paging, which does not promise a first page after a
filter change (decision 0084, *Context*); with the table's own paging the plan makes it a rule (AC4).

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The findings table uses `MudTablePager` and two `MudSwitch` (`Show resolved`, `Fix available`) | `VulnerabilityFindingsTable.razor` lines 20–27, 88 | confirmed |
| 2 | No project rule sizes `.mud-switch` or the pager's buttons | `grep` of `app.css`: only `.mud-switch-button .mud-switch-thumb-*` (box-shadow) and the body/`dug-icon-button` rule at line 851 | confirmed |
| 3 | A switch renders as `label.mud-switch` wrapping `input[role=switch]` and a text span, so the label is the hit area | bUnit probe in a scratch worktree (removed): rendered markup of the table with 40 findings | confirmed |
| 4 | The switch hit area is 38 px high | MudBlazor 9.14.0 `MudBlazor.min.css`: `.mud-switch-span{height:38px}`, `.mud-switch{display:inline-flex;align-items:center}`; text line 0.875rem body; computed from that CSS, not measured in a browser | confirmed |
| 5 | `MudTablePager` renders four medium icon buttons (`First page`, `Previous page`, `Next page`, `Last page`), the ends with native `disabled`, and the range `1-25 of 30` | same probe: `button.mud-icon-button` without `mud-icon-button-size-small`, `disabled` on first/previous on page 1, `mud-table-page-number-information` text | confirmed |
| 6 | Those buttons are 48 × 48 px | MudBlazor CSS: `.mud-icon-button{padding:12px}`, `.mud-icon-size-medium{font-size:1.5rem}`; computed from that CSS, no criterion rests on it | confirmed |
| 7 | The Vulnerabilities pager is markup of the page itself (`div.dug-pager`, select, range, two `dug-icon-button dug-pager__button`) with handlers in `Vulnerabilities.razor.cs` lines 204–255 | `Vulnerabilities.razor` lines 146–172 | confirmed |
| 8 | `.dug-icon-button` is 44 × 44 px and `.dug-pager__select` 44 px high | `app.css` lines 851–856, 976–984; pinned by `AppStylesheetVulnerabilitiesButtonsAreFortyFourPixels` | confirmed |
| 9 | The findings table sits directly in a flush `SectionPanel` on both detail pages, so the `.dug-pager` exceptions of `.dug-panel--flush` apply to it | `RuntimeContainerDetail.razor` line 300, `ImageDetailView.razor` line 144; `app.css` lines 795–801 | confirmed |
| 10 | A rescan reloads the detail and hands the table a new findings list | `HandleRescannedAsync` in `RuntimeContainerDetail.razor.cs` line 208, `MyImageDetail`/`ObservedImageDetail` line 97 | confirmed |
| 11 | Decisions 0084 and 0091 are unreleased | `git tag --contains` of their adding commits: none | confirmed |
| 12 | No test asserts `MudTablePager` markup or calls the Vulnerabilities paging handlers by reflection | `grep` of `src/Tests` | confirmed |

## Acceptance criteria

- AC1: With more than 25 findings matching the filter, the findings table shows below the table the pager of the
  Vulnerabilities page: `Rows per page` with a select of 25, 50 and 100, the range with an en dash (`1–25 of 30`) and
  exactly two buttons named `Previous page` and `Next page` with the classes `dug-icon-button dug-pager__button`; no
  `.mud-table-pagination` element is rendered. With 25 or fewer matches no pager is rendered.
- AC2: On the first page `Previous page`, on the last page `Next page` carries `aria-disabled="true"` and no `disabled`
  attribute (the other button `aria-disabled="false"`); activating it leaves the range unchanged.
- AC3: `Next page` shows the next rows and the range `26–30 of 30`, `Previous page` the first page again; the table
  renders only the rows of the shown page. Choosing 50 shows the first page with up to 50 rows; a size other than 25,
  50 or 100 sent by the client is ignored.
- AC4: A change of the filter text, of `Show resolved` or of `Fix available` while a later page is shown shows the
  first page; a new findings list handed to the table (a rescan) shows the first page; the same list handed again
  (a parent re-render) keeps the shown page.
- AC5: `app.css` gives `.mud-switch` a `min-height` of `44px`, and each switch of the findings table renders as a
  `label.mud-switch` that contains its `input[role=switch]` and its label text.
- AC6: The Vulnerabilities page's pager renders and behaves as before (its existing render tests pass unchanged).

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `VulnerabilityFindingsTablePagingShownAboveTwentyFiveMatchesWithTwoNamedButtons`, `VulnerabilityFindingsTablePagingHiddenAtTwentyFiveMatches` | `src/Tests/DockerUpdateGuard.Tests/VulnerabilityFindingsTablePagingTests.cs` |
| AC2 | `VulnerabilityFindingsTablePagingFirstPageMarksPreviousUnavailable`, `VulnerabilityFindingsTablePagingLastPageMarksNextUnavailable`, `VulnerabilityFindingsTablePagingUnavailableButtonChangesNothing` | `src/Tests/DockerUpdateGuard.Tests/VulnerabilityFindingsTablePagingTests.cs` |
| AC3 | `VulnerabilityFindingsTablePagingNextPageShowsRemainingRows`, `VulnerabilityFindingsTablePagingPageSizeChangeShowsFirstPageWithMoreRows`, `VulnerabilityFindingsTablePagingUnlistedPageSizeIsIgnored` | `src/Tests/DockerUpdateGuard.Tests/VulnerabilityFindingsTablePagingTests.cs` |
| AC4 | `VulnerabilityFindingsTablePagingFilterChangeOnLaterPageShowsFirstPage` (data rows: text, `Show resolved`, `Fix available`), `VulnerabilityFindingsTablePagingNewFindingsShowFirstPage`, `VulnerabilityFindingsTablePagingSameFindingsKeepPage` | `src/Tests/DockerUpdateGuard.Tests/VulnerabilityFindingsTablePagingTests.cs` |
| AC5 | `AppStylesheetSwitchIsAtLeastControlHeight`; `VulnerabilityFindingsTableSwitchLabelWrapsInputAndText` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs`; `src/Tests/DockerUpdateGuard.Tests/VulnerabilityFindingsTableTests.cs` |
| AC6 | the existing `VulnerabilitiesPager*`, `VulnerabilitiesNextPageShowsRemainingRows`, `Vulnerabilities*ShowsFirstPage`, `VulnerabilitiesPageSize*`, `VulnerabilitiesUnlistedPageSizeIsIgnored` and `VulnerabilitiesEmptyFilterShowsNoMatchText`, unchanged | `src/Tests/DockerUpdateGuard.Tests/VulnerabilitiesRenderTests.cs`, `VulnerabilitiesTests.cs` |

The AC4 filter-switch rows set the switch through its rendered `input[role=switch]` (`Change(true)`), not by
reflection, so `@bind-Value:after` runs. AC1–AC4 and AC5's stylesheet test fail on the current code; AC5's markup test pins the MudBlazor markup the rule rests
on, cannot fail yet and is deferred to step 6.

## Approach

1. **Shared pager.** Move the pager markup of `Vulnerabilities.razor` (lines 146–172, `div.dug-pager` to its end)
   unchanged into a new component `Components/Common/TablePager.razor`, rendered only when `ItemCount` is greater than
   the smallest page size. Its handlers (code-behind) keep today's rules and return the callback's `Task` directly (no
   `await`, so no CA2007): previous invokes `PageIndexChanged` with `PageIndex - 1` only when `PageIndex > 0`; next
   with `PageIndex + 1` only when `TablePagingFormatter.IsLastPage` is false; the select invokes `PageSizeChanged`
   only for a parsed value in `PageSizeOptions`. Resetting to the first page after a size change is the host's
   `@bind-PageSize:after`, so each handler invokes one callback.
2. **Shared paging helpers** in `UI/TablePagingFormatter.cs`: `PageSizeOptions` (25, 50, 100, replacing
   `Vulnerabilities._pageSizeOptions`) and `GetPageItems`, the slice both hosts use (replacing
   `Vulnerabilities.GetPageItems`).
3. **Vulnerabilities page.** Replace the pager markup by `<TablePager ItemCount="filteredItems.Count"
   @bind-PageIndex="_pageIndex" @bind-PageSize="_pageSize" @bind-PageSize:after="ShowFirstPage" />`; delete
   `ShowPreviousPage`, `ShowNextPage`, `ChangePageSize`, `GetPageItems` and `_pageSizeOptions`; `_pageSize` starts at
   `TablePagingFormatter.PageSizeOptions[0]`. The rendered markup stays identical (AC6).
4. **Findings table.** Fields `_pageIndex`, `_pageSize` (first option) and `_pagedFindings` (the list the page index
   belongs to); `OnParametersSet` sets `_pageIndex = 0` and stores `Findings` when `ReferenceEquals(Findings,
   _pagedFindings)` is false; private `ShowFirstPage()`. The text field and both switches get
   `@bind-Value:after="ShowFirstPage"`. `MudTable` gets the rows of `TablePagingFormatter.GetPageItems(filteredFindings,
   _pageIndex, _pageSize)`, loses `RowsPerPage` and `PagerContent`, and is followed by the `TablePager` line of step 3
   with `filteredFindings.Count`. `NoRecordsContent` stays.
5. **Switch rule.** In `app.css`, beside the switch thumb rule (line 363): `.mud-switch { min-height: 44px; }`.
6. **Image build check** (`.squad/stack.md`): a `.razor` file and a static web asset change; the Dev runs it after
   the documentation updates, before step 7.

Layout: the pager's markup, position (directly after the table, right-aligned below a hairline) and texts are the
Vulnerabilities page's, unchanged; no new user-visible text.

Early draft PR: no

## Options considered

1. **Shared pager component used by both tables (chosen)** — fixes the 44 px, the end-button focus (0091) and the
   en dash at once with one pager; costs a new component.
2. **Keep `MudTablePager`, add 44 px rules for `.mud-table-pagination .mud-icon-button`** — smallest diff, but the
   buttons are already 48 px, so it pins only MudBlazor's markup; the native `disabled` keeps losing the focus, four
   buttons and the hyphen stay (decision 0084, option 2, rejected the same restyling). The issue names both ways.
3. **Copy the pager markup and handlers into the findings table** — no component, but two copies that drift and that
   the quality gate's duplication condition reports.

Switches: one option — one stylesheet rule on the hit-area element; no other control is asked for.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Components/Common/TablePager.razor`, `.razor.cs` | new |
| DockerUpdateGuard | `UI/TablePagingFormatter.cs` | `PageSizeOptions`, `GetPageItems` added |
| DockerUpdateGuard | `Components/Pages/Vulnerabilities.razor`, `.razor.cs` | pager replaced by `TablePager`, handlers removed |
| DockerUpdateGuard | `Components/Common/VulnerabilityFindingsTable.razor`, `.razor.cs` | own paging, `TablePager`, first page on change |
| DockerUpdateGuard | `wwwroot/app.css` | `.mud-switch` rule |

## Signatures (for the Dev's skeleton)

`TablePager` (`Components/Common/TablePager.razor.cs`):

- `public partial class TablePager`
- `[Parameter] public int PageIndex { get; set; }`
- `[Parameter] public EventCallback<int> PageIndexChanged { get; set; }`
- `[Parameter] public int PageSize { get; set; }`
- `[Parameter] public EventCallback<int> PageSizeChanged { get; set; }`
- `[Parameter] public int ItemCount { get; set; }`

Its private handlers `ShowPreviousPageAsync()`, `ShowNextPageAsync()` and `ChangePageSizeAsync(ChangeEventArgs args)`
return `Task` (*Approach* 1).

`TablePagingFormatter`:

- `public static IReadOnlyList<int> PageSizeOptions { get; } = [25, 50, 100];`
- `public static List<T> GetPageItems<T>(IReadOnlyList<T> items, int pageIndex, int pageSize)`

`VulnerabilityFindingsTable`: `protected override void OnParametersSet()`; the fields and `ShowFirstPage` are private
(*Approach* 4).

Deleted: `Vulnerabilities.ShowPreviousPage`, `Vulnerabilities.ShowNextPage`, `Vulnerabilities.ChangePageSize`,
`Vulnerabilities.GetPageItems` and the field `Vulnerabilities._pageSizeOptions`.

The skeleton holds the component with its parameters and an empty markup; the Tester's AC1–AC4 tests fail on it.

## Test files

- `src/Tests/DockerUpdateGuard.Tests/VulnerabilityFindingsTablePagingTests.cs` (new)
- `src/Tests/DockerUpdateGuard.Tests/VulnerabilityFindingsTableTests.cs`
- `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs`
- In the coverage pass, `TablePagingFormatterTests.cs` covers `GetPageItems` and `PageSizeOptions`.

Existing test code that calls a changed signature: none — the existing reflection helpers of
`VulnerabilityFindingsTableTests` (`_searchText`, `_showResolved`, `_onlyFixable`, `GetFilteredFindings`) keep their
names; the Vulnerabilities tests use only markup.

Files of the change no unit test can cover: none.

## Areas

- `docs/areas/detail-pages.md` (2359 words, +80 words): a subsection *Vulnerability findings table* under *Behavior*
  (filter field, the two switches when they apply, the pager of [List pages](list-pages.md#paging) above 25 matches,
  first page after a filter change or a rescan) and the 0099 link under *Related decisions*.
- `docs/areas/list-pages.md` (2398 words, +15 words): *Paging* says the detail pages' findings table uses the same
  pager; 0099 under *Related decisions*.
- `docs/areas/web-ui.md` (4929 words, −12 words): line 64 "Every button, field and select" becomes "Every button,
  field, select and switch"; the sentence "The vulnerability findings table of the detail pages keeps MudBlazor's own
  pager and switches." is deleted. It shrinks, so no split.

## Documentation updates

All by the Dev, against the code as built:

- the three area documents of *Areas*;
- `docs/ARCHITECTURE.md`, the `Components\Common` list (line 447 on): add "the table pager shared by the
  Vulnerabilities page and the vulnerability findings table ([decision 0099](decisions/0099-the-vulnerability-findings-table-pages-with-the-vulnerabilities-pages-pager.md))".

Sweep: `grep -n -i "pager\|MudTablePager\|44 px\|switch"` over `docs/areas/` and `docs/ARCHITECTURE.md` — hits are
`web-ui.md` line 64–68, `list-pages.md` *Paging* and line 169 (still true), `layout-navigation.md` line 23 (header
toggle, unaffected); no other. PR template: Blazor component added and modified — tests named above. No changelog
in the repository.

## Architecture check

No guarantee of `.squad/project.md` is touched; layering stays (UI only). The new component joins `Components\Common`
as named in *Documentation updates*.

## Security considerations

- [x] No limits on parsed input; the page size the client sends is accepted only from the offered list (unchanged).
- [x] None: no exception reaches a user-visible message.

## Decision records

- `docs/decisions/0099-the-vulnerability-findings-table-pages-with-the-vulnerabilities-pages-pager.md` (Proposed, indexed)
- `docs/decisions/0084-…` (unreleased, edited in place): its first consequence now points at 0099 instead of saying
  other tables keep `MudTablePager`.

## Out of scope / follow-ups

None.

## Challenge notes

Devil's Advocate, plan mode, issue #660 (`specs/issue-660/plan.md`, `docs/decisions/0099-the-vulnerability-findings-table-pages-with-the-vulnerabilities-pages-pager.md`)

The plan holds up apart from one minor wording gap. I checked these claims against the code:

- **Facts 1 and 5.** `VulnerabilityFindingsTable.razor` has `MudSwitch` at lines 23 and 27 and `MudTablePager` at line 88. This is the only `MudTablePager`, `RowsPerPage` or `PagerContent` left in `src/DockerUpdateGuard`, so the first consequence of 0099 ("No table … uses `MudTablePager` any more") will be true once the plan is built.
- **Fact 4 (38 px switch).** The MudBlazor 9.14.0 `MudBlazor.min.css` in the NuGet cache gives a medium `.mud-switch-span` 38 px height and makes `.mud-switch` `inline-flex; align-items:center`. Nothing in `app.css` sizes `.mud-switch` (only the thumb rule at lines 363–365). So `.mud-switch { min-height: 44px }` is the right element, and the findings table's two switches are the only `MudSwitch` controls in the app, so the global rule reaches nothing else.
- **Facts 7 and 8 (pager to move).** `Vulnerabilities.razor` lines 146–172 and `Vulnerabilities.razor.cs` lines 203–255 match the plan. Step 1's handler rules reproduce today's `ShowPreviousPage`, `ShowNextPage` and `ChangePageSize`. `ShowNextPage` recounts with `GetFilteredItems().Count`, while `TablePager` would use `ItemCount` from the last render, which gives the same result. `ShowFirstPage` exists at line 216 for `@bind-PageSize:after`.
- **Existing tests.** No test under `src/Tests` refers to `GetPageItems`, `_pageSizeOptions`, `ShowNextPage`, `ChangePageSize`, `_pageIndex` or the MudTablePager markup, so the "no changed signature" claim holds.
- **Fact 9.** `.dug-panel--flush` excludes `.dug-pager` (`app.css` lines 795 and 799). A component adds no wrapper element, so the `div.dug-pager` sits directly in the panel body as it does on the Vulnerabilities page.
- **AC4 (reset only on a new list).** `RuntimeContainerDetail.razor` line 301 passes `_detail.VulnerabilityFindings` and `ImageDetailView.razor` line 145 passes `Detail.VulnerabilityFindings`. Both are stable references, so an ordinary `StateHasChanged` keeps the shown page.
- **Need.** The issue's expected result names moving to the page's own pager, and the plan picks the option that also brings in decision 0091's end-button behaviour, which matches the issue.

**Objection 1 (minor): the reset trigger is described too narrowly.** The plan (fact 10, AC4, the *Areas* text "first page after a filter change or a rescan") and the second consequence of 0099 name only a rescan as handing the table a new list. But on the container detail page every `LoadAsync()` assigns a fresh detail object:
- `DetailLoadState.Found` (`Components/DetailLoadState.cs` lines 65–76) returns the newly loaded detail.
- `RuntimeContainerDetail.razor.cs` calls `LoadAsync` after saving a tag selection (line 263), clearing it (line 302) and running a container action (line 491).

So with `ReferenceEquals`, each of these also sends the findings table back to the first page. The page reset is acceptable behaviour, but the record and the area document would state it wrongly. What to do: the Dev writes in `docs/areas/detail-pages.md`, and the Lead in 0099's consequence, "any reload of the detail page's data (a rescan, a tag selection or a container action)", not "a rescan" alone. The filter text and switches keep their values. Rank: minor, because only the documentation wording changes and the code and tests stay as planned.
