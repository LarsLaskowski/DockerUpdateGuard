# Plan: Flat refresh 8/9 — list pages My Images, Observed Images, Base Images, Docker Instances and Scan History

Source: Issue #458 | [spec.md](spec.md)
Tier: standard — changes what five pages show and how (layout, texts, a shared component), creates or changes no security control.
Security areas touched: none

## Problem / root cause

See [spec.md](spec.md), *Problem*.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | #274 and #278 are fixed on main | both closed; `UI/ScanStatusDisplayFormatter.cs:19-23`; `ScanHistory.razor:10` names no discovery or cleanup run | confirmed |
| 2 | My Images and Observed Images render one `ObservedImageListItemData` per row with every value the shared cell needs | `UI/ObservedImageListItemData.cs:28-83`; `MyImages.razor.cs:35` | confirmed |
| 3 | The #455 cell lives inline in `RuntimeContainers.razor:122-151` and uses `RuntimeContainerListFormatter.FormatActiveFindings` / `IsStatusShownBesideSeverity(RuntimeContainerListItemData)` | `UI/RuntimeContainerListFormatter.cs:29,47`; no other caller (grep) | confirmed |
| 4 | Today's My Images title is `Images from Docker account ({userName})`, and the skeleton always uses the fallback | `MyImages.razor.cs:90-96`, `MyImages.razor:22` | confirmed |
| 5 | `1 containers` is rendered for one running container | `MyImages.razor:61-63` | confirmed |
| 6 | Base Images lists only bases shared by two or more enabled users; parent references carry no id | `docs/areas/base-images.md` *Shared base images*; `UI/SharedBaseImageListItemData.cs:33` | confirmed |
| 7 | The single-instance block depends on `_singleInstanceDetail` loading; the instance history holds at most 48 samples | `DockerInstances.razor:33`; `ApplicationViewService.cs:1074` | confirmed |
| 8 | `ResourceUsageChartBuilder` and the `.dug-chart` rules are used only by Docker Instances | grep: only `DockerInstances.razor`, `ResourceUsageChartBuilderTests.cs`, `app.css:525-543`, the assertion `DockerInstancesRenderTests.cs:62` | confirmed |
| 9 | `ResourceHistoryChart` renders `dug-history-chart` and draws from one sample on | `Components/Common/ResourceHistoryChart.razor:3`, `_hasChart` in its code-behind | confirmed |
| 10 | The Scan History meta counts and order equal the Dashboard strip's | `UI/DashboardScanStripFormatter.cs` `GetStatusCounts`, `FormatCountText` | confirmed |
| 11 | Endpoints reach the page already masked | `ApplicationViewService.cs:2132,2179` (`UrlRedaction.RedactUserInfo`) | confirmed |
| 12 | Tokens `--dug-link`, `--dug-danger`, `--dug-chip-high-fg`, `--dug-border-inner`, `--dug-chart-memory` exist in both themes | `app.css:23-109` | confirmed |
| 13 | MudBlazor `Breakpoint.Sm` turns rows into cards below 960 px (`mud-sm-table`) | `RuntimeContainersRenderTests.RuntimeContainersRenderTableSwitchesToCardsBelow960Px` | confirmed |
| 14 | Record 0082 is unreleased (edited in place) | added in `f055ace`; `git tag --contains f055ace` is empty (latest tag `v1.3.9`) | confirmed |

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `MyImagesRenderShowsHeaderWithoutEyebrowAndPanelMeta`, `MyImagesRenderPanelTitleIsUserNameOrFallback`, `MyImagesRenderLoadingShowsSkeletonWithPanelTitle`, `MyImagesRenderEmptyListShowsEmptyStateWithoutTable` | `MyImagesRenderTests.cs` |
| AC1 | `ObservedImagesRenderShowsHeaderWithoutEyebrowAndPanelMeta`, `ObservedImagesRenderEmptyListShowsEmptyStateWithoutTable` | `ObservedImagesRenderTests.cs` |
| AC1 | `SharedBaseImagesRendersSharedBaseImagesHeadingAsync` (adapted: header, tab title, meta), existing `SharedBaseImagesWithoutEntriesRendersEmptyStateAsync` | `SharedBaseImagesRenderTests.cs` |
| AC1 | `DockerInstancesRenderShowsHeaderWithoutEyebrowAndPanelMeta`, `DockerInstancesRenderEmptyListShowsEmptyStateWithoutTable` | `DockerInstancesRenderTests.cs` |
| AC1 | `ScanHistoryRenderShowsHeaderWithoutEyebrowAndPanelMeta`, `ScanHistoryRenderEmptyListShowsEmptyStateWithoutTable` | `ScanHistoryRenderTests.cs` |
| AC1 | `ListPageMetaFormatterFormatMyImagesMetaCountsRunningImages`, `ListPageMetaFormatterFormatDockerInstancesMetaSumsContainers`, `ListPageMetaFormatterFormatScanHistoryMetaListsCountsInOrder`, `ListPageMetaFormatterFormatScanHistoryMetaLeavesOutOtherStatuses` (each with singular and plural rows) | `ListPageMetaFormatterTests.cs` |
| AC2 | `MyImagesRenderShowsColumnHeadsInOrder`, `MyImagesRenderRunningCellShowsWordingWithoutChip` (0, 1, 2), `MyImagesRenderBaseRuntimeCellWithAndWithoutWarning`, `MyImagesRenderNameCellWithoutDescriptionShowsLinkOnly` | `MyImagesRenderTests.cs` |
| AC2 | `ObservedImagesRenderShowsColumnHeadsInOrder`, `ObservedImagesRenderUpdatesCellShowsCountOrDash`, `ObservedImagesRenderBaseRuntimeCellShowsHintOrDash` | `ObservedImagesRenderTests.cs` |
| AC2 | `SharedBaseImagesRenderShowsColumnHeadsInOrder`, `SharedBaseImagesRenderParentAndContainerCellsShowFallbacks`, `SharedBaseImagesRenderContainerCellLinksToDetailWithInstance` | `SharedBaseImagesRenderTests.cs` |
| AC2 | `DockerInstancesRenderShowsColumnHeadsInOrder`, `ScanHistoryRenderShowsColumnHeadsInOrder` | `DockerInstancesRenderTests.cs`, `ScanHistoryRenderTests.cs` |
| AC3 | `MyImagesLatestScanStatusChipShowsStatusColorAsync`, `ObservedImagesLatestScanStatusChipShowsStatusColorAsync`, `ScanHistoryScanStatusChipShowsStatusColorAsync` — adapted to the indicator, renamed `…LatestScanShowsIndicatorInToneAsync` / `ScanHistoryStatusShowsIndicatorInToneAsync`, rows `Succeeded` success, `Partial` warning, `NotScanned` neutral | `MyImagesTests.cs`, `ObservedImagesTests.cs`, `ScanHistoryTests.cs` |
| AC3 | `DockerInstancesRenderLatestScanShowsIndicatorInTone` (same rows) | `DockerInstancesRenderTests.cs` |
| AC4 | `VulnerabilityListCellFindingsShowSeverityChipAndCountLine`, `VulnerabilityListCellFailedCheckShowsStatusBesideSeverity`, `VulnerabilityListCellWithoutFindingsShowsStatusChipInTone`, `VulnerabilityListCellNeverScannedShowsNeverScanned`, `VulnerabilityListCellBaseImageWarningOnlyWithAffectedBaseImages`, `VulnerabilityListCellOrdersLinesAndKeepsButtonOutside` | `VulnerabilityListCellTests.cs` |
| AC4 | `VulnerabilityStatusChipsShowsSeverityAndStatusChips` (rows: findings + `Findings detected`, findings + `Failed`, none + `No findings`, null summary) | `VulnerabilityStatusChipsTests.cs` |
| AC4 | the two `RuntimeContainerListFormatter…FormatActiveFindings…` / `…IsStatusShownBesideSeverity…` tests, moved and renamed `VulnerabilityCellFormatter…` with the new parameters | `VulnerabilityCellFormatterTests.cs` |
| AC4 | `MyImagesRenderVulnerabilityCellUsesSharedComponent`, `ObservedImagesRenderVulnerabilityCellUsesSharedComponent`, `RuntimeContainersRenderVulnerabilityCellUsesSharedComponent`; the existing `RuntimeContainersRender…` vulnerability tests unchanged | the three page render test files |
| AC5 | `SharedBaseImagesRenderVulnerabilityCellShowsChipsCountSourceAndMessage`, `SharedBaseImagesRenderFailedCheckShowsStatusBesideSeverity`, `SharedBaseImagesRenderVulnerabilityCellHasNoRescanButton` | `SharedBaseImagesRenderTests.cs` |
| AC6 | `ObservedImagesRenderRegistrationFormShowsLabelsFieldsAndButton`, `ObservedImagesRegistrationWithEmptyRequiredFieldsShowsMessages`, `ObservedImagesRegistrationWhileBusyDisablesButton`; existing registration tests unchanged | `ObservedImagesRenderTests.cs`, `ObservedImagesTests.cs` |
| AC6 | `AppStylesheetListPagesRegisterFormIsOneRowFrom960Px`, `AppStylesheetListPagesRegisterFormStacksBelow960Px`, `AppStylesheetListPagesRegisterButtonIsFullWidthBelow600Px` | `AppStylesheetListPagesTests.cs` |
| AC7 | `DockerInstancesWithAndWithoutScanCompletionRendersUtcOrEmptyAsync` (adapted: latest-scan column, no time line when never completed), `DockerInstancesRenderMemoryMeterOnlyWithHostTotal`, `DockerInstancesRenderMemoryMeterAnnouncesShare` | `DockerInstancesRenderTests.cs` |
| AC7 | `ResourceUsageFormatterGetMemoryPercentReturnsRoundedShare` (rows: 61.4 %, 61.5 %, above 100 %, limit 0, limit negative) | `ResourceUsageFormatterTests.cs` |
| AC7 | `AppStylesheetListPagesMemoryMeterUsesTokensAndSize` | `AppStylesheetListPagesTests.cs` |
| AC8 | `DockerInstancesSingleInstanceWithHistoryRendersResponsiveCharts` (adapted: three `dug-history-chart` charts, no `dug-chart"`, no summary card), `DockerInstancesRenderSingleInstanceWithoutHistoryShowsEmptyHistoryText`, `DockerInstancesRenderSingleInstanceHidesUsageColumns`, `DockerInstancesRenderSingleInstanceWithoutDetailKeepsUsageColumns`; existing `DockerInstancesDetailLoadFailureShowsNoInstanceData` | `DockerInstancesRenderTests.cs` |
| AC9 | `ScanHistoryPageDescriptionNamesOnlyRecordedRunTypes` (adapted to the new text), `ScanHistoryRenderErrorCellIsDangerOnlyForFailedRun`, `ScanHistoryRenderScheduleLineStandsBeforeButton`; existing refresh, schedule and failure tests unchanged | `ScanHistoryTests.cs`, `ScanHistoryRenderTests.cs` |
| AC9 | `AppStylesheetListPagesFailedErrorUsesDangerToken` | `AppStylesheetListPagesTests.cs` |
| AC10 | `AppStylesheetListPagesCardCellsWrapLongValues` (one row per table class), `AppStylesheetListPagesTablesStayInsidePanelFrom960Px`; per page `…RenderTableSwitchesToCardsBelow960Px` (`mud-sm-table`, `data-label` of every cell) | `AppStylesheetListPagesTests.cs`, the five page render test files |
| AC10 | manual: the Product Manager opens the five pages at 390, 768 and 1280 px on a local run of the branch head (*Running the application* in `README.md`), with an image reference carrying a `@sha256:` digest, a stored error message of 300 characters and an endpoint of 80 characters, and with one and with two Docker instances; step 7 Manual test | — |
| AC11 | check: the Reviewer reads `docs/areas/list-pages.md`, the five rows and *Shared display* of `docs/areas/web-ui.md` and record 0082 against the built pages, step 8 | — |

## Approach

Layout and texts are the spec's (S1–S10, N1) and the issue's proportions; the converted Runtime Containers and
Vulnerabilities pages are the pattern (`PageHeader`, `SectionPanel Flush="true"`, `MudTable Breakpoint="Breakpoint.Sm"`
with `Class="section-table dug-list-table {page}-table"`, empty state as today's `empty-state-panel`).

**Shared vulnerability chips and cell.** `VulnerabilityCellFormatter` takes over `FormatActiveFindings` and the
status-beside-severity rule (now on summary and status, so Base Images can use it). `VulnerabilityStatusChips` renders
the chips of S7 and is the one home of that logic: used by `VulnerabilityListCell` and by Base Images.
`VulnerabilityListCell` wraps `VulnerabilityRescanControl` with the markup that `RuntimeContainers.razor:123-151`
has today (leading: chips and count line; trailing: base image chip and summary), its CSS classes renamed from
`runtime-containers-table__chips` / `__findings` to `dug-vulnerability-cell__chips` / `__findings`. Runtime
Containers, My Images and Observed Images render it; their old inline cells, the compact `VulnerabilitySeverityChips`
on the three lists and both `GetVulnerabilityStatusColor` helpers go.

**Metas.** `ListPageMetaFormatter` builds the three computed metas with `DashboardTextFormatter.FormatCount`; Scan
History joins `DashboardScanStripFormatter.GetStatusCounts` / `FormatCountText` with ` · `. Observed Images and Base
Images call `FormatCount` in markup.

**Scan statuses.** `ScanStatusIndicator Status=…` replaces every `MudChip` scan status on the five pages; the time
or message line below it is a muted `span` only when not empty.

**My Images.** `GetSectionTitle` returns the trimmed user name, or `Images from Docker account`; the skeleton gets the
same title. Running cell: `FormatCount(n, "container", "containers")` or muted `Not running`.

**Observed Images form.** A CSS grid `register-image-form` (`1fr 2fr 2fr auto`, `align-items: end`, from 960 px; one
column below; button full width below 600 px). Each field gets an explicit `<label for>` above it, tied to the
input's `id` through `UserAttributes`, without MudBlazor's floating label; `(optional)` is a muted `span` inside the
`Description` label. Validation, `_isBusy`, the alert and navigation code stay untouched. The formats hint stays below
the row.

**Docker Instances.** `GetMemoryPercent` rounds `usage / limit × 100` half away from zero; the meter is
`<div class="dug-meter" role="img" aria-label="{p} percent of host memory"><div class="dug-meter__fill"
style="width: {min(p,100)}%">`, rendered only when the percent is not null. The single-instance panel reuses the
`dug-usage` cells and `ResourceHistoryChart` exactly as `RuntimeContainerDetail.razor:212-235` does, with today's
empty-history text below; the summary cards, the *Usage history* section, `MudChart`, `ResourceUsageChartBuilder` and
the `.dug-chart` rules are deleted. A modifier `docker-instances-table--single` carries the widths of the five
remaining columns.

**Scan History.** The action is a flex row in `PageHeader.Actions`: the 13 px muted schedule line, then the button.
The error cell gets `scan-history-table__error--failed` (`--dug-danger`) only for status `Failed`.

**CSS (`app.css`).** One shared block for `.dug-list-table`: below 960 px cells `min-width: 0`, `overflow-wrap:
anywhere`, labels `flex-shrink: 0` (the rules #457 needed per page, written once here); from 960 px `table-layout:
fixed; width: 100%`, so a table never widens its panel. Per page only the column widths (the issue's proportions as
percentages), the endpoint's monospace, the meter and the form grid. Colors only through tokens.

Early draft PR: no

## Options considered

1. **Shared cell with scalar parameters (chosen)** vs. **an interface over both list item types** — the interface
   changes two persisted view-data classes for a rendering concern; seven parameters are within the rules.
2. **Count line `{count} active · {message}` (issue wording)** vs. **the #455 breakdown (chosen)** — record 0082,
   option 4.
3. **Base Images: one chip as the issue words it** vs. **the shared chips (chosen)** — record 0082, option 2.
4. **Keep `ResourceUsageChartBuilder` for later use** — rejected: no caller remains, dead code.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Components/Common/VulnerabilityListCell.razor(.cs)`, `VulnerabilityStatusChips.razor(.cs)` | new |
| DockerUpdateGuard | `UI/VulnerabilityCellFormatter.cs`, `UI/ListPageMetaFormatter.cs` | new |
| DockerUpdateGuard | `UI/RuntimeContainerListFormatter.cs` | two methods and their helper move out |
| DockerUpdateGuard | `UI/ResourceUsageFormatter.cs` | `GetMemoryPercent` |
| DockerUpdateGuard | `UI/ResourceUsageChartBuilder.cs` | deleted |
| DockerUpdateGuard | `Components/Pages/MyImages`, `ObservedImages`, `SharedBaseImages`, `DockerInstances`, `ScanHistory` `.razor(.cs)`; `RuntimeContainers.razor` | rewritten markup; helpers removed |
| DockerUpdateGuard | `wwwroot/app.css` | list-table, meter, form rules; `.dug-chart` and old runtime cell class rules removed |

## Signatures (for the Dev's skeleton)

New public partial class VulnerabilityListCell in Components/Common; each property is a [Parameter] with get and set:
- `VulnerabilityListCell.ImageVersionId` — Guid
- `VulnerabilityListCell.Status` — string?
- `VulnerabilityListCell.SeveritySummary` — VulnerabilitySeveritySummaryViewData?
- `VulnerabilityListCell.CheckedAtUtc` — DateTimeOffset?
- `VulnerabilityListCell.ActiveBaseImageFindingCount` — int
- `VulnerabilityListCell.BaseImageSummary` — string?
- `VulnerabilityListCell.OnRescanned` — EventCallback

New public partial class VulnerabilityStatusChips in Components/Common, [Parameter] properties:
- `VulnerabilityStatusChips.Status` — string?
- `VulnerabilityStatusChips.SeveritySummary` — VulnerabilitySeveritySummaryViewData?

New internal static class VulnerabilityCellFormatter in UI:
- `public static string FormatActiveFindings(VulnerabilitySeveritySummaryViewData summary)`
- `public static bool IsStatusShownBesideSeverity(VulnerabilitySeveritySummaryViewData summary, string? status)`

New internal static class ListPageMetaFormatter in UI:
- `public static string FormatMyImagesMeta(IReadOnlyList<ObservedImageListItemData> images)`
- `public static string FormatDockerInstancesMeta(IReadOnlyList<DockerInstanceListItemData> instances)`
- `public static string FormatScanHistoryMeta(IReadOnlyList<ScanHistoryItemData> scans)`

ResourceUsageFormatter gains:
- `public static int? GetMemoryPercent(long usageBytes, long limitBytes)`

The internal static GetSectionTitle of My Images keeps its signature; its result changes (*Approach*).

- Deleted: `RuntimeContainerListFormatter.FormatActiveFindings(VulnerabilitySeveritySummaryViewData summary)`
- Deleted: `RuntimeContainerListFormatter.IsStatusShownBesideSeverity(RuntimeContainerListItemData container)`
- Deleted: the private `GetVulnerabilityStatusColor(string? status, VulnerabilitySeveritySummaryViewData? severitySummary)` of My Images, Observed Images and Base Images
- Deleted: the class `ResourceUsageChartBuilder`

The skeleton leaves the pages' markup untouched (the tests of the new layout fail on it); only the members above get
skeleton bodies. The deletions are made in mode implement, so the existing tests compile in step 5.

## Test files

New: `VulnerabilityListCellTests.cs`, `VulnerabilityStatusChipsTests.cs`, `VulnerabilityCellFormatterTests.cs`,
`ListPageMetaFormatterTests.cs`, `ResourceUsageFormatterTests.cs`, `MyImagesRenderTests.cs`,
`ObservedImagesRenderTests.cs`, `ScanHistoryRenderTests.cs`, `AppStylesheetListPagesTests.cs`; extended:
`SharedBaseImagesRenderTests.cs`, `DockerInstancesRenderTests.cs`, `RuntimeContainersRenderTests.cs` (all under
`src/Tests/DockerUpdateGuard.Tests/`).

Existing test code the change affects, adapted by the Tester in step 5:
- `MyImagesTests.cs`: the two `GetSectionTitle` tests (new result); the two `GetVulnerabilityStatusColor` tests and
  their reflection field deleted; the chip test adapted (AC3).
- `ObservedImagesTests.cs`, `ScanHistoryTests.cs`: the chip tests adapted (AC3); `ScanHistoryPageDescription…` adapted.
- `SharedBaseImagesRenderTests.cs`: the heading test adapted.
- `DockerInstancesRenderTests.cs`: line 62's `dug-chart` assertion replaced by `dug-history-chart` charts and
  `Assert.DoesNotContain("dug-chart\"", …)` as `RuntimeContainerDetailRenderTests.cs:96`; the scan-completion test
  moved to the column.
- `RuntimeContainerListFormatterTests.cs`: its two vulnerability tests move to `VulnerabilityCellFormatterTests.cs`.
- `ResourceUsageChartBuilderTests.cs`: deleted with the class (Tester, step 6, after the Dev's deletion).
- Persistent-state tests of the five pages: unchanged (they assert names and the `Base image overview` title, which stay).

Files no unit test can cover: none.

## Areas

- `docs/areas/list-pages.md` (775 words, +1300 words): *Scope* names all list pages; sections My Images, Observed
  Images, Base Images, Docker Instances, Scan History, *Vulnerability cell*; *Layout* extended by the shared card and
  wrapping rule; *Related decisions* gains 0082.
- `docs/areas/web-ui.md` (4960 words, −150 words): five rows of *Pages and routes* shortened to a link to List pages;
  the runtime-list line of *Shared display* points to the cell in List pages; the scan-status chip sentence (line 40)
  names only the detail pages; `Shared Base Images` → `Base Images` (lines 30, 87, 299 page name only, the error
  prefix stays); the 0082 entry of *Related decisions* moves to List pages.

## Documentation updates

All by the Dev, once the code is green:
- `docs/areas/list-pages.md`, `docs/areas/web-ui.md`: as *Areas*.
- `docs/areas/README.md`: the List pages index row names all list pages.
- `README.md` line 24: `Shared Base Images` → `Base Images`.
- `docs/decisions/0082-…`: status `Accepted` once built, wording checked against the code.

## Architecture check

No guarantee of `docs/ARCHITECTURE.md` or `.squad/project.md` is touched: no new route, service, query or view-model
field; persistent component state, masking (0005) and UTC timestamps (0058) stay.

## Security considerations

- [x] no limits.
- [x] none: no new message source; stored errors and messages are rendered as text, as today.

The `.razor` changes make the Dev run the *Image build check* (`.squad/stack.md`) before the review.

## Decision records

- `docs/decisions/0082-the-runtime-container-list-names-the-highest-active-severity-and-keeps-a-failed-checks-status-beside-it.md`
  (Proposed, unreleased, extended in place to the shared cell and Base Images; file name kept).

## Out of scope / follow-ups

The detail pages' scan status chips (`ScanStatusDisplayFormatter`) belong to 9/9.

## Challenge notes

Devil's Advocate, mode plan, feature #458 (specs/feature-458-list-pages/plan.md, tasks.md, spec.md)

I checked the plan's verified facts against the code and found no major problems. These all hold:
- Fact 3: the cell is inline at RuntimeContainers.razor:122-151. FormatActiveFindings and IsStatusShownBesideSeverity are at RuntimeContainerListFormatter.cs:29,47.
- Fact 4: GetSectionTitle and the skeleton fallback (MyImagesTests.cs:53,70; MyImages.razor:22).
- Fact 5: `1 containers` comes from MyImages.razor:62.
- Fact 8: ResourceUsageChartBuilder is used only by DockerInstances.razor and its own test. The AppStylesheet tests reference only the `--dug-chart-*` tokens, never `.dug-chart`.
- Fact 9: ResourceHistoryChart sorts its own samples (ResourceHistoryChart.razor.cs:142), so the newest-first instance history from ApplicationViewService.cs:1069-1077 is safe.
- Fact 10: DashboardScanStripFormatter.cs:22,33-52 gives the order succeeded, running, pending, partial, failed, in lower case.
- Fact 14: no tag contains f055ace, so record 0082 is still unreleased.

Two more facts hold:
- The shared cell's count line does not change the count. ActiveVulnerabilityFindingCount is the TotalCount of the same summary (ApplicationViewService.cs:1481-1482).
- `NotScanned` and `Partial` take the neutral and warning tones (StatusToneFormatter.cs:24-31).

Minor objections (instructions for the Dev and Tester):

1. **minor: mobile card layout for cells with more than one line.** Below 960 px, `.section-table` cells are a row with `justify-content: space-between; align-items: center` (app.css:1516-1523). Only Runtime Containers turns its multi-line cells into a column (app.css:1526-1532). The same page also stretches the rescan control to full width (app.css:1540, scoped to `runtime-containers-table__vulnerabilities`). The plan's shared `.dug-list-table` block names only `min-width: 0`, `overflow-wrap` and label `flex-shrink`. Without more rules, these cells would put their parts side by side in the card: Name with description, Latest scan with message or time, Base runtime, Parent images, Runtime containers, Memory with meter, and the shared vulnerability cell.
   - Instruction: add both rules to the shared `.dug-list-table` block, or to a `dug-vulnerability-cell` rule: the column stacking for these cells, and full width for the rescan control.
   - Assert both in `AppStylesheetListPagesTests` (`AppStylesheetListPagesCardCellsWrapLongValues` or a sibling test).
   - Why minor: the Dev can do this without a plan change, but AC10 at 390 px depends on it.

2. **minor: tie each form label to the `<input>`, not to MudBlazor's wrapper.** The plan sets the field id "through `UserAttributes`". MudBlazor 9.14.0 has a dedicated `MudBaseInput<T>.InputId` ("The ID of the input element", MudBlazor.xml:2254). An `id` passed through UserAttributes may end up on a wrapper element instead (MudBlazor.xml:2589-2594).
   - Instruction: use `InputId` for the Name, Image reference and Description fields.
   - In `ObservedImagesRenderRegistrationFormShowsLabelsFieldsAndButton`, assert that each `label[for]` matches the `id` of an `input` element.
   - Why minor: it is a wiring detail, not a scope change.

3. **minor: the button can drift when a required-field message appears.** The plan aligns the form grid with `align-items: end`. MudTextField shows its validation message under the input, inside the field's own element. When `Name` or `Image reference` shows its required-field message, that cell gets taller. The other fields and the `Register and scan` button then line up with the bottom of the message, not with the inputs.
   - Instruction: line the button up with the inputs, for example `align-items: start` and a top offset on the button equal to the label height, so a message only lengthens its own cell.
   - Name the rule you chose in `AppStylesheetListPagesRegisterFormIsOneRowFrom960Px`.
   - Why minor: it only affects the form's look; the issue's "aligned with the fields" stays the target.
