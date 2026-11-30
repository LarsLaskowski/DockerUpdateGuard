# Plan: Runtime Containers list with separate update and vulnerability columns

Source: Issue #455 | [spec.md](spec.md)
Tier: standard — a user-visible behavior change of one page and one shared component, no security control.
Security areas touched: none

## Problem / root cause

See [spec.md](spec.md), *Problem*.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The update state, available version, vulnerability chips, count line, rescan control and base image chip share one cell | `Components/Pages/RuntimeContainers.razor:127-145` | confirmed |
| 2 | Today's count line is `{count} active · {assessment message}`, not the severity breakdown of the issue's example | `RuntimeContainers.razor:137`; `VulnerabilitySummary = imageVersion.VulnerabilityAssessmentMessage`, `UI/ApplicationViewService.cs:1369`; message texts `Images/VulnerabilityEnrichmentService.cs:349,372,460` | confirmed |
| 3 | Active findings and assessment status are independent: a failed check leaves earlier findings active | `ApplicationViewService.cs:1366-1368`; failure path writes status/message only, `VulnerabilityEnrichmentService.cs:343-352` | confirmed |
| 4 | `ActiveVulnerabilityFindingCount` equals `VulnerabilitySeveritySummary.TotalCount` | both from the same lookup, `ApplicationViewService.cs:1366-1367` | confirmed |
| 5 | `HighestSeverity` returns `Critical`/`High`/`Medium`/`Low`, `Unknown` for only other severities; `GetSeverityTone("Unknown")` is low; `GetStatusTone("Findings detected", empty)` is low | `UI/VulnerabilitySeveritySummaryViewData.cs:43-68`; `UI/StatusToneFormatter.cs` | confirmed |
| 6 | Every update state and vulnerability status text has a tone in the shared mapping | `StatusToneFormatter.cs:23-45`; texts `ApplicationViewService.cs:231-237`, `VulnerabilityViewMapper.cs:193-205` | confirmed |
| 7 | The list keeps up to 12 samples; a sparkline needs at least two | `RuntimeListResourceHistoryCount = 12`, `ApplicationViewService.cs:25`; `HasResourceHistory`, `RuntimeContainers.razor.cs` | confirmed |
| 8 | `VulnerabilityRescanControl` renders time and button in one inline-flex div, the error after it; My Images and Observed Images use it | `Components/Common/VulnerabilityRescanControl.razor:1-13`, `app.css:571-581`; `MyImages.razor:85`, `ObservedImages.razor:143` | confirmed |
| 9 | MudBlazor 9.14.0 shows `mud-md-table` cards at `max-width: 1280px`, `mud-sm-table` at `max-width: 960px`; `.mud-table-container` has `overflow-x: auto` | `MudBlazor.min.css` of the 9.14.0 package | confirmed |
| 10 | `Breakpoint.Sm` puts the class `mud-sm-table` on the table | to verify: the Tester's render test `RuntimeContainersRenderTableSwitchesToCardsBelow960Px` (step 5) | unverified |
| 11 | The app's card frame applies below 960 px only | `app.css:1117` `@media (max-width: 959.98px)` | confirmed |
| 12 | `PageHeader`, `SectionPanel` (`Meta`, `Flush`), `StatusChip`, `TableSkeleton` exist with the parameters the page needs | `Components/Common/*.razor.cs` | confirmed |
| 13 | Chart and link tokens exist in both themes | `app.css:31,55-60,83,107` | confirmed |
| 14 | The detail page still shows the snapshot time and a failed check's message | `RuntimeContainerDetail.razor:54,107`; `VulnerabilityAssessmentCard.razor:36-39` | confirmed |
| 15 | `DashboardTextFormatter.FormatCount` gives `{n} {singular|plural}` | `UI/DashboardTextFormatter.cs:67` | confirmed |
| 16 | `web-ui.md` has 4,896 words (limit 5,000) | `plan-check.py` *Areas* line | confirmed |

## Tests per criterion

Test names follow *Layout* (`.squad/stack.md`); each carries its `[TestCategory("ACn")]`.

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `RuntimeContainersRenderShowsHeaderWithActionAndInventoryPanel` (title, description, button text, panel title, meta, no `page-eyebrow`, no `section-description`); `RuntimeContainerListFormatterFormatInventoryMetaUsesSingularAndPlural` (DataRows: 1 container/1 instance; 2 containers on one instance; 23 on 2) | `RuntimeContainersRenderTests.cs`; `RuntimeContainerListFormatterTests.cs` |
| AC2 | `RuntimeContainersRenderShowsSevenColumnHeadsInOrder` (no `Update State`) | `RuntimeContainersRenderTests.cs` |
| AC3 | `RuntimeContainersRenderContainerCellWithAliasAndOwnImageShowsOwnImageLink` (href, text `Own image · {name}`, `16 (16.3)`); `RuntimeContainersRenderContainerCellWithoutOwnImageShowsNameAndTagOnly` (no own-image line, no snapshot time, no tooltip icon link); `RuntimeContainersRenderEncodesExternalTexts` (a `<b>` name is text) | `RuntimeContainersRenderTests.cs` |
| AC4 | `RuntimeContainersRenderUpdateCellShowsStateChipInItsTone` (DataRows for the seven states and their tone class); `RuntimeContainersRenderUpdateCellShowsAvailableVersionOnlyWhenKnown` | `RuntimeContainersRenderTests.cs` |
| AC5 | `RuntimeContainerListFormatterFormatActiveFindingsListsCountsInSeverityOrder` (DataRows: `3 active · 1 critical, 2 high`; all five kinds; only unknown; zero → empty); `RuntimeContainerListFormatterIsStatusShownBesideSeverityOnlyForOtherStatuses`; `RuntimeContainersRenderFindingsShowHighestSeverityChipAndCountLine` (no `Runtime vulnerabilities`, no compact chips); `RuntimeContainersRenderUnknownSeverityFindingsShowUnknownChipInLowTone`; `RuntimeContainersRenderFailedCheckWithFindingsShowsStatusChipBesideSeverity`; `RuntimeContainersRenderWithoutFindingsShowsStatusChipInItsTone` (DataRows for the six statuses, and `Findings detected` with zero findings in the low tone, no count line) | `RuntimeContainerListFormatterTests.cs`; `RuntimeContainersRenderTests.cs` |
| AC6 | `RuntimeContainersRenderVulnerabilityCellOrdersItsLines` (chip line, count line, `Checked …`, base image chip and summary, by markup position; button outside the details part); `RuntimeContainersRenderBaseImageWarningOnlyWithAffectedBaseImages`; `RuntimeContainersRenderNeverScannedImageShowsNeverScanned`; `VulnerabilityRescanControlWithLeadingAndTrailingContentRendersSplitLayout`; `VulnerabilityRescanControlFailedRescanInSplitLayoutShowsErrorBeforeTrailingContentAsync`; `VulnerabilityRescanControlWithoutContentKeepsInlineLayout` (no `--split` class; existing tests unchanged) | `RuntimeContainersRenderTests.cs`; `VulnerabilityRescanControlTests.cs` |
| AC7 | `RuntimeContainersRenderResourceCellsShowNotAvailableWithoutUsage`; `RuntimeContainersRenderSparklinesNeedTwoSamples` (none with one, CPU/memory/two network paths with two); `RuntimeContainersRenderNetworkValueIsOneElement`; existing `AppStylesheetLinksAndSparklinesUseTokenColors`; `AppStylesheetRuntimeContainersSparklinesAreThinFixedSizeLines` (height 22px, max-width 96px, stroke-width 1.6, `vector-effect: non-scaling-stroke`, `fill: none`); `AppStylesheetRuntimeContainersNetworkValueDoesNotWrap` | `RuntimeContainersRenderTests.cs`; `AppStylesheetTests.cs`; `AppStylesheetRuntimeContainersTests.cs` |
| AC8 | existing `RuntimeContainersFailedUpdateCheckShowsFixedReasonAndLogsAsync`, `RuntimeContainersLoadFailureShowsFixedErrorAndLogs`, `RuntimeContainersSuccessfulUpdateCheckAfterLoadFailureShowsList`, `RuntimeContainersRestoresFromPersistentState`, `RuntimeContainersPersistsLoadedStateForPrerender`, the existing `VulnerabilityRescanControlTests`; new `RuntimeContainersRunningUpdateCheckDisablesButtonWithProgress`; `RuntimeContainersRescanReloadsListAndNotifiesDashboardAsync`; `RuntimeContainersRenderEmptyListShowsEmptyState`; `RuntimeContainersRenderLoadingShowsTableSkeletonWithTitle` | `RuntimeContainersTests.cs`; `RuntimeContainersPersistentStateTests.cs`; `VulnerabilityRescanControlTests.cs`; `RuntimeContainersRenderTests.cs` |
| AC9 | `RuntimeContainersRenderTableSwitchesToCardsBelow960Px` (class `mud-sm-table`, every cell has its `data-label`); `AppStylesheetRuntimeContainersTableScrollsInsidePanelFrom960Px` (`min-width: 1100px` and the seven column widths only inside `@media (min-width: 960px)`); manual: Product Manager in step 9 on a local `docker compose` build of the branch head (`DOCKER.md`), window widths 390, 768, 959, 1024 and 1280 px | `RuntimeContainersRenderTests.cs`; `AppStylesheetRuntimeContainersTests.cs` |
| AC10 | check: the Reviewer in step 8 reads the *Pages and routes* row against the built page and finds no `GetUpdateStateColor`, `GetVulnerabilityStatusColor` or `MudChip` in `RuntimeContainers.razor(.cs)` | — |

## Approach

**Header and panel.** `PageHeader` with `Title`, `Description` and the existing button (unchanged behavior) in
`Actions`; the error alert stays between header and panel. The list sits in `SectionPanel Title="Container inventory"
Meta="@RuntimeContainerListFormatter.FormatInventoryMeta(_containers)" Flush="true"`; loading: `TableSkeleton
Title="Container inventory"`, load error and the `empty-state-panel` empty state as today. `FormatInventoryMeta` counts distinct `DockerInstanceId`s and joins
two `DashboardTextFormatter.FormatCount` results with ` on `.

**Table.** `Breakpoint="Breakpoint.Sm"`, seven `MudTh`/`MudTd` with the `DataLabel`s of the heads. Column widths in
`app.css` inside `@media (min-width: 960px)`: `.runtime-containers-table .mud-table-root { min-width: 1100px }` and
widths 17.2 %, 10.6 %, 9.3 %, 10.6 %, 18.5 %, 13.9 %, 19.9 % by column class (`__container`, `__instance`, `__cpu`,
`__memory`, `__network`, `__update`, `__vulnerabilities`); MudBlazor's `.mud-table-container` scrolls. The
`__update-state`, `__name` and `__name-icon*` rules go.

**Container cell.** Name as `table-link` (semibold), the tag line as today in `table-secondary`, and only with
`LinkedObservedImageId` a `MudLink` `Own image · {LinkedObservedImageName}` to `/observed-images/{id}`, also
`table-secondary`. No `RecordedAtUtc`, no tooltip, no icon.

**Update cell.** `StatusChip Text=UpdateState Tone=StatusToneFormatter.GetStatusTone(UpdateState)`, below it the
available version in a `__version` span (13 px, weight 500, tabular figures) when not empty.

**Vulnerabilities cell.** One `VulnerabilityRescanControl` with two new fragments:
- `LeadingContent`: the chip line — with `VulnerabilitySeveritySummary.TotalCount > 0` a `StatusChip` with
  `HighestSeverity` and `GetSeverityTone`, plus, when `IsStatusShownBesideSeverity`, a `StatusChip` with the status and
  `GetStatusTone(status)`; otherwise one `StatusChip` with the status and `GetStatusTone(status, summary)` — then, with
  findings, the count line `FormatActiveFindings(summary)` in `--dug-text`, 13 px.
- `TrailingContent`: with `ActiveBaseImageVulnerabilityFindingCount > 0` a `StatusChip` `Base images affected`
  (`StatusTone.Warning`) and the base image summary.

When either fragment is set the control renders
`div.vulnerability-rescan-control.vulnerability-rescan-control--split` holding
`div.vulnerability-rescan-control__details` (leading content, the `Checked …`/`Never scanned` span, the error span when
set, trailing content, stacked) and after it the unchanged tooltip and icon button, the grid's second column,
`align-self: start`. Without fragments the markup is exactly today's. `FormatActiveFindings` returns
`{TotalCount} active · ` plus the counts above 0 as `{n} critical`, `high`, `medium`, `low`, `unknown` joined with
`, `, and an empty string for a total of 0. `IsStatusShownBesideSeverity` is true when the summary's total is above 0
and the status is not `Findings detected` (ordinal, ignoring case).

**Resource cells.** Values and paths as today; `BuildSparklinePath` and its 100 × 26 view box stay (its tests
unchanged). CSS: sparkline box `height: 22px; max-width: 96px`, lines `stroke-width: 1.6; vector-effect:
non-scaling-stroke; fill: none`; in the cards `max-width: 100%` as today; the network value `white-space: nowrap`.

**Cleanup.** `GetUpdateStateColor` and `GetVulnerabilityStatusColor` are removed; `VulnerabilitySeverityChips` and
`VulnerabilityDisplayFormatter` stay for other pages (decision 0079). The page loses `@using MudBlazor` only if nothing
else needs it.

**Breakpoint edge.** A window exactly 960 px wide shows MudBlazor's cards without the app's frame (spec, S12);
named in the follow-up below, not fixed here.

**Stale criterion ids.** In `RuntimeContainersTests.cs` and `VulnerabilityRescanControlTests.cs` the Tester replaces
the categories of earlier features by this feature's id where the test asserts one of its criteria (the rows above),
and removes the others, so `plan-check.py --matrix` counts no stale test.

Layout: as the spec's S1–S12 and the above; anything they leave open (spacing, gaps) is free for the Tester,
approved in step 9.

Early draft PR: no

## Options considered

1. **Render-fragment parameters on `VulnerabilityRescanControl` (chosen)** — the control keeps the rescan logic, the
   error and the tooltip in one place; the other pages pass no fragment and keep today's markup.
2. **Page-scoped CSS on today's markup** (`display: contents` and grid placement) — no component change, but the
   button must span a variable number of lines and MudTooltip's wrapper element, so the layout rests on MudBlazor's
   internal markup.
3. **The page renders its own time, button and error** — duplicates the rescan call, its error handling and logging
   (the quality gate's duplication condition), and the two copies drift.
4. **Status chip only, or severity chip only** — rejected in decision 0082.
5. **Keep `Breakpoint.Md` and restyle 960–1280 px cards** — the spec asks for the table from 960 px (AC9).

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Components/Pages/RuntimeContainers.razor` | rewritten markup |
| DockerUpdateGuard | `Components/Pages/RuntimeContainers.razor.cs` | two color helpers removed |
| DockerUpdateGuard | `Components/Common/VulnerabilityRescanControl.razor(.cs)` | two fragment parameters, split layout |
| DockerUpdateGuard | `UI/RuntimeContainerListFormatter.cs` | new |
| DockerUpdateGuard | `wwwroot/app.css` | `.runtime-containers-table*` rules, `--split` rules |

## Signatures (for the Dev's skeleton)

`src/DockerUpdateGuard/UI/RuntimeContainerListFormatter.cs`:
- `internal static class RuntimeContainerListFormatter`
- `public static string FormatInventoryMeta(IReadOnlyList<RuntimeContainerListItemData> containers)`
- `public static string FormatActiveFindings(VulnerabilitySeveritySummaryViewData summary)`
- `public static bool IsStatusShownBesideSeverity(RuntimeContainerListItemData container)`

`VulnerabilityRescanControl`:
- `public RenderFragment? LeadingContent { get; set; }`
- `public RenderFragment? TrailingContent { get; set; }`

Both are component parameters (with the Parameter attribute).

`RuntimeContainers.GetUpdateStateColor` and `RuntimeContainers.GetVulnerabilityStatusColor` are removed (private).
The skeleton holds the new markup of the page for real only after group G2; in G1 it adds the members above.

## Test files

- `src/Tests/DockerUpdateGuard.Tests/RuntimeContainerListFormatterTests.cs` (new)
- `src/Tests/DockerUpdateGuard.Tests/RuntimeContainersRenderTests.cs` (new)
- `src/Tests/DockerUpdateGuard.Tests/AppStylesheetRuntimeContainersTests.cs` (new)
- `src/Tests/DockerUpdateGuard.Tests/VulnerabilityRescanControlTests.cs` (extended)
- `src/Tests/DockerUpdateGuard.Tests/RuntimeContainersTests.cs` (extended, ids retagged)

Existing test call sites of a changed signature: none (the new parameters are optional; no test calls the removed
private helpers). `RuntimeContainersPersistentStateTests.cs` and `AppStylesheetTests.cs` stay unchanged.

Files no unit test can cover: none.

## Areas

- `docs/areas/web-ui.md (+70 words)`: the Runtime Containers row of *Pages and routes*, a sentence in *Shared display*
  on the list's vulnerability chip and count line, the *Rescan (per image)* row of *Actions*. The document stays below
  `AREA_MAX_WORDS` (4,896 + 70); the Dev keeps the additions within that budget.

## Documentation updates

- `docs/areas/web-ui.md` (Dev, once G2 is green): *Pages and routes*, Runtime Containers row — the header meta text and
  the seven columns as built (container with tag, alias version and own-image link; instance; CPU, memory, network
  with trends of up to the 12 latest samples; update state and available version; vulnerabilities with highest
  severity or status, count line, last check, rescan, base image warning), linking decision 0082. *Shared display* —
  the list's severity chip (`Unknown` in the low tone), the status chip beside it for a status other than `Findings
  detected`, the count line `{count} active · {n} critical, …` in the order critical, high, medium, low, unknown.
  *Actions*, *Rescan (per image)* — "with it the time of the last check" instead of "next to it". *Related decisions* —
  0082.
- `docs/ARCHITECTURE.md`, `README.md`: none (no change to the component list or features).

## Architecture check

No guarantee of `.squad/project.md` or `docs/ARCHITECTURE.md` changes: the page still reads only
`IApplicationViewService`, the actions and the refresh signal are unchanged, and `Components/Common` keeps its role.

## Security considerations

- [x] No limits.
- [x] None: the actions keep their fixed-reason messages; texts from Docker, registries and scanners are rendered
  HTML-encoded by Razor (AC3 test).

## Decision records

- `docs/decisions/0082-the-runtime-container-list-names-the-highest-active-severity-and-keeps-a-failed-checks-status-beside-it.md`
  (Proposed)

## Out of scope / follow-ups

- Proposed issue: "[UI] Align the row-card breakpoint with MudBlazor's small table breakpoint" — the app's card frame
  starts below 960 px (`max-width: 959.98px`) while `Breakpoint.Sm` cards include 960 px, and the other list pages still
  use `Breakpoint.Md` (cards up to 1280 px, unframed from 960 px), which `web-ui.md` *Shared display* does not say.
  Body: the facts 9 and 11 above, the affected pages, and the decision to take for the shared rule.

## Challenge notes

Devil's Advocate, plan mode: feature 455 (Runtime Containers columns)

I checked the plan's claims against the code at aab6671. They hold:
- Fact 3: a failed check writes only the status, message and time and leaves the findings active (`Images/VulnerabilityEnrichmentService.cs:337-357`, `:458`). Decision 0082's second chip is needed.
- Fact 5: `HighestSeverity` returns `Unknown` when only `OtherCount` is set (`UI/VulnerabilitySeveritySummaryViewData.cs:43-68`), and `GetSeverityTone` falls back to low (`UI/StatusToneFormatter.cs`).
- Facts 6 and 8: all seven update-state texts (`ApplicationViewService.cs:227-239`) and all seven vulnerability-status texts (`VulnerabilityViewMapper.cs:193-205`) have a tone. The rescan control is used only on MyImages:85, ObservedImages:143 and RuntimeContainers:139.
- Fact 9: MudBlazor 9.14.0 has `mud-sm-table` at `max-width: 960px` and `mud-md-table` at `max-width: 1280px` (`/root/.nuget/packages/mudblazor/9.14.0/staticwebassets/MudBlazor.min.css`).
- The signatures and test setup work: `InternalsVisibleTo` exists (`AssemblyInfo.cs:3`), so `internal static` is testable; the `SectionPanel` and `PageHeader` parameters exist; `FormatCount(int, string, string)` exists.
- The existing page tests survive: `Find("button")` in `RuntimeContainersTests.cs:109,186` still finds the header button first.
- `web-ui.md` has 4,896 words.

On need, alternatives and scope: option 1 (fragments on the rescan control) is sound, and the other pages keep today's markup.

### Objections

1. **minor**: with the existing CSS, the split layout puts its lines side by side instead of stacking them. `app.css:578-581` sets `.vulnerability-rescan-control .table-secondary { display: inline; margin-top: 0 }`. In the split layout that rule also hits every `table-secondary` inside `__details`: `Checked …`, the rescan error and the base image summary. With the inline chips next to them, they run on one line. Instruction for the Dev: in the `--split` rules, make the `table-secondary` lines inside `__details` block-level again (`display: block`), or scope the inline rule to the control without `--split`. Instruction for the Tester: add a stylesheet assertion for that rule. The planned markup test `VulnerabilityRescanControlWithLeadingAndTrailingContentRendersSplitLayout` cannot catch this.

2. **minor**: the plan gives no card-mode rule for the multi-line cells once the `__update-state` rules go. Below 960 px every cell is `display: flex; justify-content: space-between; align-items: center` (`app.css:1117` onward, `.section-table .mud-table-body .mud-table-cell`). Only `__update-state` gets `flex-direction: column` (`app.css:1152-1160`), and the plan deletes those rules. Without a replacement:
   - the Container cell (name link, tag line, `Own image · …` link) lays out as one row;
   - so does the Update cell (chip and version).

   S12 asks for "a label in front of each value". Instruction for the Dev: inside the `max-width: 959.98px` block, add a rule for `__container`, `__update` and `__vulnerabilities` that keeps the label first and stacks the cell's lines, the way `__update-state` does today. Instruction for the Tester: assert that rule in `AppStylesheetRuntimeContainersTests`.

3. **minor**: the `min-width: 1100px` rule also applies at exactly 960 px, where MudBlazor already shows cards. The plan puts `.runtime-containers-table .mud-table-root { min-width: 1100px }` and the column widths in `@media (min-width: 960px)`. MudBlazor's card query is `max-width: 960px`, so at 960 px the unframed cards (S12) are also forced 1100 px wide and scroll inside the panel. Instruction for the Dev and Tester: use `@media (min-width: 960.02px)` for the table-only rules, so they never overlap MudBlazor's card query. `AppStylesheetRuntimeContainersTableScrollsInsidePanelFrom960Px` should then assert that query instead of `min-width: 960px`.
