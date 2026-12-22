# Plan: Long messages wrap inside their container

Source: Issue #702
Tier: standard — it changes how the UI lays out messages (class attributes and stylesheet), more than wording and more than `patch` allows with its tests, and touches no security control.
Security areas touched: none

## Problem / root cause

A message without a break opportunity has a min-content width of its whole length. No rule lets it break:
`.table-secondary` (`wwwroot/app.css:420`) sets no `overflow-wrap`, and the rules that do are scoped to other places
(`.dug-list-table`, `.dug-assessment-embedded`, the split rescan control, the card layout up to 960 px).

- *Details* card: `ImageDetailView.razor:53` and its siblings overflow the card and widen the page.
- Alerts: MudBlazor's `.mud-alert-message` has no wrap rule either and widens the page.
- Detail tables above 960 px are auto-layout, so the cell widens the table; MudBlazor's container
  (`overflow-x: auto`) then scrolls. The other columns shrink to their minimum.

The parents are not at fault: `.dug-detail__aside`, `.dug-detail__main` and `dd` already have `min-width: 0`.

## Verified facts

The probe is a static page with the shipped `app.css`, MudBlazor 9.16.0's stylesheet and hand-written table, alert and
panel markup, served over HTTP and measured in the preinstalled Chromium with Inter loaded and the theme's body text
values (.875rem, letter spacing .01071em).

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The latest scan message overflows the *Details* card and the page | probe on `main`'s stylesheet: a 300-character token is 2174 px wide in a 278 px card; page 3123 px wide at 1280, 2396 at 320 | confirmed |
| 2 | `ScanHistoryTable` is used by the observed image and runtime container detail pages | its only use is `ImageDetailView.razor`, under `isMyImage`: My Image detail alone. Runtime Container detail has its own *Check history* and *Action history*, each with a *Message* column; Observed Image detail shows no scan history by design (`docs/areas/detail-pages.md`, *Differences*) | refuted |
| 3 | The reported path `/my-images/…` is the observed image detail page | it is My Image detail; both pages render `ImageDetailView`, so one fix covers both, and the claim has no effect on it | refuted |
| 4 | Table cells lack a wrap rule at every width | up to 960 px `.section-table .mud-table-body .mud-table-cell` wraps; above it only `.dug-list-table` does, so the claim holds above 960 px only | refuted |
| 5 | The scan history list page overflows | `.dug-list-table .mud-table-cell` wraps at every width; the same holds for every list table | refuted |
| 6 | `overflow-wrap: anywhere` on the messages and on `.mud-alert-message` is enough | probe: page width equals the window at 320, 768, 961 and 1280; *Scan history*, *Check history*, *Action history* and *Update findings* fit their container at 320, 768 and 1280 | confirmed |
| 7 | A long message squeezes the timestamp column | probe at 1280: *Started* 308 px with a short message, 103 px with a long one, the time on several lines | confirmed |
| 8 | A `width` on the timestamp cells is a preferred width in auto layout: honored with room, reduced without | probe with 212 px: exact at 1200 and 1280; forced on at 961, *Recorded* shrank to 170 and the table still fit | confirmed |
| 9 | MudAlert renders its content inside `.mud-alert-message` | the string in `MudBlazor.dll` 9.16.0 and the rule in its stylesheet; the alert test of AC2 pins it | confirmed |
| 10 | The changed files carry no analyzer diagnostic of their own | to verify: *Analyzer gate*, Code Officer, step 7 | unverified |
| 11 | The time needs a 203 px cell in *Started* and 207 px in *Recorded* | `2026-12-22 05:29 UTC` measures 170.6 px with the tabular figures of `.section-table`, plus 16 + 16 px padding, 20 + 16 px in the first column. Probe at 1200 and 1280: 184 px gives two lines in both, 204 px one and two, 208 and 212 px one in both, beside a long message (*Started* also beside a short one), both tables fitting | confirmed |

## Acceptance criteria

- AC1: The message text of the entry *Latest scan* on My Image and Observed Image detail, the *Error* cell of
  `ScanHistoryTable`, and the *Message* cells of *Check history* and *Action history* on Runtime Container detail
  carry the class `dug-message-text`.
- AC2: Every other element that renders a run or assessment message, listed in *Approach*, carries
  `dug-message-text`; the text of an alert stands inside `.mud-alert-message`. The pull request lists the places.
- AC3: With a message holding a 71-character digest and one holding a 300-character token without spaces, no page of
  the browser check scrolls horizontally, no message runs out of its card, and no table holding such a message is wider
  than its container, at 320, 768 and 1280 px, in the light and the dark theme. Overflow that remains with a short
  message in its place does not count and is reported with the element that causes it.
- AC4: `app.css` has one rule for messages, with the selectors `.dug-message-text` and `.mud-alert-message`, outside
  any media query, that sets `min-width: 0` and `overflow-wrap: anywhere`; no message element gets a rule of its own.
- AC5: The *Started* cells of `ScanHistoryTable` and the *Recorded* cells of *Check history* carry
  `dug-timestamp-column`, which from 1200 px has a preferred width of 212 px, so the time stands on one line beside a short
  and a long message. The browser check of AC3 measures the lines.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `MyImageDetailLatestScanMessageCarriesMessageClass` | `MyImageDetailRenderTests.cs` |
| AC1 | `ObservedImageDetailLatestScanMessageCarriesMessageClass` | `ObservedImageDetailRenderTests.cs` |
| AC1 | `ScanHistoryTableErrorCellCarriesMessageClass` | `ScanHistoryTableTests.cs` |
| AC1 | `RuntimeContainerDetailCheckHistoryMessageCarriesMessageClass`, `RuntimeContainerDetailActionHistoryMessageCarriesMessageClass` | `RuntimeContainerDetailRenderTests.cs` |
| AC2 | `MyImageDetailAssessmentTextsCarryMessageClass` | `MyImageDetailRenderTests.cs` |
| AC2 | `RuntimeContainerDetailAssessmentTextsCarryMessageClass`, `RuntimeContainerDetailCandidateReasonCarriesMessageClass`, `RuntimeContainerDetailAlertTextStandsInAlertMessage` | `RuntimeContainerDetailRenderTests.cs` |
| AC2 | `UpdateFindingsTableSummaryAndDetailsCarryMessageClass` | `UpdateFindingsTableTests.cs` |
| AC2 | `VulnerabilityAssessmentCardMessageCarriesMessageClass` | `VulnerabilityAssessmentCardTests.cs` |
| AC2 | `VulnerabilityRescanControlErrorCarriesMessageClass` (split and inline layout) | `VulnerabilityRescanControlTests.cs` |
| AC2 | `VulnerabilityListCellBaseImageSummaryCarriesMessageClass` | `VulnerabilityListCellTests.cs` |
| AC2 | `MyImagesRenderMessagesCarryMessageClass` | `MyImagesRenderTests.cs` |
| AC2 | `ObservedImagesRenderMessagesCarryMessageClass` | `ObservedImagesRenderTests.cs` |
| AC2 | `SharedBaseImagesRenderAssessmentMessageCarriesMessageClass` | `SharedBaseImagesRenderTests.cs` |
| AC2 | `ScanHistoryRenderErrorCarriesMessageClass` (failed and partial run) | `ScanHistoryRenderTests.cs` |
| AC2 | `DashboardMessagesCarryMessageClass` | `DashboardRenderTests.cs` |
| AC3 | manual: the orchestrator, on a local Release run of the stamped head (*Browser check*) | — |
| AC4 | `AppStylesheetMessageTextWrapsAnywhereInOneSharedRule` | `AppStylesheetSharedComponentsTests.cs` |
| AC5 | `ScanHistoryTableStartedCellCarriesTimestampColumnClass` | `ScanHistoryTableTests.cs` |
| AC5 | `RuntimeContainerDetailCheckHistoryRecordedCellCarriesTimestampColumnClass` | `RuntimeContainerDetailRenderTests.cs` |
| AC5 | `AppStylesheetTimestampColumnHasPreferredWidthFrom1200Pixels` | `AppStylesheetSharedComponentsTests.cs` |

`RuntimeContainerDetailAlertTextStandsInAlertMessage` pins MudBlazor's markup and passes before the fix.

## Approach

Add to `app.css` after `.table-secondary`:

- `.dug-message-text, .mud-alert-message { min-width: 0; overflow-wrap: anywhere; }`
- `@media (min-width: 1200px) { .section-table .dug-timestamp-column { width: 212px; } }`: the 207 px that
  *Recorded* needs (fact 11), and 5 px of margin. Below 1200 px it stays off, because there it would squeeze the message instead.

Add `dug-message-text` beside the existing classes. Where the message is the cell's bare text, set it through the
cell's `Class`, which adds no element. Texts, order and layout are unchanged.

| File | Elements |
| ---- | -------- |
| `Common/ImageDetailView.razor` | latest scan message; base runtime summary and details; base image vulnerability summary |
| `Common/ScanHistoryTable.razor` | *Error* cell (and *Started*: `dug-timestamp-column`) |
| `Pages/RuntimeContainerDetail.razor` | update message; base runtime summary and details; base image vulnerability summary; *Reason* cell of the candidates; *Message* cells of *Action history* and *Check history* (and *Recorded*: `dug-timestamp-column`) |
| `Common/UpdateFindingsTable.razor` | summary and details |
| `Common/VulnerabilityAssessmentCard.razor` | assessment message |
| `Common/VulnerabilityRescanControl.razor` | rescan error, both layouts |
| `Common/VulnerabilityListCell.razor` | base image summary |
| `Pages/MyImages.razor`, `Pages/ObservedImages.razor` | latest scan message; base runtime alert (on Observed Images the span that also shows `—`) |
| `Pages/SharedBaseImages.razor` | assessment message |
| `Pages/ScanHistory.razor` | error message, beside the class `GetErrorClass` returns |
| `Pages/Dashboard.razor` | problem line of the scans panel; runtime warning detail |

Alerts need no edit: the shared rule names MudBlazor's own class, which covers the action outcome, the availability,
the failed user actions and the load errors of every page.

Existing scoped wrap rules stay: they also cover text that is no message, and tests pin them.

### Browser check

The orchestrator starts the application locally (Release) against a scratch PostgreSQL 16, seeds it with SQL and measures
with the preinstalled Playwright Chromium: `document.documentElement.scrollWidth` against the window width, and
`scrollWidth` against `clientWidth` of each `.mud-table-container` and each message element.

- Seed: an own image with two failed runs (digest message, 300-character token), a base runtime alert, an update finding
  with a long summary and an assessment message; a manual image with a failed run; a container with long
  check, action and update messages; one short message per table for comparison.
- Pages: My Image, Observed Image and Runtime Container detail, My Images, Observed Images, Base Images, Scan History,
  Dashboard; 320, 768 and 1280 px, light theme, and the three detail pages in the dark theme too.
- Lines of the time: at 1200 and 1280 px, once `document.fonts.ready` has resolved and Inter is loaded, the time in
  *Started* and *Recorded* takes one line, with the long messages and with short ones only.
- A page or table that scrolls is measured again with short messages in place of the long ones, and the element that
  causes the overflow is named. The seed keeps a fixable finding, so the chip `Updating may resolve up to …` shows; its
  overflow at 320 px is a known one (*Out of scope*) and does not count against AC3.
- An alert with a long text is checked by submitting a 300-character image reference on Observed Images; if the page
  shortens it, by setting the text of a rendered alert in the browser.
- The result goes into the pull request with the list of places (AC2). The pull request also names the time columns that
  still wrap beside a long message: *Published* of the tag candidates, *Requested* and *Completed* of *Action history*.

Early draft PR: no

## Options considered

1. **One class on every message element (chosen)** — meets the issue's request for a shared class a render test can pin, and
   leaves other text alone.
2. **The rule on `.table-secondary`** — fewer edits, but the class also marks times, versions and descriptions, whose
   columns could then shrink to single letters, and it misses the cells and spans without that class.
3. **The rule on every cell of `.section-table`** — covers package names too, but lets auto layout break short fixed
   values inside words in every detail table.
4. **Fixed table layout with column shares, as on the list pages** — each detail table would need measured shares
   ([decision 0088](../../docs/decisions/0088-list-table-columns-are-sized-for-their-longest-fixed-value-at-a-961-px-window.md));
   a preferred width of one column keeps the time readable without them.
5. **The timestamp width on *Action history* too** — two time columns would leave the message 93 px at 1280 px.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| `DockerUpdateGuard` | `wwwroot/app.css` | the two rules |
| `DockerUpdateGuard` | the components in *Approach* | class attributes only |
| `DockerUpdateGuard.Tests` | the files in *Tests per criterion* | new tests |

## Signatures (for the Dev's skeleton)

None: the change adds and alters no API member. The skeleton step has nothing to add, and the tests compile against the
code as it is.

## Test files

The existing files of *Tests per criterion*, all in `src/Tests/DockerUpdateGuard.Tests`; no new file. Call sites of a
changed signature: none. Existing tests stay unchanged: they select by the classes that remain.

Files no unit test can cover: none; `app.css` is tested through `StylesheetReader`, its layout effect by AC3.

## Areas

- `docs/areas/detail-pages.md (+60 words)`: *Layout*.
- `docs/areas/web-ui.md (+1 words)`: *Limits and errors*. The document has 2 words left below its limit, so the added
  sentence is offset by a shortened one and everything else goes to Detail pages.

## Documentation updates

Owner: the Dev, once the code is green.

- `docs/areas/detail-pages.md`, *Layout*, after "so wide values wrap instead of overflowing the page": run, action and
  assessment messages break anywhere, so a long one grows its row or card, never the table or the page; from 1200 px
  the time column of *Scan history* and *Check history* keeps its time on one line beside a long message.
- `docs/areas/web-ui.md`, *Limits and errors*, bullet *Error messages of scan runs*: its parenthesis becomes "(runtime
  container detail: the container's own update assessment messages)", and the sentence "Alert texts break anywhere."
  follows it.
- `docs/areas/list-pages.md`: no change; *Layout* already says that stored errors wrap.
- `docs/ARCHITECTURE.md`, `README.md`, `docs/UNIT_TESTS.md`: no change; none describes message layout.

## Architecture check

No guarantee is touched. The messages keep their text, source and encoding.

## Security considerations

- [x] No limits on parsed input.
- [x] No exception reaches a new user-visible text: none.

## Decision records

- none: no decision beyond the obvious fix; the choice of selector shapes neither architecture nor a guarantee.

## Challenge

1. **Major: 184 px is too narrow for the time.** Accepted. The first probe ran without Inter and the theme's letter
   spacing, so its 151 px were wrong. The repeated probe confirms the objection (fact 11). The width is now 212 px; 208 px
   would leave 1 px to the first column. AC5, *Approach* and the facts are corrected, and the browser check counts the
   lines at 1200 and 1280 px, since the unit tests pin only the number.
2. **Minor: the update chip widens the page at 320 px.** Accepted. AC3 and the browser check repeat a scrolling page with
   short messages and name the cause. The chip gets its own issue; the seed keeps it visible.
3. **Minor: *Published* is squeezed too.** Accepted as proposed: left as it is, the sentence in `detail-pages.md` stays
   limited to *Scan history* and *Check history*, and the pull request names the columns that still wrap.

## Out of scope / follow-ups

- The wording of the message: LarsLaskowski/DockerUpdateGuard#703.
- The *Vulnerability findings* table scrolls inside its panel above 960 px when a package name is long (probe: 918 px in
  830 px at 1280 px). It is not a message; the orchestrator opens a linked issue.
- The chip `Updating may resolve up to {n} of {m} active findings` (`ImageDetailView.razor`, `RuntimeContainerDetail.razor`)
  does not wrap (`.dug-chip`, `white-space: nowrap`) and widens the page at 320 px (Devil's Advocate: 345 px). Its text
  is fixed and no message; the orchestrator opens a linked issue.
- *Published* of the tag candidates and the two time columns of *Action history* still wrap beside a long message: their
  tables have five and six columns, and a preferred width there would take the room from the message.
- *Action history* needs 701 px and scrolls inside its panel just above 960 px, because of its six columns, whatever the message.
