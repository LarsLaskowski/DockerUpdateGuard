# Plan: Container actions table stays inside its panel from 961 px

Source: Issue #734
Tier: standard — the action history loses a column and a shared CSS rule changes, a visible behavior change without a security control.
Security areas touched: none

## Problem / root cause

The action history table in `src/DockerUpdateGuard/Components/Pages/RuntimeContainerDetail.razor` (panel *Container
actions*) has six columns in the browser's auto layout. Heads, status chips and unbreakable words set each column's
minimum, and their sum exceeds the panel near 961 px. Its two date cells lack the class `dug-date-column` that the
other detail tables got with #726, so they shrink until the date breaks at a hyphen. Adding the class alone widens the
table further.

## Verified facts

Measured in headless Chromium on the page's real bUnit markup inside the real `MainLayout` with its theme, with
`MudBlazor.min.css` 9.17.0, `app.css` and the shipped fonts; a classic scrollbar was reserved on the right. Longest
values: `Redeploy stack`, `Succeeded`, both dates set, requester `UI`.

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The panel gives the table 501 px at a 961 px window | 501 px with a 10 px scrollbar, 496 px with 15 px, 494 px with 17 px | confirmed |
| 2 | The table needs 654 px, 554 px since #726 | 553 px with whole dates (the issue's figure), 503 px as shipped today with broken dates; the 654 px before #726 were not measured again | confirmed |
| 3 | It fits from about 1015 px | whole dates need 553 px, 1015 px gives 550 to 555 px | confirmed |
| 4 | Dates break at a hyphen | `2026-/11-23` at 961 px, `2026-11-/23` at 1199, 1200 and 1440 px | confirmed |
| 5 | `dug-date-column` alone does not solve it | six columns 585 px; five columns still 506 px, because its 120 px include the padding | confirmed |
| 6 | From 1200 px the 120 px are too small beside a long message | 120 − 32 px padding = 88 px, a date needs 92.3 px; it broke at 1200 and 1440 px. *Published* uses the same rule | confirmed |
| 7 | The planned change fits with whole dates | 961, 1015, 1199, 1200 and 1440 px, with empty, short and 1700 character messages, 15 px and 17 px scrollbar: no overflow, no hyphen break | confirmed |
| 8 | *Recorded* of *Check history* keeps 212 px from 1200 px only with `box-sizing: border-box` in the timestamp rule | 248 px without it, 212 px with it | confirmed |
| 9 | The requester is always `UI` | `RequestedByUi` in `ContainerActionService.cs`, the only writer; the property is nullable | confirmed |
| 10 | Up to 960 px a card cell is a flex row, so a bare second element stands beside the time | `app.css`, `@media (max-width: 960px)`; screenshot: with a wrapping `div` the line stands below | confirmed |

## Acceptance criteria

- AC1: At window widths of 961, 1015, 1199, 1200 and 1440 px with a 15 px scrollbar the action history table is not
  wider than its container, and no date in *Requested* or *Completed* breaks at a hyphen, also beside a long message.
- AC2: The action history has the columns *Action*, *Status*, *Requested*, *Completed* and *Message*, in this order;
  the *Requested* cell holds one block with the time and, below it, the muted line `by {requester}`.
- AC3: Without a requester (null, empty or white space) the *Requested* cell shows the time alone.
- AC4: Exactly the *Requested* and *Completed* cells of the action history carry `dug-date-column`.
- AC5: Above 960 px a date column's minimum width is 94 px without its padding; the timestamp column keeps its 212 px
  with its padding from 1200 px.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | manual: the Reviewer, on the branch head, by rendering the page's markup in headless Chromium as under *Verified facts* | — |
| AC2 | `RuntimeContainerDetailActionHistoryShowsRequesterBelowRequestTime` | `RuntimeContainerDetailRenderTests.cs` |
| AC3 | `RuntimeContainerDetailActionHistoryWithoutRequesterShowsTimeOnly` (rows null, empty, white space) | `RuntimeContainerDetailRenderTests.cs` |
| AC4 | `RuntimeContainerDetailActionHistoryDatesCarryDateColumnClass` | `RuntimeContainerDetailRenderTests.cs` |
| AC5 | `AppStylesheetDateColumnHasMinimumWidthAbove960Pixels` (adapted), `AppStylesheetTimestampColumnKeepsPaddingInsideItsWidth` | `AppStylesheetDetailTablesTests.cs` |

- AC2 asserts the head texts and the `data-label` values, that the cell has exactly one child element, and that this
  element holds the time and a `.table-secondary` with the text `by UI`.
- The white space row of AC3 is the input only `IsNullOrWhiteSpace` rejects; the test asserts no `.table-secondary`.
- AC4 uses `DetailPageAssert.AssertCellsCarryingClass` on the panel.
- The second AC5 test asserts the timestamp rule's `box-sizing` and, with `StylesheetReader.GetLastOrder`, that it
  stands after the date column rule: both have equal specificity and *Recorded* carries both classes.

## Approach

1. `RuntimeContainerDetail.razor`, action history table: remove the head and the cell `Requested by`. *Requested* and
   *Completed* get `Class="dug-date-column"`. *Requested* wraps its content in one plain `div`: the time, then, when
   `string.IsNullOrWhiteSpace(context.RequestedBy) == false`, `<span class="table-secondary">` with
   `by {RequestedBy}`. That is the layout in the table and in the cards.
2. `app.css`, both existing blocks edited in place (no second block of a selector, `css:S4666`):
   - `.section-table .dug-date-column` (from 960.02 px): `box-sizing: content-box; min-width: 94px;`
   - `.section-table .dug-timestamp-column` (from 1200 px): `box-sizing: border-box; width: 212px;`

Effect on the other date columns: the minimum of *Published* goes from 120 to 106 px below 1200 px and to 126 px from
there; the first columns *Container* and *Recorded* stay at 120 px below 1200 px, *Container* gets 130 px from there.

Early draft PR: no

## Options considered

1. Requester under the request time, date minimum without padding (chosen).
2. Only the date column class: 585 px, the table still scrolls.
3. Completion time under the request time: two times in one cell need labels and are harder to scan.
4. Leave the requester out: hides a recorded part of the audit history.
5. Fixed layout as decision 0106: six columns still need more than the panel has.
6. Two date minimums, below and from 1200 px: another value for each cell padding.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Components/Pages/RuntimeContainerDetail.razor` | action history table |
| DockerUpdateGuard | `wwwroot/app.css` | two rules |
| DockerUpdateGuard.Tests | `RuntimeContainerDetailRenderTests.cs`, `AppStylesheetDetailTablesTests.cs` | tests above |

## Signatures (for the Dev's skeleton)

None: the change adds no API member, so the skeleton holds nothing.

## Test files

`src/Tests/DockerUpdateGuard.Tests/RuntimeContainerDetailRenderTests.cs` and
`src/Tests/DockerUpdateGuard.Tests/AppStylesheetDetailTablesTests.cs`.

Existing tests: the Tester adapts `AppStylesheetDateColumnHasMinimumWidthAbove960Pixels`, which fixes the old
`min-width: 120px`. These stay unchanged: `AppStylesheetTimestampColumnHasPreferredWidthFrom1200Pixels`,
`RuntimeContainerDetailPublishedAndRecordedCellsCarryDateColumnClass` (renders without the actions panel) and
`RuntimeContainerDetailActionHistoryMessageCarriesMessageClass`.

Files no unit test can cover: none (`app.css` is not in the coverage measure; its rules are tested as text).

## Areas

- `docs/areas/web-ui.md (+0 words)`: the action history columns; the document has 4999 of 5000 words, so the edit is
  worded to add none.
- `docs/areas/detail-pages.md (+60 words)`: *Layout* and *Related decisions*.

## Documentation updates

All for the Dev:

- `docs/areas/web-ui.md`, *Container actions section*, item 5, word-neutral because of the size limit: "Status (a
  colored chip:" becomes "Status (chip:", and "Requested, Completed (`—` while not completed), Requested by and Message"
  becomes "Requested (with `by {requester}` below), Completed (`—` while not completed) and Message".
- `docs/areas/detail-pages.md`, *Layout*: the action history of *Container actions* stays inside its panel from 961 px
  too, and the dates of all date columns break only at a space, never at a hyphen. *Related decisions*: add
  decision 0108. The hyphen sentence under *Vulnerability findings table* stays true.

`README.md`, `docs/ARCHITECTURE.md`, `docs/UNIT_TESTS.md` and `.squad/project.md`: no change. A search for
`Requested by` finds no other document that lists the columns; the repository has no changelog file.

## Architecture check

No guarantee is touched. The action run stays recorded and shown in full, requester included.

## Security considerations

The security area *Container actions* covers executing and recording actions; this change only moves a displayed value,
and Razor still encodes it.

- [x] No limits on parsed input.
- [x] No exception that reaches a user-visible text.

## Decision records

- `docs/decisions/0108-the-action-history-names-the-requester-under-the-request-time-to-fit-its-panel.md` (Proposed)
- `docs/decisions/0107-the-detail-pages-reference-tables-keep-the-auto-layout-and-break-only-their-references.md`:
  unreleased (its commit 067bbc8 is not in v1.4.0, the latest tag); its last consequence now points to 0108.

## Out of scope / follow-ups

None. The date in *First seen* of the vulnerability findings table can still break, as decision 0106 accepts.

## Challenge notes

Plan challenge, issue #734: the plan holds up, with one wrong documentation sentence.

**What I checked**

I re-ran the planned markup and CSS in headless Chromium, using a private copy of the Lead's harness.
- **Setup:** eight widths (961, 962, 1015, 1100, 1199, 1200, 1300 and 1440 px). Normal and empty messages and a message of about 1,700 characters ran with a 15 px scrollbar. Normal messages and a 1,500-character unbroken word ran with 17 px.
- **Fit:** the action history table equalled its container in every run (496 of 496 px at 961 px with a 15 px scrollbar, 494 of 494 px with 17 px). In the row I read, no date broke at a hyphen.
- **Timestamp column:** a column with both date classes measured 212 px from 1200 px, so claim 8 and the `box-sizing: border-box` in the timestamp rule are right. I tested this on a rearranged action table, not on the real *Check history*.
- **Class users:** `dug-date-column` is used only for *Published*, *Recorded* and the *Container* column in `ImageDetailView.razor`, and the plan covers all three.
- **Requester:** `ContainerActionService.cs:293` is the only production writer of `RequestedBy`, with the constant `UI`.
- **Existing tests:** `AppStylesheetTimestampColumnHasPreferredWidthFrom1200Pixels` (`AppStylesheetSharedComponentsTests.cs:884`) checks the `width` value, not the whole rule body. The added declaration does not break it.

I did not re-measure the 554 px and 654 px figures or the six-column variants. I also did not render *Published* or *Running containers* with the new minimum.

**Objections**

1. **minor** (for the Dev): do not write the planned sentence for `docs/areas/detail-pages.md`, *Layout*, that the dates of all date columns "break between date and time only, never at a hyphen".
   - **Evidence:** the first half is false. With an empty message, *Requested* and *Completed* render as `2026-11-23 21:27 /UTC` at 1100 px and at 1200 px, so the break falls before `UTC`.
   - **Replacement:** "the dates of all date columns break only at a space, never at a hyphen".
   - **Why minor:** only the documentation wording is wrong. The build and the acceptance criteria are unaffected, because AC1 speaks only of the hyphen.
