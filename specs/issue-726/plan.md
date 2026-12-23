# Plan: Wrap long image references in the tables of the detail pages

Source: Issue #726
Tier: standard — the change alters the layout behavior of several tables (component markup and stylesheet) and touches no security control.
Security areas touched: none

## Problem / root cause

Above 960 px the four tables with only the class `section-table` that show references (`BaseImageChainTable.razor`,
`UpdateFindingsTable.razor`, *Running containers* in `ImageDetailView.razor`, *Available tag candidates* in
`RuntimeContainerDetail.razor`) use auto layout, and `app.css` lets their cells break anywhere only in the card query
(`@media (max-width: 960px)`). Auto layout never makes a column narrower than its longest unbreakable word, so a reference
holds its column open. In *Update findings* the chips stand in a `MudStack` row without wrapping, so the column is as wide
as all chips together: a second cause the issue does not name, and the larger one.

## Verified facts

Measured in Chromium on static pages: markup rendered by the real components (bUnit), MudBlazor 9.17.0 and the app's theme
variables, the shipped `app.css` and fonts, a classic 15 px scrollbar. "Prototype" is exactly the change in *Approach*.

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | At 961 px the chain and containers tables are wider than their panel | 1160 px (long reference in both reference columns) and 829 px in 501 px. The issue's 712/704 in 536 used other content and a wider container | confirmed |
| 2 | At 1280 px the same reference fits | Refuted: the chain needs 1160 px in 820 (also over at 1440, 894 px) with a long source; the containers table 829 in 820 | refuted |
| 3 | *Update findings* with the issue's reference and two chips is too wide at 961 px and fits from 1024 px | 537 px in 501 with the real chip markup; 564 in 564 at 1024 | confirmed |
| 4 | Many chips widen it at every width | Ten candidates: 2313 px in 894 at 1440. Up to 50 are kept (`MaxCandidateCount`, `UpdateDetectionService.cs`; `MaxAvailableTagCandidates`, `TagCandidateViewHelper.cs`) | confirmed |
| 5 | Tag candidates table is affected | 732 px in 501 at 961 with a long tag; with breakable tags alone still 503 (chip `Recommended`, button `Select`) | confirmed |
| 6 | Containers table of a Docker instance is affected | Fits (845 of 845 at 961: no *Details* column); only an unbroken tag of more than about 55 characters, such as a hash, could widen it | refuted |
| 7 | *Scan history* and *Check history* fit | 501 of 501 at 961; the date in *Recorded* breaks at its hyphen at 961 and 1024 | confirmed |
| 8 | The *Container actions* table fits | Refuted: 654 px in 501 at 961, 554 with the tighter padding; no reference is involved (follow-up A) | refuted |
| 9 | A date is 92.3 px wide | `2026-11-23` at 14 px with MudBlazor's body letter spacing; with 26 px padding (first column) 118.3 px, with 32 px 124.3 px | confirmed |
| 10 | The prototype keeps the four tables inside their panel | Table width = panel width at 961, 1024, 1199, 1200 and 1280 px with one and ten candidates, short and long names; no head, chip, button or date breaks. With a finding of type `Tag recommendation` (its word needs 140 px) the longest whole chip at 961 px has about 19 characters | confirmed |
| 11 | The prototype breaks no existing test | Full `DockerUpdateGuard.Tests` run: 3554 of 3555 passed; the one failure came from adding the class to the selector list of the message rule, which the plan avoids | confirmed |

## Acceptance criteria

- AC1: The cells *Base image* and *Source* (base image chain), *Container* and *Image* (running containers),
  *Recommended* (update findings), *Tag* (tag candidates) and *Container* (Docker Instance detail) carry the class
  `dug-reference-text`; no head and no other cell of these tables carries it, so heads, chips and instance names keep
  their column open.
- AC2: The stylesheet lets `.dug-reference-text` break anywhere at every width, in one rule outside any media query.
- AC3: The chips of *Tag candidates* in the update findings table wrap onto further lines, each chip whole.
- AC4: From 960.02 px to 1199.98 px the head and body cells of every table in the main column of a detail page have 6 px
  horizontal padding; the first and last column keep their outer 20 px; from 1200 px the padding is unchanged.
- AC5: Above 960 px only, a cell with the class `dug-date-column` is at least 120 px wide in a section table;
  *Container* (running containers), *Published* (tag candidates) and *Recorded* (check history) carry it, and
  *Recorded* keeps `dug-timestamp-column`.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `BaseImageChainTableOnlyReferenceCellsCarryReferenceClass` | `BaseImageChainTableTests.cs` |
| AC1 | `UpdateFindingsTableOnlyRecommendedCellCarriesReferenceClass` | `UpdateFindingsTableTests.cs` |
| AC1 | `MyImageDetailContainersTableOnlyContainerAndImageCarryReferenceClass` | `MyImageDetailRenderTests.cs` |
| AC1 | `RuntimeContainerDetailCandidatesTableOnlyTagCarriesReferenceClass` | `RuntimeContainerDetailRenderTests.cs` |
| AC1 | `DockerInstanceDetailContainersTableOnlyContainerCarriesReferenceClass` | `DockerInstanceDetailRenderTests.cs` |
| AC2 | `AppStylesheetReferenceTextBreaksAnywhereAtEveryWidth` | `AppStylesheetDetailTablesTests.cs` |
| AC3 | `UpdateFindingsTableTagCandidatesWrapOntoFurtherLines` (the element around the chips has `flex-wrap`) | `UpdateFindingsTableTests.cs` |
| AC4 | `AppStylesheetDetailTablesNarrowPaddingKeepsOuterPadding` (rows `head`, `body`; `StylesheetReader.Overrides` against the base padding and both outer-padding rules) | `AppStylesheetDetailTablesTests.cs` |
| AC5 | `AppStylesheetDateColumnHasMinimumWidthAbove960Pixels` (one rule only) | `AppStylesheetDetailTablesTests.cs` |
| AC5 | `MyImageDetailContainerCellCarriesDateColumnClass` | `MyImageDetailRenderTests.cs` |
| AC5 | `RuntimeContainerDetailPublishedAndRecordedCellsCarryDateColumnClass` | `RuntimeContainerDetailRenderTests.cs` |

The class tests compare the `data-label` values of all cells carrying the class with the expected list, so a class too
many fails like a missing one.

## Approach

Exactly the prototype of facts 10 and 11; a deviation in the CSS needs a new measurement.

`wwwroot/app.css`:

1. After the `.dug-message-text, .mud-alert-message` rule, a rule of its own (an existing test pins that selector list):
   `.dug-reference-text { overflow-wrap: anywhere; }`.
2. Behind it `@media (min-width: 960.02px) { .section-table .dug-date-column { min-width: 120px; } }`.
3. In the existing block `@media (min-width: 960.02px) and (max-width: 1199.98px)`, add
   `.dug-detail__main .mud-table-head .mud-table-cell` and `.dug-detail__main .mud-table-body .mud-table-cell` in front of
   the two `.vulnerability-findings-table` selectors of the `padding-inline: 6px` rule. The specificity equals the base
   padding, so the later position wins, and it stays below the `:first-child` / `:last-child` outer padding. Keep the two
   old selectors: `AppStylesheetVulnerabilityFindingsTableTests` pins them.

Markup: the `Class` attributes of AC1 and AC5 on the `MudTd`s (both classes on *Container* of the running containers), and
`Wrap="Wrap.Wrap"` on the `MudStack` in `UpdateFindingsTable.razor`. *Instance* stays unbreakable: breakable, even
`Production` broke at 961 px. No text or column order changes.

120 px holds a date on one line in the first column (fact 9: 118.3 px) and in *Published* below 1200 px; from 1200 px
*Published* measured at least 138 px.

Early draft PR: no

## Options considered

1. **Auto layout, breakable reference cells, tighter padding below 1200 px** — chosen.
2. Fixed layout with a width per column, as decision 0106 — two sets of widths for four tables, and a chip wider than its
   share runs into the next cell.
3. Break anywhere in every cell — heads, chips and dates break inside the word.
4. Without the tighter padding — two tables stay 2 px and 4 px too wide at 961 px.
5. Ellipsis — hides the tag.

Details in decision 0107.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `wwwroot/app.css` | three rules (*Approach*) |
| DockerUpdateGuard | `Components/Common/BaseImageChainTable.razor`, `UpdateFindingsTable.razor`, `ImageDetailView.razor` | cell classes, chip wrapping |
| DockerUpdateGuard | `Components/Pages/RuntimeContainerDetail.razor`, `DockerInstanceDetail.razor` | cell classes |

## Signatures (for the Dev's skeleton)

None: no member is added or changed, so the skeleton holds nothing.

## Test files

New: `AppStylesheetDetailTablesTests.cs`. Extended: `BaseImageChainTableTests.cs`, `UpdateFindingsTableTests.cs`,
`MyImageDetailRenderTests.cs`, `RuntimeContainerDetailRenderTests.cs`, `DockerInstanceDetailRenderTests.cs`, all in
`src/Tests/DockerUpdateGuard.Tests/`. The selector lookups the new stylesheet tests share with
`AppStylesheetVulnerabilityFindingsTableTests` (`GetDeclarations`, `GetLastOrder`, `GetEntries`) move to
`Helper/StylesheetReader.cs` instead of being copied; the Tester adapts that class.

Existing call sites of a changed signature: none. Files no unit test can cover: none.

## Areas

`docs/areas/detail-pages.md (+110 words)`, 2826 words now: *Layout* and *Related decisions*.

## Documentation updates

Owner: the Dev.

- `docs/areas/detail-pages.md`, *Layout*, a new item after the one on messages: above 960 px image references, tags and
  container names in *Base image chain*, *Running containers*, *Update findings* and *Available tag candidates* break
  anywhere inside their cell and the tag chips wrap onto further lines, so these tables stay inside their panel while
  heads, chips and dates stay whole; a tag chip longer than about 19 characters at a 961 px window (about 44 from 1200 px)
  or a long unbroken instance name still makes its table scroll; below 1200 px every table of the main column has 6 px
  horizontal cell padding, the outer 20 px stay.
- The same file, *Related decisions*: a link to decision 0107.
- Swept without a hit to change: *Vulnerability findings table* in `detail-pages.md` (its padding stays true),
  `web-ui.md`, `list-pages.md`, `docs/ARCHITECTURE.md`, `README.md`, `docs/UNIT_TESTS.md`.

## Architecture check

No guarantee of `docs/ARCHITECTURE.md` or `.squad/project.md` is touched; the card breakpoint and the list pages keep their
layout.

## Security considerations

- [x] Limits on parsed input: no limits.
- [x] Exceptions reaching a user-visible message: none.

## Decision records

- `docs/decisions/0107-the-detail-pages-reference-tables-keep-the-auto-layout-and-break-only-their-references.md` (Proposed)
- `docs/decisions/0106-the-vulnerability-findings-table-sizes-its-fixed-values-in-pixels.md` (unreleased, edited in place):
  its padding now differs from the list tables only.

## Out of scope / follow-ups

Three linked issues, found while measuring:

- A: *Container actions* is wider than its panel below a window of about 1015 px (fact 8).
- B: the *Base image chain* cards are wider than their panel on small windows: the chips of *Vulnerabilities* do not wrap.
- C: *First seen* of the vulnerability findings table breaks its date: 92 px of room for 92.3 px (decision 0106).

## Challenge notes

Plan challenge for issue #726. The approach holds up; I have no major objection. I re-ran the Lead's static-page measurement setup with extra content.

**Checked and confirmed**
- **Fit:** at 961, 1199, 1200 and 1280 px, *Running containers*, *Update findings*, *Base image chain* and *Available tag candidates* equal their panel width. *Container actions* is over at 961 px (554 in 501 px), as fact 8 and follow-up A say.
- **CSS as planned:** the plan's own `.dug-reference-text` rule differs from the prototype, which put the class in the message rule's selector list. I measured the planned form: every cell size is identical on all 5 test pages at 800, 961, 1024, 1199 and 1200 px. It needs no new measurement.
- **120 px date minimum:** *Container* with the short name `web` and references of 100 to 256 characters keeps its date on one line at 961, 1200 and 1280 px.
- **Cascade:** the new `.dug-detail__main …` padding selectors have the same specificity as the base padding and come later in the file. The `:first-child` / `:last-child` outer padding still wins.

**Objections**

1. **minor, changes AC3: wrapping separates a chip from its resolved version.**
   - **Evidence:** in `UpdateFindingsTable.razor` the chip and the `ResolvedVersionTag` span are separate siblings in the `MudStack`. With `Wrap="Wrap.Wrap"` alone, a line can break between them. I measured the candidates `latest`, `2`, `2.14` and `stable`, each with a resolved version, at 961 px. Line 1 reads `[latest] 2.14.3 [2]` and line 2 reads `2.14.3 [2.14] 2.14.3`, so the version of `2` stands in front of `2.14`. At 1024 px the version of `stable` starts the next line in the same way.
   - **Instruction (Dev):** besides wrapping the outer stack, put each chip and its resolved version in one inner element that is also a wrapping flex row (for example `d-flex flex-row flex-wrap gap-1`). I measured this: the table still equals its panel at 961, 1024, 1199, 1200, 1280 and 1440 px, and at 961 and 1024 px every version stays beside its chip.
   - **Instruction (Tester):** besides `flex-wrap` on the outer element, assert that a candidate's resolved version has the same direct parent element as its own chip and that this parent holds no other candidate's chip.
   - **Why minor:** no value is lost and the layout goal is met; it is a small markup addition.

2. **minor: the area document keeps a sentence the plan itself refutes.**
   - **Evidence:** `docs/areas/detail-pages.md` line 184 (*Vulnerability findings table*) says "From 961 px no head word, chip or date breaks." Follow-up C says *First seen* breaks its date, and my run shows that break at 961, 1199, 1200 and 1280 px. The plan's documentation sweep lists this section as having nothing to change.
   - **Instruction (Dev):** replace the sentence with "From 961 px no head word or chip breaks; the date in *First seen* can break at its hyphen." Follow-up C restores the old wording when it fixes the width.
   - **Decision record 0106:** it is unreleased and makes the same claim in option 3: "heads, chips and dates stay whole from 961 px and the text columns get every remaining pixel". Replace it with "heads and chips stay whole from 961 px and the text columns get every remaining pixel".
   - **Why minor:** wording only, but this pull request edits both files and would knowingly leave a false statement in them.

3. **minor: the documentation item leaves out a table the change touches.**
   - **Evidence:** AC1 also puts `dug-reference-text` on *Container* of the Docker Instance detail, but the planned *Layout* item names only the other four tables. That table's column widths change too: *Container* goes from 465 to 428 px at a 961 px window.
   - **Instruction (Dev):** in the *Layout* item, also name the containers table of the Docker Instance detail as one whose container names and tags break anywhere. Keep the 6 px padding statement limited to the tables of the main column, because that page has no `dug-detail__main`.
   - **Decision record 0107:** its *Decision* has the same gap: "The four tables keep the auto layout; only the cells that hold an image reference, a tag or a container name break anywhere". Replace it with "The four tables and the containers table of a Docker instance keep the auto layout; only the cells that hold an image reference, a tag or a container name break anywhere".
   - **Why minor:** documentation completeness; the build is unaffected.

**Need, scope and tier:** the defect is real, `standard` fits, and follow-ups A to C are reasonably separate because none is caused by a long reference.

**Limits:** I measured in Chromium only, on static pages. The chips in objection 1 are hand-written copies of the rendered chip markup. I did not re-run the full test suite of fact 11. No repository file was changed.
