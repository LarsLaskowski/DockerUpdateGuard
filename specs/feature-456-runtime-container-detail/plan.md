# Plan: Runtime Container detail with a details column

Source: Issue #456 | [spec.md](spec.md)
Tier: standard — a UI behavior change (new layout, a rescan on a new page, shared chart and tone mapping) that creates, changes or removes no security control
Security areas touched: Container actions (`Components/Pages/RuntimeContainerDetail.razor`: the section is moved and restyled; offered actions, confirmation, execution and recorded runs unchanged)

## Problem / root cause

See [spec.md](spec.md), *Problem*.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | Each available candidate carries `IsRecommended` (tag equals the evaluation's recommended tag); the available update version derives from it | `UI/ApplicationViewService.cs:1127`, `Images/RuntimeContainerScanOrchestrator.cs:1307`, `UI/TagCandidateViewHelper.cs:122` | confirmed |
| 2 | The detail page has no rescan; `VulnerabilityRescanControl` rescans by `ImageVersionId`, logs `VulnerabilityRescan`, prefix `Vulnerability rescan failed`, invokes `OnRescanned` inside its `try` | `RuntimeContainerDetail.razor`; `VulnerabilityRescanControl.razor.cs:87-125` | confirmed |
| 3 | The control prints `Checked …` or `Never scanned` itself and has only an icon button | `VulnerabilityRescanControl.razor`, `.razor.cs:77` | confirmed |
| 4 | `RuntimeContainerDetailViewData` has no image version id; `ContainerSnapshot.ImageVersionId` exists | `UI/RuntimeContainerDetailViewData.cs`; `DockerUpdateGuard.Data/Entities/ContainerSnapshot.cs:23` | confirmed |
| 5 | The page has a `GetScanStatusColor` helper (issue) | its helpers are `GetUpdateStateColor`, `GetActionStatusColor`, `GetBaseRuntimeAlertColor` (`RuntimeContainerDetail.razor.cs:153-196`); scan chips use the shared `ScanStatusDisplayFormatter` (`.razor:485`), which other pages keep | refuted |
| 6 | The shared tone map has no `Requested`; the action history shows it orange today | `UI/StatusToneFormatter.cs:22-44`; `RuntimeContainerDetailTests.cs:743` | confirmed |
| 7 | The list's `BuildSparklinePath` draws one value at mid-height over the full width and equal values at the bottom (range 1); it scales each series alone; history arrives newest first | `RuntimeContainers.razor.cs:204-270`; `ApplicationViewService.cs:1053` | confirmed |
| 8 | `PageHeader.Description` is plain text only | `Components/Common/PageHeader.razor(.cs)` | confirmed |
| 9 | The history window is a fixed 24 h, at most 48 samples | `ApplicationViewService.cs:55,1054` | confirmed |
| 10 | `.dug-chart` (280 px) stays in use on Docker Instances | `DockerInstances.razor:82-109`, `app.css:525` | confirmed |
| 11 | `docs/areas/web-ui.md` holds 4977 words; released record 0060 (v1.3.11) links its anchor `#container-actions-section` | word count; `git tag --contains 856667a` | confirmed |
| 12 | The tables already switch to cards below 960 px; the page content is 912 px wide at a 960 px window | `app.css:1172`, page padding `app.css:323` | confirmed |
| 13 | Blazor Server protects persisted component state, so the restored `ImageVersionId` is not client-editable | to verify: Security, step 3 plan review, against ASP.NET Core's persistent component state (the list page persists `ImageVersionId` the same way) | unverified |

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `RuntimeContainerDetailHeaderShowsBreadcrumbChipsAndInstanceLink`; `RuntimeContainerDetailHeaderWithoutVersionShowsStateOnly` (DataRow: `Not evaluated`/`Exited` neutral) | `RuntimeContainerDetailRenderTests.cs` |
| AC1 | `PageHeaderDescriptionContentRendersFragment`; `PageHeaderAllPartsRendersDescriptionActionsBreadcrumbAndTitleContent` (kept: plain text) | `PageHeaderTests.cs` |
| AC2 | `RuntimeContainerDetailWithoutDetailShowsGenericHeader` (DataRow: not found, load failure) | `RuntimeContainerDetailTests.cs` |
| AC3 | `RuntimeContainerDetailDetailsPanelListsEntriesInOrder`; `RuntimeContainerDetailDetailsPanelHidesConditionalEntries`; `RuntimeContainerDetailBaseRuntimeEntryChipTone` (DataRow linked/unlinked) | `RuntimeContainerDetailRenderTests.cs` |
| AC3 | `VulnerabilityAssessmentCardEmbeddedRendersWithoutFrameAndLabel` | `VulnerabilityAssessmentCardTests.cs` |
| AC4 | `RuntimeContainerDetailRescanRefreshesImageVersionAndReloadsAsync`; `RuntimeContainerDetailFailedRescanShowsFixedReasonAndLogsAsync`; `RuntimeContainerDetailRescanErrorIsNotShownAfterRouteChangeAsync` | `RuntimeContainerDetailTests.cs` |
| AC4 | `VulnerabilityRescanControlWithButtonTextRendersLabelledTextButton`; `VulnerabilityRescanControlWithoutCheckedAtTextShowsNoCheckedLine` | `VulnerabilityRescanControlTests.cs` |
| AC5 | `RuntimeContainerDetailUsageCellsShowValuesAndCharts`; `RuntimeContainerDetailUsageWithoutSamplesShowsNoChartAndEmptyText` | `RuntimeContainerDetailRenderTests.cs` |
| AC5 | `ResourceHistoryChartShowsRangeLine` (DataRow per kind); `ResourceHistoryChartDrawsSamplesOldestFirst` | `ResourceHistoryChartTests.cs` |
| AC6 | `ResourceHistoryChartLineKindRendersLabelledImageWithLineAndArea`; `ResourceHistoryChartNetworkDrawsTwoLinesOnOneScale`; `ResourceHistoryChartWithoutSamplesRendersNothing` | `ResourceHistoryChartTests.cs` |
| AC6 | `SparklinePathBuilderSingleValueDrawsMidHeightLine`; `SparklinePathBuilderEqualValuesDrawMidHeightLine`; `SparklinePathBuilderUsesFrameScale`; `SparklinePathBuilderAreaPathClosesToBottom`; `SparklinePathBuilderEmptyValuesReturnEmptyPath`; `SparklinePathBuilderMultipleValuesUseCubicSegments` | `SparklinePathBuilderTests.cs` |
| AC6 | `AppStylesheetHistoryChartIs72PixelsHighInChartTokens` | `AppStylesheetRuntimeContainerDetailTests.cs` |
| AC7 | `RuntimeContainerDetailCandidatesWithoutPreferenceShowNoneLine`; `RuntimeContainerDetailCandidatesWithPreferenceShowSelectedChipAndClearButton`; `RuntimeContainerDetailCandidatesMarkRecommendedCandidate`; the existing save/clear tests (adapted) | `RuntimeContainerDetailRenderTests.cs`, `RuntimeContainerDetailTests.cs` |
| AC8 | `RuntimeContainerDetailMainColumnShowsPanelsInOrder` (DataRow with/without actions); `RuntimeContainerDetailVulnerabilityFindingsMetaText` (DataRow checked/never) | `RuntimeContainerDetailRenderTests.cs` |
| AC8 | `RuntimeContainerDetailScanHistoryShowsStatusIndicatorAsync` (replaces `…ScanHistoryChipShowsStatusColorAsync`) | `RuntimeContainerDetailTests.cs` |
| AC9 | `RuntimeContainerDetailDetailsPanelPrecedesMainColumn` | `RuntimeContainerDetailRenderTests.cs` |
| AC9 | `AppStylesheetDetailLayoutPlacesDetailsRightFrom960Pixels` | `AppStylesheetRuntimeContainerDetailTests.cs` |
| AC10 | manual: the Product Manager opens a container detail at 390, 768 and 1280 px and during a slow load, on a local run of the branch head (*Running the application* in `README.md`), step 7 Manual test; plus `DetailPageSkeletonRendersHeaderAndTwoColumns` (`DetailPageSkeletonTests.cs`) and `AppStylesheetUsageCellsStackBelow960Pixels` (`AppStylesheetRuntimeContainerDetailTests.cs`) | — |
| AC11 | `StatusToneFormatterGetStatusToneKnownValueReturnsTone` (DataRow `Requested` → Warning added) | `StatusToneFormatterTests.cs` |
| AC11 | `RuntimeContainerDetailActionHistoryShowsStatusChipInItsToneAsync` (replaces `…InItsColorAsync`, same five DataRows as tone classes) | `RuntimeContainerDetailTests.cs` |
| AC11 | `RuntimeContainerDetailRestoredStateCarriesImageVersionId` | `RuntimeContainerDetailPersistentStateTests.cs` |
| AC11 | `ApplicationViewServiceRuntimeContainerDetailCarriesImageVersionIdAsync` | `ApplicationViewServiceTests.cs` |
| AC12 | check: the Reviewer compares `docs/areas/detail-pages.md`, `web-ui.md` and `vulnerabilities.md` with the built page in step 8 | — |

## Approach

Early draft PR: no

**Layout** (from the spec; the Tester decides nothing): `PageHeader` (breadcrumb, title, chips in `TitleContent`, description via the new `DescriptionContent`), the page error alert, then `div.dug-detail` holding `aside.dug-detail__aside` (the *Details* `SectionPanel`, first in markup) and `div.dug-detail__main` (panels in S7 order). CSS: one column below 960 px; from 960 px a grid `minmax(560px, 1fr) 320px` with a 24 px gap, aside in column 2, both in row 1, aside top-aligned. Details is a `<dl>`: each entry a `div.dug-detail-list__entry` with `dt` (13 px, muted), `dd` value (semibold) and muted lines, separated by `--dug-border-inner`. Text of the update chip and the *Update assessment* value comes from one private static `FormatUpdateState(status, version)` of the page (`{status} · {version}` or `{status}`).

**Shared pieces**
- `SparklinePathBuilder` (`UI/`) takes over the list's path code (cubic smoothing, invariant coordinates): one value → full-width line at mid-height; `Minimum == Maximum` → every point at mid-height; scale from a `SparklineFrame` (width, height, padding, minimum, maximum; `SparklineFrame.ForValues` scales to the given values). `BuildAreaPath` closes the line to the bottom edge. The list calls it with `ForValues(100, 26, 2, series)` per series; its private `BuildSparklinePath` and `FormatSvgCoordinate` go.
- `ResourceHistoryChart` (`Components/Common`): parameters `History` and `Kind`; orders the samples oldest first; renders nothing for no samples or `Kind` `NotSet`; else `div.dug-history-chart` with an `svg` (`role="img"`, `aria-label` `{CPU|Memory|Network} history, last 24 hours`, `viewBox="0 0 100 72"`, `preserveAspectRatio="none"`, every path `vector-effect="non-scaling-stroke"`): CPU/memory an area path (`--fill` token) plus a line path; network two line paths (rx, tx) on one frame over both series. Below it `span.dug-history-chart__range`: `Min {FormatCpuPercent} · max {…}`, `Min {FormatBytes} · max {…}` (memory used), `Max {FormatBytesPerSecond(rx)} ↓ / {…(tx)} ↑`.
- `DetailPageSkeleton` (`Components/Common`): a header skeleton (breadcrumb, title, description lines) and the `dug-detail` grid with one aside panel and two main panels of `MudSkeleton`s; the page shows it instead of `TableSkeleton`.
- `PageHeader.DescriptionContent` wins over `Description` when set, in the same `p.dug-page-header__description`.
- `VulnerabilityRescanControl`: `ButtonText` set → an outlined default-color `MudButton` with that text and `aria-label="Rescan vulnerabilities"` instead of the icon button (no tooltip); `ShowCheckedAt` false → no checked text and no `Never scanned`. Defaults keep the list pages unchanged.
- `VulnerabilityAssessmentCard.Embedded` → the same content without the `summary-card` paper and its label.
- `StatusToneFormatter`: `["Requested"] = StatusTone.Warning`.
- `RuntimeContainerDetailViewData.ImageVersionId` from `latestSnapshot.ImageVersionId` in `CreateRuntimeContainerDetail`.

**Page.** *Vulnerabilities* entry: card `Embedded` with `ShowCheckedAt` and, at its right, `<VulnerabilityRescanControl @key="RouteKey" ImageVersionId=… ButtonText="Rescan" ShowCheckedAt="false" OnRescanned="HandleRescannedAsync" />`; the `@key` gives every route a fresh control, so an earlier route's error never shows (E7); `HandleRescannedAsync` awaits `LoadAsync` (a failing reload reaches the control's catch: the rescan's prefix, as for Select). Chips: `StatusChip` with `StatusToneFormatter.GetStatusTone` everywhere (runtime, update, action run, base image chain with its severity summary); base runtime tone inline (`LinkedObservedImageId.HasValue ? Warning : Info`); `Recommended` Success, `Selected` Info. Scan history: `ScanStatusIndicator`. *Container actions*: a `SectionPanel` with the description as `p.dug-panel__lead` (muted), everything else as today. Candidates: `HeaderContent` = `Clear selection` with a stored preference; lead line, then the fixable chip (today's condition, `StatusChip` Info), then the table; `Published` `TimestampFormatter.FormatOptional` or `—`. *Vulnerability findings* `SectionPanel Flush`. Empty states keep today's texts. Not found / failed load: `PageHeader Title="Runtime Container Detail"` with the breadcrumb link only. Usage cells: `div.dug-usage` grid `repeat(auto-fit, minmax(220px, 1fr))`, hairlines between cells, one column below 960 px; value 24 px semibold `--dug-font-display`.

The Dev runs the *Image build check* (`.razor` and `app.css` change) before the review.

## Options considered

- Chart: MudBlazor's line chart with axes switched off, or a second SVG copy beside the list's — lost; see record 0083.
- Rescan: a new detail-only rescan component — lost: it would copy the control's error handling and logging; two additive parameters keep one implementation.
- Area document: extending `web-ui.md` (past 5000 words) or moving its *Container actions section* (released record 0060 links that anchor) — lost to a new area *Detail pages* that the other detail pages (9/9) join.
- Action-history status: exempting it from the shared tones — lost (spec, *Challenge*, Major 1).

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Components/Pages/RuntimeContainerDetail.razor(.cs)` | rewritten as *Approach*; three color helpers deleted; `FormatUpdateState`, `HandleRescannedAsync` added |
| DockerUpdateGuard | `Components/Pages/RuntimeContainers.razor.cs` | sparkline paths through `SparklinePathBuilder` |
| DockerUpdateGuard | `Components/Common/ResourceHistoryChart.razor(.cs)`, `DetailPageSkeleton.razor(.cs)` | new |
| DockerUpdateGuard | `Components/Common/PageHeader`, `VulnerabilityRescanControl`, `VulnerabilityAssessmentCard` (`.razor` and `.razor.cs`) | additive parameters |
| DockerUpdateGuard | `UI/SparklinePathBuilder.cs`, `UI/SparklineFrame.cs`, `UI/ResourceHistoryChartKind.cs` | new |
| DockerUpdateGuard | `UI/StatusToneFormatter.cs`, `UI/RuntimeContainerDetailViewData.cs`, `UI/ApplicationViewService.cs` | `Requested`; `ImageVersionId` |
| DockerUpdateGuard | `wwwroot/app.css` | `dug-detail*`, `dug-detail-list*`, `dug-usage*`, `dug-history-chart*`, `dug-panel__lead` |

## Signatures (for the Dev's skeleton)

- `public Guid ImageVersionId { get; set; }` on `RuntimeContainerDetailViewData`
- `[Parameter] public RenderFragment? DescriptionContent { get; set; }` on `PageHeader`
- `[Parameter] public string? ButtonText { get; set; }` and `[Parameter] public bool ShowCheckedAt { get; set; } = true;` on `VulnerabilityRescanControl`
- `[Parameter] public bool Embedded { get; set; }` on `VulnerabilityAssessmentCard`
- `public enum ResourceHistoryChartKind { NotSet = 0, Cpu, Memory, Network }` in `DockerUpdateGuard.UI`, each value documented
- `public partial class ResourceHistoryChart` in `DockerUpdateGuard.Components.Common` with `[Parameter, EditorRequired] public IReadOnlyList<ResourceUsagePointViewData> History { get; set; } = [];` and `[Parameter] public ResourceHistoryChartKind Kind { get; set; }`
- `public partial class DetailPageSkeleton` in `DockerUpdateGuard.Components.Common`, no parameters
- `internal sealed class SparklineFrame` in `DockerUpdateGuard.UI` with `public double Width { get; init; }`, `public double Height { get; init; }`, `public double Padding { get; init; }`, `public double Minimum { get; init; }`, `public double Maximum { get; init; }` and `internal static SparklineFrame ForValues(double width, double height, double padding, IEnumerable<double> values)`
- `internal static class SparklinePathBuilder` in `DockerUpdateGuard.UI` with `internal static string BuildLinePath(IReadOnlyList<double> values, SparklineFrame frame)` and `internal static string BuildAreaPath(IReadOnlyList<double> values, SparklineFrame frame)`

Deleted: RuntimeContainers.BuildSparklinePath and RuntimeContainers.FormatSvgCoordinate; RuntimeContainerDetail.GetUpdateStateColor, GetActionStatusColor and GetBaseRuntimeAlertColor are removed.

The page's two private helpers are described in *Approach*. All names were checked against *Writing code*: no nested type,
no forbidden enum suffix, at most four parameters, no keyword names.

## Test files

`RuntimeContainerDetailRenderTests.cs`, `RuntimeContainerDetailTests.cs`, `RuntimeContainerDetailPersistentStateTests.cs`, `ResourceHistoryChartTests.cs` (new), `SparklinePathBuilderTests.cs` (new), `DetailPageSkeletonTests.cs` (new), `AppStylesheetRuntimeContainerDetailTests.cs` (new), `PageHeaderTests.cs`, `VulnerabilityRescanControlTests.cs`, `VulnerabilityAssessmentCardTests.cs`, `StatusToneFormatterTests.cs`, `ApplicationViewServiceTests.cs` — all in `src/Tests/DockerUpdateGuard.Tests/`.

Existing test code to adapt (Tester): `RuntimeContainerDetailRenderTests.RuntimeContainerDetailWithHistoryRendersResponsiveChartsAndUsageCards` (asserts `dug-chart`, `summary-value`) and `…WithSelectionAndScanHistoryRendersUtcTimestampsAsync` (preference line); in `RuntimeContainerDetailTests` `FindActionSection` (`.section-paper` + `h5` → `.dug-panel` + `h2`), the action and scan history chip tests (above), and every selector on `.section-paper`/`.summary-card`; the three reflection tests of `RuntimeContainersTests` and its `_buildSparklinePathMethod` move to `SparklinePathBuilderTests`. `ScanStatusChipAssert` and `DetailPageAssert` stay as they are (other pages use them). A list test with equal sparkline values, if any, now expects mid-height.

Files no unit test can cover: none.

## Areas

- New area **Detail pages** — `docs/areas/detail-pages.md (+450 words)`: scope "Layout and contents of the detail pages: header, details column, panels in order, resource history charts"; not here: routes, actions table, shared display, errors (Web UI), how values are computed (feature areas). Index row in `docs/areas/README.md`.
- `docs/areas/web-ui.md (-30 words)`; `docs/areas/vulnerabilities.md (+5 words)`.

## Documentation updates

All by the Dev, once green:
- `docs/areas/detail-pages.md` (new, from `_template.md`): the Runtime Container detail as built — header, two columns and their order, the *Details* entries and conditions, the main panels in order with their meta texts, the usage cells, the chart (no axes, 72 px, tokens, mid-height flat line, range line), skeleton; related decision 0083. Index row in `docs/areas/README.md`.
- `docs/areas/web-ui.md`: *Pages and routes* row of the detail → one sentence linking Detail pages; *Actions* `Rescan (per image)` *Where* adds "Runtime Container detail (text button `Rescan`, without its own last-check line)"; *General* scan status chip list drops "runtime container"; *Shared display* orange list adds `Requested`; *Container actions section* "directly after the container summary" → "as the first panel of the main column ([Detail pages](detail-pages.md))", heading → panel title with the description as a muted line; *Related decisions* adds 0083; *Not here* adds Detail pages.
- `docs/areas/vulnerabilities.md:47`: the manual rescan also from the runtime container detail page.
- `docs/ARCHITECTURE.md` §9 *Components\Common*: add the resource history chart and the detail page skeleton, linking record 0083.

## Architecture check

No guarantee of `.squad/project.md` or `docs/ARCHITECTURE.md` changes: the page still reads only `IApplicationViewService`, container actions keep their service, confirmation and interactive-only availability check, and the rescan uses the existing scoped enrichment call.

## Security considerations

- [x] No limits: no parsed input changes.
- [x] Exceptions reaching the user: a rescan or its reload failure → `Vulnerability rescan failed: {fixed reason}` (`FailureReason.FromException`); select/clear/actions unchanged. Never the exception text.
- The rescan acts on the server-loaded `ImageVersionId` of the shown container, as the list page does (fact 13).

## Decision records

- `docs/decisions/0083-resource-histories-are-drawn-as-svg-sparklines-from-one-shared-path-builder.md` (Proposed)

## Out of scope / follow-ups

- Moving the Docker Instances charts to `ResourceHistoryChart` and dropping `ResourceUsageChartBuilder` and `.dug-chart` (8/9); the other detail pages into *Detail pages* (9/9).

## Challenge notes

Plan challenge (mode `plan`) for specs/feature-456-runtime-container-detail: /home/user/DockerUpdateGuard/specs/feature-456-runtime-container-detail/plan.md

The plan holds up. I checked its factual claims and they are correct:
- `RuntimeContainerDetail.razor.cs:153-196` has the helpers it lists, and `GetScanStatusColor` does not exist.
- `StatusToneFormatter.cs` has no `Requested` entry.
- The list's `BuildSparklinePath` (`RuntimeContainers.razor.cs:216-260`) uses 100/26/2, draws a single value as `M 0,13 L 100,13`, and uses range 1 when all values are equal.
- `CreateRuntimeContainerDetail` (`ApplicationViewService.cs:1851`) has `latestSnapshot` in scope.
- `PageHeader.razor` renders `Description` as plain text only.
- `TagCandidateViewData.IsRecommended` exists.
- The drawer is `Temporary`, so the 912 px content at 960 px stands.

Tier `standard` with Security's plan review is right under *Tiers*. There are no major objections, only five minor ones for the Dev and Tester.

**Minor objections (for the plan's Challenge notes):**

1. **Minor — the *Base image vulnerabilities* chip tone.** Give the Details entry's `Findings detected` chip a fixed `StatusTone.Warning`, as S3 and today's markup (`RuntimeContainerDetail.razor:114`, `Color.Warning`) say. Do not take it from `StatusToneFormatter.GetStatusTone`. Evidence: the Approach says "`StatusChip` with `StatusToneFormatter.GetStatusTone` everywhere". But for `Findings detected` without a severity summary, `GetStatusTone` returns `StatusTone.Low` (`StatusToneFormatter.cs` `GetHighestSeverityTone`, the `severitySummary is null` branch), and the view data has no summary for this entry (`RuntimeContainerDetailViewData.cs:118,123`). The AC3 render test should assert the warning tone class on this chip. Why minor: one chip gets the wrong tone, and the plan does not need to change.

2. **Minor — single-sample network chart on a shared frame.** In `SparklinePathBuilder`, draw at mid-height when the frame's `Minimum == Maximum`. A single value on a frame with a non-zero range should use the frame's scale. Otherwise one network sample with rx ≠ tx draws both lines on top of each other at mid-height, which breaks "two lines on one scale" (S4, N3). The per-series callers are unaffected: `ForValues` over one value gives a zero range, so the list and CPU/memory still draw mid-height for one sample (E3), and today's single-value test (`RuntimeContainersTests.cs:42-49`, `M 0,13 L 100,13`) still holds. Add a test that a single value on a frame with a non-zero range is drawn at its scaled height. Why minor: it only affects the one-sample network case.

3. **Minor — where the rescan error appears (E6).** Put the embedded `VulnerabilityAssessmentCard` into the control's existing `LeadingContent`, with `ShowCheckedAt="false"` on the control. Do not place the card beside a separate control. The control's split layout (`VulnerabilityRescanControl.razor`, the `LeadingContent is not null` branch) already renders the leading content, then the error, then the button in its own column on the right. That puts `Vulnerability rescan failed: …` "below the *Vulnerabilities* entry", as E6 asks. In the plain layout the plan uses, the error `<span>` comes after the button's `div`, so it lands in the button's column at the right. `ShowCheckedAt` must hide `CheckedText` in both branches. Why minor: the layout changes, the API does not.

4. **Minor — overflow inside the detail grid (N1/AC10).** Give `.dug-detail__main` and `.dug-detail__aside` `min-width: 0`, and assert it in `AppStylesheetDetailLayoutPlacesDetailsRightFrom960Pixels`. Grid items default to `min-width: auto`, so a wide table row or a long unbroken value can push a cell past its track and overflow the page. Above 960 px the tables are real tables (`Breakpoint.Md`, `RuntimeContainerDetail.razor:175,212,360,424,476`) inside a main column that can be as narrow as 560 px. I have not rendered this, so it states the intent rather than a measured overflow. Why minor: it is one CSS rule, and the manual AC10 check would also catch it.

5. **Minor — `—` for an unknown publish date has no test.** `TimestampFormatter.FormatOptional` returns `string.Empty` for null (`TimestampFormatter.cs:47-52`), not `—`. The page must map null to `—` explicitly, and an AC7 render test should assert `—` in the `Published` cell for a candidate without `PublishedAtUtc`. Why minor: it is one missing assertion and one explicit branch.
