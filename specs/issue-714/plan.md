# Plan: Long package names wrap in the vulnerability findings table

Source: Issue #714
Tier: standard — the table's column layout above 960 px changes on three detail pages, and no security control is touched
Security areas touched: none

## Problem / root cause

`VulnerabilityFindingsTable.razor:31` renders a `MudTable` with the class `section-table` only. Above 960 px such a
table uses the browser's auto layout, and `app.css` sets `overflow-wrap: anywhere` on its cells only in the card
context (`@media (max-width: 960px)`, `app.css:1455`). The longest unbreakable word is therefore each column's minimum
width, and the package path alone claims 489 px, so the table outgrows `.mud-table-container`, which scrolls.

## Verified facts

Measured in Chromium with the shipped `app.css`, its Inter font and MudBlazor 9.16.0's stylesheet on a static page of
the detail layout, with a classic 15 px scrollbar deducted.

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The table overflows at a 1280 px window | table 953 px in 855 px (issue: 918 in 830, other sample row) | confirmed |
| 2 | It overflows at wide windows too | 953 px in 934 px at 1440 px and 1920 px; 953 px in 536 px at 961 px | confirmed |
| 3 | Both image detail pages and the container detail page share the table | `ImageDetailView.razor:151`, `RuntimeContainerDetail.razor:301` | confirmed |
| 4 | `overflow-wrap: anywhere` with auto layout is no fix | the head `Package` and the version `3.0.15` break inside the word even at 1440 px beside a long title | confirmed |
| 5 | Widths needed without padding | date 90.8 px (in *Status* 84.3 px), chip `Unknown` 70.9 px, `Resolved` 69.3 px, heads `Advisory` 55.6 px, `Package` 53.5 px, `Version` 47.1 px | confirmed |
| 6 | With 16 px cell padding these do not fit a 961 px window | they need about 590 px of 536 px | confirmed |
| 7 | The rules of *Approach* hold | no overflow, no broken head, chip or date at 961, 1024, 1199, 1200, 1280 and 1440 px; at 940 px the cards show | confirmed |
| 8 | No stylesheet test counts or forbids the new rules | `AppStylesheet*Tests` select by exact selectors or list table classes (read, not run) | confirmed |

## Acceptance criteria

- AC1: Above 960 px the findings table has a fixed layout and the width of its panel, so it never scrolls
  horizontally, and each of its cells, heads included, breaks a word anywhere when it has no other break opportunity.
- AC2: Above 960 px the columns *Severity*, *Fixed version*, *First seen* and *Status* have the widths of *Approach*
  for windows below 1200 px and from 1200 px, with 6 px horizontal cell padding below 1200 px (the outer 20 px stay).
  *Advisory* and *Package* have no width and share the rest. No head word, chip or date breaks.
- AC3: The findings table and the heads of the four sized columns carry the classes those rules select.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `AppStylesheetVulnerabilityFindingsTableStaysInsidePanelAbove960Px`, `AppStylesheetVulnerabilityFindingsTableCellsBreakWordsAnywhere` | `AppStylesheetVulnerabilityFindingsTableTests.cs` |
| AC2 | `AppStylesheetVulnerabilityFindingsTableColumnWidthsMatchWindowWidth` (data rows: context, column, width; also that no other column has a width and no width stands in another context), `AppStylesheetVulnerabilityFindingsTableNarrowPaddingKeepsOuterPadding` (6 px `padding-inline` only below 1200 px; `StylesheetReader.Overrides`: it beats the base cell and head padding and loses to the first- and last-child padding) | `AppStylesheetVulnerabilityFindingsTableTests.cs` |
| AC3 | `VulnerabilityFindingsTableSizedHeadsCarryColumnClasses` | `VulnerabilityFindingsTableTests.cs` |

All of them fail on the current code. The rendered effect is fact 7; the Dev renders the shipped rules once more
(*Approach*).

## Approach

Early draft PR: no

1. `VulnerabilityFindingsTable.razor`: `Class="section-table vulnerability-findings-table"`, and on the `MudTh` of
   the sized columns `Class="vulnerability-findings-table__severity"`, `…__fixed-version`, `…__first-seen` and
   `…__status`. Heads only: a fixed layout takes its widths from the first row.
2. `app.css`, one block directly after the `@media (min-width: 960.02px)` block of the `.section-table` edge padding
   (line 1385). It must follow the base cell padding, which has the same specificity:

```css
.vulnerability-findings-table .mud-table-cell {
    overflow-wrap: anywhere;
}

@media (min-width: 960.02px) {
    .vulnerability-findings-table .mud-table-root {
        table-layout: fixed;
        width: 100%;
    }

    .vulnerability-findings-table .vulnerability-findings-table__severity {
        width: 104px;
    }

    .vulnerability-findings-table .vulnerability-findings-table__fixed-version {
        width: 15%;
    }

    .vulnerability-findings-table .vulnerability-findings-table__first-seen {
        width: 124px;
    }

    .vulnerability-findings-table .vulnerability-findings-table__status {
        width: 122px;
    }
}

@media (min-width: 960.02px) and (max-width: 1199.98px) {
    .vulnerability-findings-table .mud-table-head .mud-table-cell,
    .vulnerability-findings-table .mud-table-body .mud-table-cell {
        padding-inline: 6px;
    }
}
```

   The second media block also sets the four widths, with the same selectors: severity 84 px, fixed version 11.5 %,
   first seen 104 px, status 112 px.

The chips already stay on one line (`.dug-chip`, `white-space: nowrap`); a date keeps `yyyy-MM-dd` on one line and the
time on the next. Up to 960 px the cards stay as they are: their cells already break anywhere.

Real check by the Dev after the edit: render the table with the shipped `app.css` in the installed Chromium at 961,
1199, 1200 and 1280 px with a long package, a `Resolved` and an `Unknown` row, and report the table and container
widths and any broken head, chip or date.

## Options considered

- **Auto layout with `overflow-wrap: anywhere`** (all cells, or the text columns only): the smallest change, but heads
  and short versions break inside words beside a long title (fact 4).
- **The list tables' percentage shares and 16 px padding** (decision 0088): one pattern, but the fixed values do not
  fit at 961 px (fact 6), and percentages give them needless room on wide windows.
- **Fixed layout, pixel widths for the fixed values, tighter padding below 1200 px (chosen)**: record 0106.
- **Cards up to 1199 px**: no tight tier, but the breakpoint is shared by every table and deliberate (`Breakpoint.Sm`).

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| `DockerUpdateGuard` | `Components/Common/VulnerabilityFindingsTable.razor` | classes on the table and four heads |
| `DockerUpdateGuard` | `wwwroot/app.css` | the rules above |

## Signatures (for the Dev's skeleton)

None: the change adds no API, so there is no skeleton.

## Test files

- New: `src/Tests/DockerUpdateGuard.Tests/AppStylesheetVulnerabilityFindingsTableTests.cs` (reads through
  `StylesheetReader`).
- Extended: `src/Tests/DockerUpdateGuard.Tests/VulnerabilityFindingsTableTests.cs`.

Existing call sites: none. Files no unit test can cover: none (the stylesheet is no coverage input; its rules are
tested as text).

## Areas

- `docs/areas/detail-pages.md (+110 words)`, 2677 words now: *Vulnerability findings table* gets the layout above
  960 px (fixed, never wider than its panel; text breaks anywhere; the widths of both tiers, the 6 px padding, and that
  heads, chips and dates never break from 961 px), and *Related decisions* gets record 0106.

## Documentation updates

- `docs/areas/detail-pages.md` as above, by the Dev. `docs/areas/list-pages.md` lists only the five list tables as
  fixed-layout and stays true; `docs/ARCHITECTURE.md` and `README.md` state nothing about it. There is no changelog.

## Architecture check

No guarantee of `docs/ARCHITECTURE.md` is touched; layout stays in the shared stylesheet.

## Security considerations

- [x] Limits on parsed input: no limits.
- [x] Exceptions that reach a user-visible message: none.

## Decision records

- `docs/decisions/0106-the-vulnerability-findings-table-sizes-its-fixed-values-in-pixels.md` (Proposed)

## Out of scope / follow-ups

- Other auto-layout tables of the detail pages have the same defect with long image references: *Base image chain*
  and *Running containers* measure 712 px and 704 px in 536 px at a 961 px window and fit at 1280 px. Linked issue,
  title and body in the Lead's result.

## Challenge notes

The plan holds up: no major objection. I checked it by rendering a static page and by running tests in a scratch copy. No repository file was changed.

**What I checked**
- **Root cause and fix:** I rendered the shipped `app.css`, Inter and MudBlazor 9.16.0's stylesheet in Chromium, before and after the plan's rules, with a 15 px scrollbar.
  - Before: the table is 958 px wide at every width measured. That compares with 536 px at a 961 px window, 855 px at 1280 px, and 934 px at 1440 and 1920 px.
  - After: table width equals container width at 961, 1024, 1199, 1200, 1280, 1440 and 1920 px. No head, chip or date breaks, and no chip leaves its cell.
  - The 6 px padding takes effect over both the base rule and MudBlazor's dense rule.
- **Existing tests (fact 8, which the Lead read but did not run):** with the plan's CSS and Razor classes applied, all 659 tests matching `AppStylesheet`, `Findings` or `Detail` pass.
- **Call sites (fact 3):** confirmed. The only two are `ImageDetailView.razor:151` and `RuntimeContainerDetail.razor:301`.

**Minor objections (as instructions)**

1. **minor, Dev: change the Razor classes and `app.css` together.** With the CSS alone, `AppStylesheetEveryStyledClassIsUsedByTheApplication` (`AppStylesheetTests.cs:360`) fails and lists the five new classes. Fact 8 says no stylesheet test forbids the new rules, which is only true once the classes are in the Razor file. The class names must therefore be exactly the same in both files.

2. **minor, Dev and Tester: use `NotSet`, not `Unknown`, as the severity value in the real check, and add `Critical` and `Medium`.** `Unknown` cannot appear in this table: `VulnerabilityViewMapper.cs` maps `entity.Severity.ToString()`, and the enum in `src/DockerUpdateGuard.Data/Entities/VulnerabilitySeverity.cs` has only `NotSet`, `Low`, `Medium`, `High` and `Critical`. The planned widths can stay, because they held the `Unknown` and `Critical` chips in my render. Do not name `Unknown` as a severity value of this table in `docs/areas/detail-pages.md`.

3. **minor, Dev: the text columns get narrower when the window crosses 1200 px, so state this in the area text and do not claim they grow steadily.** *Advisory* and *Package* are 193 px each at 1199 px, 154 px at 1200 px, and reach 188 px again only at 1280 px. As a result `CVE-2026-12345` stays on one line at 1199 px, wraps at its hyphen at 1200 and 1220 px, and is whole again at 1240 px. It stays readable and AC2 allows it, so no width has to change. Include the advisory id in the 1199 and 1200 px check.

4. **minor, Lead or orchestrator: add the *Update findings* table to the follow-up issue.** The plan names only *Base image chain* and *Running containers*. `UpdateFindingsTable.razor:9` has the same auto layout, and its *Recommended* cell prints a full image reference with no word breaking. With `ghcr.io/example-organisation/platform-services/notification-worker:2.14.3` and two tag chips it measures 514 px in 496 px at a 961 px window, and fits from 1024 px. I approximated the chip markup, so measure it again for the issue. This stays out of scope here, since #714 names only the vulnerability findings table.
