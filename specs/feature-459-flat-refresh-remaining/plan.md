# Plan: Flat refresh 9/9 — remaining detail pages, error pages and removal of the old styles

Source: Issue #459 | [spec.md](spec.md)
Tier: standard — UI behavior changes on five pages plus two view-model fields; no security control is created, changed or removed.
Security areas touched: none

*Configured URLs*: not touched — the header shows `EndpointUri` as the service delivers it today, masked
(`ApplicationViewService.cs:2179`); only its place on the page moves.

## Problem / root cause

See [spec.md](spec.md), *Problem*.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The image pages' sections, conditions, empty texts and scan-history columns are as the spec's S5 and *Open questions* state | `MyImageDetail.razor:20-258`, `ObservedImageDetail.razor:20-218` | confirmed |
| 2 | `ObservedImageDetailViewData` has no latest-scan time and no image version id | `UI/ObservedImageDetailViewData.cs:13-93` | confirmed |
| 3 | Latest scan status and message come from the newest `ObservedImage` scan run by `StartedAtUtc` | `ApplicationViewService.cs:1154-1172` | confirmed |
| 4 | Only `ObservedImage` scan runs carry `ObservedImageId`, so the scan history's `Type` is constant | `ImageScanOrchestrator.cs:217-226` is the only `ScanRun` with `ObservedImageId` | confirmed |
| 5 | `/my-images/{id}` loads any observed image, own or manual | `GetObservedImageDetailCoreAsync`, `ApplicationViewService.cs:1621-1672`, no source filter | confirmed |
| 6 | Docker Instance detail shows no instance usage or connection kind; the service loads both | `DockerInstanceDetail.razor:1-80`; `ApplicationViewService.cs:2167, 2180, 2185-2186` | confirmed |
| 7 | `ConnectionKind` is the enum name: `Http`, `Https`, `NamedPipe` | `DockerConnectionKind.cs`; `ApplicationViewService.cs:2180` | confirmed |
| 8 | `VulnerabilityStatusChips` is the chip set of the list cell | `VulnerabilityListCell.razor:7` | confirmed |
| 9 | The rescan control logs `VulnerabilityRescan`, shows its error, and is reset per route by `@key` | `VulnerabilityRescanControl.razor.cs:99-124`; `RuntimeContainerDetail.razor:112` | confirmed |
| 10 | Only the two image pages use the assessment card's framed variant, `ScanStatusDisplayFormatter` and `VulnerabilityDisplayFormatter` | grep of `<VulnerabilityAssessmentCard`, `DisplayFormatter.` in `src/DockerUpdateGuard` | confirmed |
| 11 | Record 0079 is unreleased | `git tag --contains 0cc1baf` is empty | confirmed |
| 12 | Unused classes in `app.css` today: `hero-*`, `metric-*`, `summary-grid`, `dug-skeleton-card`. Classes only the five converted pages use: `centered-panel`, `details-grid`, `muted-text`, `page-description`, `page-eyebrow`, `page-header`, `section-description`, `section-eyebrow`, `section-header`, `section-paper`, `summary-value` (`summary-card` and `summary-label` also by the framed card). Modifier classes are composed at runtime from a prefix ending in `--` | a script matching `app.css` class selectors against `src/DockerUpdateGuard/**/*.{razor,cs,js}`; `StatusChip.razor.cs:29`, `ScanStatusIndicator.razor.cs:23` | confirmed |
| 13 | `AppStylesheetTests` asserts rules of removed classes | `AppStylesheetTests.cs:51, 389-390, 453-485, 515-519, 593-605` | confirmed |
| 14 | No test covers `Error` or `NotFound` | grep of the test project | confirmed |
| 15 | The container cell of the Runtime Containers list: link, `{tag} ({resolved})`, `Own image · {name}` | `RuntimeContainers.razor:65-78` | confirmed |
| 16 | `web-ui.md` has 4777 words; `AREA_MAX_WORDS` is 5000 | `wc -w`; `squad_settings.py:48` | confirmed |
| 17 | `MetricGridSkeleton` and `ResourceUsageChartBuilder` are already gone | grep | confirmed |

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `MyImageDetailHeaderShowsBreadcrumbTitleChipsAndScanLine`, `MyImageDetailHeaderNeverScannedShowsIndicatorWithoutTime`, `MyImageDetailShowsNoEyebrowSectionDescriptionOrSummaryCard`; `ApplicationViewServiceGetObservedImageDetailReturnsLatestScanStartAndImageVersion`, `ApplicationViewServiceGetObservedImageDetailNeverScannedReturnsNoScanStart` | `MyImageDetailRenderTests.cs`; `ApplicationViewServiceTests.cs` |
| AC2 | `ObservedImageDetailHeaderShowsSourceChipBeforeVulnerabilityChips` (rows: own, manual) | `ObservedImageDetailRenderTests.cs` |
| AC3 | `MyImageDetailDetailsPanelListsEntriesInOrder`, `MyImageDetailDetailsPanelWithoutOptionalValuesOmitsEntriesAndLines`, `MyImageDetailManualImageShowsRuntimeHint`; `ObservedImageDetailBaseRuntimeChipFollowsSource` (rows) | `MyImageDetailRenderTests.cs`; `ObservedImageDetailRenderTests.cs` |
| AC4 | `MyImageDetailRescanRefreshesImageVersionAndReloads`, `MyImageDetailRescanFailureShowsMessageAndLogs`; `ObservedImageDetailRescanOutcomeOfPreviousRouteIsNotShown` | `MyImageDetailRenderTests.cs`; `ObservedImageDetailRenderTests.cs` |
| AC5 | `MyImageDetailMainColumnShowsPanelsInOrder`, `MyImageDetailWithoutFindingsOrRunsHidesFindingsAndHistoryPanels`, `MyImageDetailEmptyPanelsShowTheirTexts`; `ObservedImageDetailMainColumnShowsPanelsInOrder`, `ObservedImageDetailManualImageHidesRunningContainers`, `ObservedImageDetailEmptyPanelsShowTheirTexts`; `UpdateFindingsTableTests`, `BaseImageChainTableTests`, `ScanHistoryTableTests` (rows and empty text each); `DetailPageFormatterFormatFindingsMetaWithCheckTimeAppendsIt`, `DetailPageFormatterFormatFindingsMetaNeverCheckedShowsCountOnly` | `MyImageDetailRenderTests.cs`; `ObservedImageDetailRenderTests.cs`; `UpdateFindingsTableTests.cs`; `BaseImageChainTableTests.cs`; `ScanHistoryTableTests.cs`; `DetailPageFormatterTests.cs` |
| AC6 | `MyImageDetailDetailsPanelPrecedesMainColumn`, `ObservedImageDetailDetailsPanelPrecedesMainColumn`; widths by hand in AC11 | `MyImageDetailRenderTests.cs`; `ObservedImageDetailRenderTests.cs` |
| AC7 | the existing not-found, load-failure, skeleton and route-change tests of the three pages, adapted to assert the generic header (title, breadcrumb link only, no chips, no description line); `DetailPageSkeletonWithoutDetailsColumnRendersHeaderAndOnePanel` | `MyImageDetailTests.cs`, `ObservedImageDetailTests.cs`, `DockerInstanceDetailTests.cs`; `DetailPageSkeletonTests.cs` |
| AC8 | `DockerInstanceDetailHeaderShowsBreadcrumbTitleAndEndpointLine`, `DockerInstanceDetailContainersPanelShowsMetaAndColumns`, `DockerInstanceDetailSingleContainerUsesSingularMeta`, `DockerInstanceDetailWithoutContainersShowsEmptyNote`, `DockerInstanceDetailShowsNoDetailsColumnOrResourcePanel`; `RuntimeContainerCellWithOwnImageShowsLinkTagAndOwnImage`, `RuntimeContainerCellWithoutOwnImageShowsNoOwnImageLink` | `DockerInstanceDetailRenderTests.cs`; `RuntimeContainerCellTests.cs` |
| AC9 | `ErrorRendersTitleAndTextInMessagePanel`, `NotFoundRendersTitleTextAndSecondaryDashboardButton`, `MessagePanelRendersHeadingTextAndContent`; `AppStylesheetMessagePanelIsCenteredNarrowAndBelowHeader` | `ErrorTests.cs`; `NotFoundTests.cs`; `MessagePanelTests.cs`; `AppStylesheetSharedComponentsTests.cs` |
| AC10 | `AppStylesheetContainsNoRuleForRemovedClass` (one row per class of AC10 and of the *Removal* list below), `AppStylesheetContainsNoRemovedToken` (adapted: `--dug-surface-solid`), `AppStylesheetEveryStyledClassIsUsedByTheApplication`; `VulnerabilityAssessmentCardTests` adapted to the card without a framed variant | `AppStylesheetTests.cs`; `VulnerabilityAssessmentCardTests.cs` |
| AC11 | manual: the orchestrator, on a local run of the stamped head (*Local development* in `README.md`, against a local PostgreSQL with one own image, one manual image with findings, runtime containers and an instance), in headless Chrome at 390, 768 and 1280 px in both themes, before step 8; the Product Manager if the session cannot run the application. Already covered by tests: `AppStylesheetContainsNoBlurGradientOrElevationShadow`, `AppStylesheetTokenPairsReachMinimumContrast` | — |
| AC12 | manual: the Reviewer in step 8 reads the documents of *Documentation updates* against the built pages | — |

## Approach

**Shared image view (record 0085).** New `Components/Common/ImageDetailView.razor(.cs)` renders the loaded state of
both image pages: `PageHeader`, then `<div class="dug-detail">` with `<aside class="dug-detail__aside">` (the
*Details* `SectionPanel`, `dl.dug-detail-list` as on `RuntimeContainerDetail.razor:44-133`) before
`<div class="dug-detail__main">`. No new CSS for this layout. The view decides, from `PageKind`:

| | My Image | Observed Image |
| - | - | - |
| breadcrumb | `My Images` → `/my-images` | `Observed Images` → `/observed-images` |
| source chip | — | neutral `Own image from Docker account` / `Manual image` |
| *Running containers* | always | own image only |
| *Vulnerability findings* | findings > 0 | always |
| *Scan history* | runs > 0 | never |
| running / chain empty texts | `This image …` / `… for this image.` | `This own image …` / `… for this observed image.` |

- **Header.** `TitleContent` holds the source chip, then `<VulnerabilityStatusChips Status SeveritySummary>` of the
  assessment. `DescriptionContent` holds the reference, ` · `, `<ScanStatusIndicator Status=LatestScanStatus>`, then
  ` ` and `TimestampFormatter.Format(LatestScanStartedAtUtc)` only when the start time is set.
- ***Latest scan* entry.** The indicator, then muted lines for the time and the message, each only when set.
- ***Base runtime* chip.** `Runtime warning` / `StatusTone.Warning` when `IsOwnImage`, otherwise `Runtime hint` /
  `StatusTone.Info`, on both pages.
- ***Vulnerabilities* entry.** Copied from `RuntimeContainerDetail.razor:109-121`:
  `<VulnerabilityRescanControl @key=RouteKey ImageVersionId ButtonText="Rescan" ShowCheckedAt="false"
  OnRescanned>` with the card (`ShowCheckedAt="true"`) as `LeadingContent`.
- ***Running containers* status column.** A `StatusChip` in `StatusToneFormatter.GetStatusTone(RuntimeStatus)`.
- ***Update findings* chip.** The "Updating may resolve" chip is a `StatusChip` (info tone), placed above the table
  under today's condition.
- **Tag candidate chips.** The tag-candidate chips in the update findings stay MudBlazor chips, as on the Runtime
  Container page.

**Thin pages.** `MyImageDetail` and `ObservedImageDetail` keep `@page`, `PageTitle`, `DetailLoadState`, persistence
and logging. Their markup becomes four branches:

- loaded: `<ImageDetailView>`;
- failure or not found: `<PageHeader Title="My Image Details">` (or `Observed Image Detail`) with the breadcrumb link
  only, then today's alert or note;
- loading: `<DetailPageSkeleton />`.

Each page gets a private `HandleRescannedAsync` that calls `LoadAsync`, as `RuntimeContainerDetail.razor.cs:252-255`
does. `LoadAsync` already drops another route's record via `_loadState.Found`. The private `GetBaseRuntimeAlertColor`
and the `MudBlazor` color usings go.

**Shared tables (record 0085, against duplication).** These are new `Components/Common` components, used by
`ImageDetailView` and by `RuntimeContainerDetail.razor`, which replaces its own copies with identical output:

- `UpdateFindingsTable`: the table of `RuntimeContainerDetail.razor:353-387` plus the empty note with `EmptyText`;
- `BaseImageChainTable`: lines 395-421 with `EmptyText`;
- `ScanHistoryTable`: lines 424-439.

`RuntimeContainerDetail.FormatFindingsMeta` moves to the new `UI/DetailPageFormatter`.

**View model and service.** `ObservedImageDetailViewData` gets `ImageVersionId` and `LatestScanStartedAtUtc`.
`GetObservedImageDetailCoreAsync` sets `ImageVersionId = observedImage.CurrentImageVersionId`. It reads the newest
`ObservedImage` run of the image once, through a new private `GetLatestObservedScanRunAsync(Guid,
CancellationToken)` (`AsNoTracking`, same filter and order as lines 1154-1172), and takes status
(`"NotScanned"` without a run), message and `StartedAtUtc` from it. The list keeps `GetLatestObservedScanStatus` and
`GetLatestObservedScanMessage`. The instance's resource history load stays (spec N4; follow-up below).

**Docker Instance detail.**

- Loaded: `PageHeader` (breadcrumb link `Docker Instances` + ` / {name}`, title name, `DescriptionContent`
  `{EndpointUri} · {ConnectionKind}`), then one `SectionPanel Title="Containers"` with
  `Meta=DashboardTextFormatter.FormatCount(n, "container", "containers")`. The panel holds the table `Container`
  (`<RuntimeContainerCell>`), `CPU`, `Memory`, `Network`, or the empty note in `MudPaper.empty-state-panel`.
- The new `RuntimeContainerCell` renders the inner content of `RuntimeContainers.razor:66-78`, and that page uses it
  with identical output.
- Failure or not found: a generic header `Docker Instance Detail` with the breadcrumb link only.
- Loading: `<DetailPageSkeleton ShowDetailsColumn="false" />`, which renders its header skeleton and one panel
  skeleton.

**Error and not-found pages.** A new `Components/Common/MessagePanel` renders
`<section class="dug-panel dug-message-panel"><div class="dug-panel__body"><h1 class="dug-message-panel__title">`,
then `<p class="dug-message-panel__text">` and `ChildContent`. New `app.css` rules:

- `.dug-message-panel`: `max-width: 560px; margin: 60px auto 0` (the container's 36 px top padding makes 96 px below the header);
- `__title`: `font-family: var(--dug-font-display); font-size: 28px` with margin 0 0 8px;
- `__text`: `color: var(--dug-text-muted)`, 0 margin.

`NotFound` passes `<MudButton Href="/" Variant="Variant.Outlined" Color="Color.Default">Back to dashboard</MudButton>`,
the secondary style of `ObservedImages.razor:31`.

**Removal.**

- `app.css`: remove the rules and selector parts of the classes in AC10 and of `dug-skeleton-card`, `centered-panel`,
  `muted-text`, `page-description`, `page-header` (the bare class; `dug-page-header` stays), `section-description`,
  `section-header` and `section-paper`. Also remove the `--dug-surface-solid` lines 20 and 72, and any rule that is
  left empty.
- Delete `UI/ScanStatusDisplayFormatter.cs`, `UI/VulnerabilityDisplayFormatter.cs` and their two test files.
- Remove `VulnerabilityAssessmentCard.Embedded` and its framed branch; the card always renders the embedded `div`.
- The Dev sweeps `Components/Common` and `UI/` for a type left without a caller and deletes it.
- `AppStylesheetEveryStyledClassIsUsedByTheApplication`: every class selector of `app.css` (comments stripped) except
  `mud-*` occurs in a `.razor`, `.cs` or `.js` file of the host project outside `bin/`, `obj/` and `wwwroot/lib`, or
  the part of its name up to and including its last `--` does.

**Image build check.** `.razor` files and `app.css` (a static web asset) change. The Dev runs *Image build check*
(`.squad/stack.md`) after implementation; the publish output holds `wwwroot/app.css` and
`wwwroot/_framework/blazor.web.js`.

Early draft PR: no

## Options considered

1. **One shared view for the loaded state, two thin pages (chosen)** — see record 0085.
2. **One page with two routes** and 3. **two pages sharing panels only (the issue's proposal)** — rejected in 0085.
4. **Leave the update findings, chain and scan history tables in each page** — the new view would duplicate
   `RuntimeContainerDetail.razor`, which the quality gate's duplication condition on new code reports and no local
   analyzer does.
5. **Keep the assessment card's framed variant** — no page would use it, against AC10.
6. **A *Resource usage* panel for the instance** — rejected by the spec.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Components/Pages/MyImageDetail.razor(.cs)`, `ObservedImageDetail.razor(.cs)` | thin pages, rescan reload |
| DockerUpdateGuard | `Components/Pages/DockerInstanceDetail.razor`, `Error.razor`, `NotFound.razor` | new markup |
| DockerUpdateGuard | `Components/Pages/RuntimeContainerDetail.razor(.cs)`, `RuntimeContainers.razor` | use the shared tables and cell, same output |
| DockerUpdateGuard | `Components/Common/ImageDetailView`, `UpdateFindingsTable`, `BaseImageChainTable`, `ScanHistoryTable`, `RuntimeContainerCell`, `MessagePanel` (`.razor` + `.razor.cs`) | new |
| DockerUpdateGuard | `Components/Common/DetailPageSkeleton.razor(.cs)`, `VulnerabilityAssessmentCard.razor(.cs)` | parameter added / removed |
| DockerUpdateGuard | `UI/ImageDetailPageKind.cs`, `UI/DetailPageFormatter.cs` | new |
| DockerUpdateGuard | `UI/ObservedImageDetailViewData.cs`, `UI/ApplicationViewService.cs` | two fields, one query |
| DockerUpdateGuard | `UI/ScanStatusDisplayFormatter.cs`, `UI/VulnerabilityDisplayFormatter.cs` | deleted |
| DockerUpdateGuard | `wwwroot/app.css` | rules removed, message panel added |

## Signatures (for the Dev's skeleton)

Component parameters are public auto-properties marked as Blazor parameters; types and defaults in plain text.

- `ImageDetailPageKind`: public enum in `UI/`, values NotSet = 0, MyImage, ObservedImage.
- `ImageDetailView.Detail` (ObservedImageDetailViewData, default new()), `ImageDetailView.PageKind`
  (ImageDetailPageKind), `ImageDetailView.RouteKey` (string, default empty), `ImageDetailView.OnRescanned`
  (EventCallback).
- `UpdateFindingsTable.Findings` (IReadOnlyList of UpdateFindingViewData, default empty), `UpdateFindingsTable.EmptyText`
  (string).
- `BaseImageChainTable.BaseImages` (IReadOnlyList of BaseImageRelationshipData), `BaseImageChainTable.EmptyText` (string).
- `ScanHistoryTable.Scans` (IReadOnlyList of ScanHistoryItemData).
- `RuntimeContainerCell.Container` (RuntimeContainerListItemData, default new()).
- `MessagePanel.Title` (string), `MessagePanel.Text` (string), `MessagePanel.ChildContent` (RenderFragment?).
- `DetailPageSkeleton.ShowDetailsColumn` (bool, default true).
- `public static string FormatFindingsMeta(VulnerabilityAssessmentViewData assessment)` on the new
  internal static class DetailPageFormatter.
- `ObservedImageDetailViewData.ImageVersionId` (Guid), `ObservedImageDetailViewData.LatestScanStartedAtUtc`
  (DateTimeOffset?).
- Deleted: VulnerabilityAssessmentCard.Embedded.
- Deleted: ScanStatusDisplayFormatter and VulnerabilityDisplayFormatter.
- Deleted: ObservedImageDetail.GetBaseRuntimeAlertColor; RuntimeContainerDetail.FormatFindingsMeta moves (above).

Real in the skeleton: the view-model fields, the enum, the deletions. New components render nothing (empty `.razor`).
Names checked against *Writing code*: no nested type, at most four parameters, no keyword names.

## Test files

New: `MyImageDetailRenderTests.cs`, `ObservedImageDetailRenderTests.cs`, `DockerInstanceDetailRenderTests.cs`,
`ErrorTests.cs`, `NotFoundTests.cs`, `MessagePanelTests.cs`, `RuntimeContainerCellTests.cs`,
`UpdateFindingsTableTests.cs`, `BaseImageChainTableTests.cs`, `ScanHistoryTableTests.cs`, `DetailPageFormatterTests.cs`.
Extended: `ApplicationViewServiceTests.cs`, `DetailPageSkeletonTests.cs`, `AppStylesheetTests.cs`,
`AppStylesheetSharedComponentsTests.cs`. All are in `src/Tests/DockerUpdateGuard.Tests/`.

The Tester adapts:

- `MyImageDetailTests.cs` and `ObservedImageDetailTests.cs`: the fixable-hint and UTC tests select by panel title, and
  the scan-status chip tests become indicator-tone tests.
- `DockerInstanceDetailTests.cs`: the skeleton assertions.
- `VulnerabilityAssessmentCardTests.cs` and `RuntimeContainerDetailRenderTests.cs:364-365`: `Embedded` is gone.
- `Helper/ScanStatusChipAssert.cs`: drop `FindSummaryCardChips` and `FindSectionCellChips` once no test calls them.
- `AppStylesheetTests.cs:51, 389-390, 453-485, 515-519, 593-605`.
- Delete `ScanStatusDisplayFormatterTests.cs` and `VulnerabilityDisplayFormatterTests.cs`.

Persistent-state tests stay (they assert names only). Files no unit test can cover: none.

## Areas

- `docs/areas/detail-pages.md` (+~700 words, 1131 → ~1830): its scope covers all four detail pages. New sections:
  - *Image detail pages*: header, details, main column, the two pages' differences;
  - *Docker Instance detail*;
  - the shared not-found, failure and loading header.

  The *Not here* line about other pages goes.
- `docs/areas/web-ui.md` (about −40 words, 4777 → ~4740):
  - the three detail rows point to *Detail pages*;
  - the `/error` and `/not-found` rows describe the panel;
  - the scan-status-chip bullet of *General* goes;
  - *Rescan (per image)* adds My Image and Observed Image detail;
  - the area index row of *Detail pages* in `docs/areas/README.md` names the Docker Instance and image pages.

## Documentation updates

All are owned by the Dev and written once the code is green:

- `docs/areas/detail-pages.md` and `docs/areas/web-ui.md` as in *Areas*. The sweep found these mentions of the image
  and instance detail pages in `web-ui.md`: lines 86, 88-98 (unchanged), 125, 127, 131, 151 and 348-357 (unchanged).
- `docs/areas/README.md`: the *Detail pages* index row.
- `docs/ARCHITECTURE.md` section 9, the `Components\Common` bullet: add the image detail view, the three shared
  tables, the container cell and the message panel; the status chips no longer stand "beside" old mappings; link
  record 0085. The *Layout* and *Design tokens* bullets are unchanged.
- `docs/ui-concept/flat-refresh/README.md`: a closing section saying the concept is implemented (#451–#459), and what
  differs:
  - the navigation row shows from 1360 px (0081);
  - the image detail pages have no mockup and follow the Runtime Container page;
  - the Docker Instance detail page has no *Details* column.
- Record 0079 (Lead, already edited): its consequence names #459 as the change that deletes the old formatters.

## Architecture check

No guarantee of `.squad/project.md` is touched: no new route, query path or secret output; the rescan reuses the
existing control. Pages still depend only on `IApplicationViewService`.

## Security considerations

- [x] No limits.
- [x] Exceptions: a failed rescan shows `Vulnerability rescan failed: {fixed reason}` (existing control); a failed
  load shows today's fixed-reason alerts. No raw exception text reaches the page.

## Decision records

- `docs/decisions/0085-the-two-image-detail-pages-render-one-shared-view-and-keep-their-own-routes.md` (Proposed, indexed)
- `docs/decisions/0079-…` edited in place (unreleased)

## Out of scope / follow-ups

- Proposed issue: "[UI] Docker Instance detail loads a resource history it does not show".
  - Body: `GetDockerInstanceDetailAsync` reads the instance's resource history and current usage
    (`ApplicationViewService.cs:2167, 2185-2186`), and no page shows them since `64f8ffc`. Decide whether to show them
    in a *Resource usage* panel or drop the query.
- Proposed issue: "[Docs] Record 0083 still says ResourceUsageChartBuilder stays until 8/9".
  - Body: the builder is gone; fold the consequence (unreleased record, `decision-consolidate`).

## Challenge notes

### Plan challenge: feature 459 (specs/feature-459-flat-refresh-remaining/plan.md)

The plan holds up. I found no major objections and two minor ones.

**Facts I checked in the code, all confirmed:**
- **Image pages, sections and conditions (fact 1):** `MyImageDetail.razor` and `ObservedImageDetail.razor` match the plan's table. Observed Image shows *Running containers* only for own images (`ObservedImageDetail.razor:84`), always shows *Vulnerability findings*, and has no scan history. My Image shows findings and history only when they are non-empty.
- **Latest scan (facts 3 and 4):** status and message come from the newest `ObservedImage` run (`ApplicationViewService.cs:1154-1172`). Only `ImageScanOrchestrator.cs:224` sets `ObservedImageId` on a `ScanRun`; the rescan's run in `VulnerabilityEnrichmentService.cs:528-534` has no `ObservedImageId`.
- **Shared tables:** the Runtime Container page's update findings, base image chain and scan history tables (`RuntimeContainerDetail.razor:318-439`) take the same view-data types (`UpdateFindingViewData`, `BaseImageRelationshipData`, `ScanHistoryItemData`). Only the update-findings empty text differs, and the plan's `EmptyText` parameter covers that. The Runtime Container scan history has no empty state, which fits `ScanHistoryTable` having no `EmptyText`.
- **Docker Instance containers:** they are `RuntimeContainerListItemData` (`DockerInstanceDetailViewData.cs:63`), so `RuntimeContainerCell` can serve both pages. `RuntimeContainers.razor:66-78` uses `{tag} ({resolved})` and `Own image · {name}`, as the spec's S7 states.
- **Helpers and components the plan names exist:** `ConnectionKind` and `EndpointUri` are on the view data, `DashboardTextFormatter.FormatCount(int, string, string)` exists, and `VulnerabilityStatusChips` takes `Status` and `SeveritySummary`.
- **Rescan reload:** `VulnerabilityRescanControl` takes `ImageVersionId` and `OnRescanned`, and `HandleRescannedAsync` reloading through `LoadAsync` is the same as `RuntimeContainerDetail.razor.cs:252-255`.
- **Assessment card:** only the framed branch uses `summary-label` and `summary-card` (`VulnerabilityAssessmentCard.razor:4-6, 50-53`). The embedded branch keeps `summary-card__detail-toggle`, `summary-card__detail` and `summary-remediation*`.
- **Old color helpers:** they appear only on the two image pages, plus `ObservedImageDetail.razor.cs:87`.
- **Old page classes** (`page-header` the bare class, `section-paper`, `section-header`, `muted-text`, `centered-panel`, `page-description`): no markup outside the five converted pages uses them. Tests do reference some of them, and the plan already has the Tester adapt those.

**Minor objections (for the plan's *Challenge notes*):**

1. **The message panel would sit 132 px below the header, not 96 px.** `.page-container` already has `padding-block: 36px 48px` (`wwwroot/app.css:300`), and no media query changes it. The plan's `.dug-message-panel { margin: 96px auto 0 }` therefore puts the panel 36 + 96 = 132 px below the header, which misses S8 and AC9. The planned `AppStylesheetMessagePanelIsCenteredNarrowAndBelowHeader` would still pass if it only checks for a 96px margin.
   - Dev: set the message panel's top margin so that it plus the container's top padding comes to 96 px (60 px against today's 36 px).
   - Tester: assert that `.page-container`'s top padding plus `.dug-message-panel`'s top margin equals 96 px. Do not assert a literal 96px margin.

2. **The stylesheet tests must match whole class names, not substrings.** A plain substring search would treat a class as still in use while a longer class contains its name:
   - `.summary-card` through `summary-card__detail-toggle` (`VulnerabilityAssessmentCard.razor:18`);
   - `.page-header` through `dug-page-header` (`PageHeader.razor`, `DetailPageSkeleton.razor:1`);
   - `.dug-detail` through `dug-detail-list`.

   The same applies to the rows of `AppStylesheetContainsNoRuleForRemovedClass` and to `AppStylesheetEveryStyledClassIsUsedByTheApplication`. Tester: match a class only as a whole token, with no `[A-Za-z0-9_-]` character directly before or after it. Keep the plan's `--` prefix rule for modifiers built at runtime. Also strip `url(...)` and quoted strings from `app.css` before collecting selectors: `.woff2` in `url("fonts/...woff2")` (`app.css:3, 11`) only passes today because `App.razor` happens to mention the font file.

Files: /home/user/DockerUpdateGuard/specs/feature-459-flat-refresh-remaining/plan.md, /home/user/DockerUpdateGuard/src/DockerUpdateGuard/wwwroot/app.css, /home/user/DockerUpdateGuard/src/DockerUpdateGuard/Components/Common/VulnerabilityAssessmentCard.razor
