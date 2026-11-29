# Plan: Dashboard that lists what needs attention

Source: Issue #453 | [spec.md](spec.md)
Tier: standard — the dashboard's content and counts change for users; no security control is created, changed or removed.
Security areas touched: none

## Problem / root cause

See [spec.md](spec.md), *Problem*.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | "Running containers" are the current snapshots, the set every page and the dashboard use | `GetLatestContainerSnapshotsAsync` (`UI/ApplicationViewService.cs:665`); `docs/areas/docker-instances.md:141-145` | confirmed |
| 2 | The update state text `Update available` comes from `UpdateAssessmentStatus.UpdateAvailable` | `FormatUpdateAssessmentStatus` (`ApplicationViewService.cs:212`) | confirmed |
| 3 | Resolved and available tags fall back to the tag candidates of the snapshot's update findings when the snapshot fields are empty | `MapRuntimeContainerListItem` (`ApplicationViewService.cs:1212`), `LoadLatestUpdateFindingsAsync` (`:1281`) | confirmed |
| 4 | `GetRuntimeContainersCoreAsync` loads resource histories, base image relationships and vulnerability summaries | `ApplicationViewService.cs:409-440` | confirmed |
| 5 | The overview builds each advisory from all its active findings, including `Include(ImageVersion.ObservedImages)` for the affected images; only `AffectedContainerCount` depends on current containers | `GetVulnerabilityOverviewCoreAsync`, `CreateVulnerabilityOverviewItem` (`:1109-1180`) | confirmed |
| 6 | An own image's base runtime alert is its newest active `DerivedBaseRuntimeUpdate` finding, else that of a current container of its repository | `LoadObservedImageListAsync` (`:1402`), `MapObservedImageListItem` (`:1350`), `CreateRuntimeAlertLookup`/`CreateObservedAlertLookup` (`:283-310`) | confirmed |
| 7 | `GetScanHistoryCoreAsync(10)` returns the newest runs first; the top bar's last activity is element 0 of the same query | `:540-552`; `MainLayout.razor.cs:380-390` | confirmed |
| 8 | Protected assets in the top bar = manual observed + own images + current containers | `MainLayout.razor.cs:368-376` | confirmed |
| 9 | Timestamps are formatted `yyyy-MM-dd HH:mm UTC` | `UI/TimestampFormatter.cs:15`; decision 0058 | confirmed |
| 10 | Two configuration hints exist | `VulnerabilityConfigurationHintKind.cs` | confirmed |
| 11 | `VulnerabilitySeverity`: `NotSet` 0 < `Low` < `Medium` < `High` < `Critical` 4 | `DockerUpdateGuard.Data/Entities/VulnerabilitySeverity.cs` | confirmed |
| 12 | `SeverityBar` takes a `VulnerabilitySeveritySummaryViewData`, folds `OtherCount` into low and renders nothing when empty | `Components/Common/SeverityBar.razor(.cs)` | confirmed |
| 13 | `SectionPanel` has `Title`, `Meta`, `HeaderContent`, `ChildContent`, `Flush` | `Components/Common/SectionPanel.razor.cs` | confirmed |
| 14 | `MetricGridSkeleton` is used only by the dashboard; the `metric-card`/`hero-panel` rules are asserted by `AppStylesheetTests` | grep over `src/` | confirmed |
| 15 | `DbContext.Set<TEntity>()` is virtual, and the context's `DbSet` properties call it | to verify: the Tester's `SetRecordingDbContext` overrides `Set<TEntity>()` and its test sees the sets `DockerUpdateGuardDbContext.cs:30-100` asks for (step 5) | unverified |
| 17 | The EF Core SQLite provider cannot translate an `ORDER BY` on a `DateTimeOffset` column, which `GetScanHistoryCoreAsync` uses | EF Core documentation, *SQLite Database Provider - Limitations* | confirmed |
| 16 | #278 is closed and `web-ui.md` has no gap note for it | `gh api …/issues/278`; grep | confirmed |

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `DashboardTextFormatterGetHeadlineSegmentsCountCombinationReturnsSentence` (DataRows: every zero/non-zero combination of the three counts, each singular, `needs` for one part of 1, (1,1,1), (0,0,0)); `DashboardTextFormatterGetHeadlineSegmentsTonesOnlyTheParts`; `DashboardWithCountsRendersHeadlineWithColoredParts` | `DashboardTextFormatterTests.cs`, `DashboardRenderTests.cs` |
| AC2 | `DashboardTextFormatterFormatSubLineWithScanReturnsAssetsInstancesAndUtcTime`; `DashboardTextFormatterFormatSubLineWithoutScanReturnsNoScansYet`; `DashboardTextFormatterFormatSubLineSingleInstanceAndAssetUsesSingular` | `DashboardTextFormatterTests.cs` |
| AC3 | `ApplicationViewServiceDashboardUpdatesListsUpdateAvailableContainersInOrderAsync` (7 qualifying, 5 listed, order with case ties, alias resolved from a tag candidate); `ApplicationViewServiceDashboardUpdatesIgnoresOtherUpdateStatesAsync` (E12); `DashboardTextFormatterFormatCurrentTagWithAliasAppendsResolvedVersion`; `DashboardTextFormatterFormatFooterLinkReturnsRemainderOrOpenText`; `DashboardUpdatesPanelRendersRowsLinksAndFooter` (DataRows 7 and 3 total); `DashboardUpdatesPanelWithoutAvailableTagRendersCurrentTagOnly`; `DashboardUpdatesPanelWithoutEntriesRendersEmptyTextWithoutCount` | `ApplicationViewServiceDashboardTests.cs`, `DashboardTextFormatterTests.cs`, `DashboardRenderTests.cs` |
| AC4 | `ApplicationViewServiceDashboardVulnerabilitiesListsRunningAdvisoriesInOrderAsync` (every sort key, no score last, `NotSet` last, limit 4); `ApplicationViewServiceDashboardVulnerabilitiesTakeValuesFromAllActiveFindingsAsync` (E6: a retired image's finding adds package, fixed version and severity; an advisory only on a retired image is not listed); `DashboardTextFormatterFormatVulnerabilityTitleWithoutPackagesReturnsAdvisoryId`; `DashboardTextFormatterFormatVulnerabilityDetailReturnsFixAndContainerCount`; `DashboardVulnerabilitiesPanelRendersBarRowsAndAccessibleIdentifier`; `DashboardVulnerabilitiesPanelWithoutEntriesRendersEmptyTextWithoutBar` | same three files |
| AC5 | `ApplicationViewServiceDashboardRuntimeWarningsListsOwnImagesWithAlertAsync` (manual image with alert excluded, runtime-derived alert included, order, limit 5); `DashboardRuntimeWarningsPanelRendersRowsAndFooter`; `DashboardRuntimeWarningsPanelWithoutAccountAndWarningsIsHidden`; `DashboardRuntimeWarningsPanelWithAccountAndNoWarningsRendersEmptyText` | `ApplicationViewServiceDashboardTests.cs`, `DashboardRenderTests.cs` |
| AC6 | `DashboardScanStripFormatterGetStatusCountsReturnsCountsAboveZeroInStatusOrder`; `DashboardScanStripFormatterFormatStripLabelJoinsCountsWithCommas`; `DashboardScanStripFormatterFormatSegmentTitleReturnsTypeTargetStatusAndUtcStart` (with and without target); `DashboardScanStripFormatterGetSegmentCssNameMapsStatus` (five statuses, `NotSet`); `DashboardScanStripFormatterFindLatestProblemScanReturnsNewestFailedOrPartialWithMessage`; `DashboardScanStripFormatterFindLatestProblemScanWithoutMessageReturnsNull`; `DashboardScanStripFormatterFormatProblemScanLineWithoutTargetReturnsMessageOnly`; `DashboardScanPanelRendersStripCountsProblemLineAndLink`; `DashboardScanPanelWithoutRunsRendersEmptyText`; `AppStylesheetDashboardScanSegmentsUseStatusTokens` | `DashboardScanStripFormatterTests.cs`, `DashboardRenderTests.cs`, `AppStylesheetDashboardTests.cs` |
| AC7 | `DashboardInventoryStripRendersCellsWithVisibilityRules` (DataRows: account yes/no × shared base images 0/2); `DashboardGetMetricNavigationTargetKnownMetricReturnsExpectedRoute` (adapted) | `DashboardRenderTests.cs`, `DashboardTests.cs` |
| AC8 | `DashboardWithoutFindingsRendersNothingToDoPanel`; `DashboardWithoutFindingsAndScanningDisabledRendersHintAndAllClear` | `DashboardRenderTests.cs` |
| AC9 | `ApplicationViewServiceDashboardCountsEqualListedSetsAsync`; `DashboardHeadlineCountsEqualPanelCounts` | `ApplicationViewServiceDashboardTests.cs`, `DashboardRenderTests.cs` |
| AC10 | `DashboardSkeletonRendersHeadlinePanelsAndStrip`; `DashboardWhileLoadingRendersDashboardSkeleton`; `DashboardRefreshSignalReloadsDashboard`; `DashboardRendersExternalTextAsText`; `DashboardWithPersistedStateDoesNotLoadAgain`; `ApplicationViewServiceDashboardRequestsNoResourceSampleSetsAsync`; kept: `DashboardLoadFailureShowsFixedErrorAndLogs`, `DashboardFailedRefreshKeepsDashboardAndLogs`, `DashboardWithDisabledVulnerabilityScanningRendersInfoBanner`, `DashboardWithConfiguredVulnerabilityProviderRendersNoBanner` | `DashboardSkeletonTests.cs`, `DashboardRenderTests.cs`, `DashboardPersistentStateTests.cs`, `ApplicationViewServiceDashboardTests.cs` |
| AC11 | check: the Reviewer reads `docs/areas/web-ui.md` against the built page in step 8 | — |

S11 and N3 are verified on the before/after screenshots of the pull request in step 9 (spec, *Out of scope*).

## Approach

**Service** (`GetDashboardAsync`, inside its existing `ExecuteSerializedAsync`). It keeps the counts of the inventory,
the hint and `RecentScans`, drops the three finding counts and the per-image-version severity sum, and adds three
private steps over the already loaded current snapshots (private constants `DashboardUpdateLimit = 5`,
`DashboardVulnerabilityLimit = 4`, `DashboardRuntimeWarningLimit = 5`; the view data holds only the shown entries, N2):

1. *Updates*: snapshots with `UpdateAssessmentStatus.UpdateAvailable`, ordered by container name, instance name
   (`StringComparer.OrdinalIgnoreCase`), container id (ordinal); count = all of them. For the first five only,
   `LoadLatestUpdateFindingsAsync` with their ids gives the tag candidates; the tags come from a new private static
   `ResolveRuntimeContainerTags(ContainerSnapshot entity, List<TagCandidateViewData> tagCandidates)` returning
   `(string? ResolvedVersionTag, string? AvailableUpdateVersionTag)`, extracted from `MapRuntimeContainerListItem`,
   which calls it too. No resource history, base image or vulnerability load.
2. *Vulnerabilities*: active `VulnerabilityFindings`, `AsNoTracking`, **without** includes; grouped by `AdvisoryId`
   (`OrdinalIgnoreCase`) as the overview does; container count per group by a new private static
   `CountAffectedContainers(IEnumerable<VulnerabilityFinding> advisoryFindings, Dictionary<Guid, int> containerCountsByImageVersion)`
   (sum over distinct image version ids), packages and fixed versions by new private static
   `SelectAffectedPackages(IEnumerable<VulnerabilityFinding> advisoryFindings)` and
   `SelectFixedVersions(IEnumerable<VulnerabilityFinding> advisoryFindings)`, all three extracted from
   `CreateVulnerabilityOverviewItem`, which calls them. Groups with a count above 0 are kept; severity = max,
   score = max; order severity desc, score desc (null last), count desc, advisory id `OrdinalIgnoreCase`.
   `VulnerabilityAdvisorySeveritySummary` counts the kept groups per severity (`NotSet` → `OtherCount`). The
   overview's own order and affected images stay unchanged.
3. *Runtime warnings*: `LoadObservedImagesAsync(RegistrationSource.Discovery)`,
   `LoadDerivedBaseRuntimeFindingsAsync` and the two alert lookups as `LoadObservedImageListAsync` builds them; the
   alert by a new private static
   `FindBaseRuntimeAlert(ObservedImage entity, Dictionary<Guid, UpdateFinding> observedAlertLookup, Dictionary<string, UpdateFinding> runtimeAlertLookup)`,
   extracted from `MapObservedImageListItem`, which calls it. Images with an alert, ordered by name
   (`OrdinalIgnoreCase`), then id.

The resource bound of N1 is observed through `DbContext.Set<TEntity>()`: `SetRecordingDbContext` records every
entity type asked for, and the test asserts that neither resource sample type is; the affected-image restriction
holds by signature (`DashboardVulnerabilityItemData` has no images, and the query has no include).

**Text**: `DashboardTextFormatter` and `DashboardScanStripFormatter` (*Signatures*) compose every user-visible text,
so the page only binds. Headline connectors: two parts ` and `, three `, ` and ` and `; closing ` needs attention.`
for one part of count 1, else ` need attention.`; parts take `StatusTone.Warning` (updates, runtime warnings) or
`StatusTone.Danger`, connectors `StatusTone.Neutral`, the all-clear sentence `StatusTone.Success`. Sub line
`{assets} on {instances} · last activity {time|no scans yet}`. Footer `{total − shown} more in {page}` when total >
shown, else `Open {page}`. Scan counts in the order Succeeded, Running, Pending, Partial, Failed, text
`{n} {status lower-case}`; segment CSS names `succeeded`, `partial`, `failed`, `running`, else `pending`; segment
title `{Type} · {SubjectName} · {Status} · {TimestampFormatter.Format(StartedAtUtc)}`, the subject left out with its
separator when empty; problem run = first of the list with status `Failed` or `Partial` and a non-empty
`ErrorMessage`.

**Layout** (the issue's *Scope* 1–7 and the mockups give sizes and tokens): `h1.dug-dashboard__headline` with
`span.dug-dashboard__headline-part--{tone}` per segment; `p.dug-dashboard__subline`; the two existing `MudAlert`
hints unchanged; `div.dug-dashboard__columns` holding `div.dug-dashboard__column` ×3 in DOM order Updates,
Vulnerabilities, (Runtime warnings, Scans) — the DOM order is the stacking order (S11); in the all-clear state one
full-width column with `Nothing to do` and Scans. Each panel is a `SectionPanel` whose `HeaderContent` is
`span.dug-dashboard__count--{warning|danger}` (absent at 0); lists are `ul.dug-dashboard__list > li > a.dug-dashboard__row`
with `.dug-dashboard__row-title`, `.dug-dashboard__row-aside` (instance name, or a `StatusChip` with
`StatusToneFormatter.GetSeverityTone`), `.dug-dashboard__row-detail` (the available tag in
`.dug-dashboard__row-target`); the advisory id in a `span.dug-visually-hidden` inside the row link; footer
`a.dug-dashboard__footer-link`; empty text `p.dug-dashboard__empty`. Scans: `div.dug-scan-strip[role=img][aria-label]`
of `span.dug-scan-strip__segment--{css}[title]`, `p.dug-dashboard__scan-counts` joined with ` · ` (failed count in
`strong.dug-dashboard__scan-failed`), `p.dug-dashboard__scan-problem`. Inventory: `section.dug-inventory` of
`a.dug-inventory__cell` with `.dug-inventory__label`, `.dug-inventory__value`; labels `My Images`, `Observed Images`,
`Runtime Containers`, `Docker Instances`, `Base Images` (`GetMetricNavigationTarget` keys renamed accordingly, its
`Vulnerabilities` case removed as unused). Skeleton: new `DashboardSkeleton` with `.dug-dashboard-skeleton__headline`,
three `.dug-dashboard-skeleton__panel`, one `.dug-dashboard-skeleton__strip`; `MetricGridSkeleton` and
`PageHeaderSkeleton`'s use on the dashboard go. New rules in `wwwroot/app.css` use only `--dug-*` tokens and include
`.dug-visually-hidden`. The old `hero-panel`, `metric-*` and `summary-*` rules stay for #459, which removes the old
styles (`AppStylesheetTests` asserts them).

Early draft PR: no

## Options considered

1. Counts: count what is listed (chosen) vs. keep finding counts with a second figure per list — decision 0080.
2. Data: reuse the page loaders (`GetRuntimeContainersCoreAsync`, `GetVulnerabilityOverviewCoreAsync`,
   `LoadObservedImageListAsync`) and trim their output — lost: they load resource histories, affected images,
   scan statuses and vulnerability summaries the dashboard does not show (N1); extracting the per-item helpers
   shares the evaluation without that cost.
3. Advisory values: from all active findings (chosen, as the Vulnerabilities page the row links to) vs. only from
   running image versions — lost: the row would disagree with the page it opens (spec, *Challenge* 1).
4. Seam for N1: `SqliteTestDatabase` with a command-text interceptor — lost: SQLite cannot order by
   `DateTimeOffset`, which the scan history query does; `SetRecordingDbContext` works on InMemory.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `UI/DashboardViewData.cs` | members changed (*Signatures*) |
| DockerUpdateGuard | `UI/DashboardUpdateItemData.cs`, `UI/DashboardVulnerabilityItemData.cs`, `UI/DashboardRuntimeWarningItemData.cs`, `UI/DashboardHeadlineSegmentData.cs`, `UI/DashboardScanCountData.cs` | new |
| DockerUpdateGuard | `UI/DashboardTextFormatter.cs`, `UI/DashboardScanStripFormatter.cs` | new |
| DockerUpdateGuard | `UI/ApplicationViewService.cs` | `GetDashboardAsync` and the extracted helpers |
| DockerUpdateGuard | `Components/Pages/Dashboard.razor`, `Dashboard.razor.cs` | rewritten |
| DockerUpdateGuard | `Components/Common/DashboardSkeleton.razor` | new (markup only) |
| DockerUpdateGuard | `Components/Common/MetricGridSkeleton.razor(.cs)` | deleted |
| DockerUpdateGuard | `wwwroot/app.css` | new dashboard rules |

## Signatures (for the Dev's skeleton)

DashboardViewData keeps its five inventory counts, VulnerabilityScanningEnabled, VulnerabilityConfigurationHint and
RecentScans, and gains:

- `DashboardViewData.UpdateCount` — public int, get/set
- `DashboardViewData.Updates` — public IReadOnlyList<DashboardUpdateItemData>, get/set, = []
- `DashboardViewData.VulnerabilityCount` — public int, get/set
- `DashboardViewData.Vulnerabilities` — public IReadOnlyList<DashboardVulnerabilityItemData>, get/set, = []
- `DashboardViewData.VulnerabilityAdvisorySeveritySummary` — public VulnerabilitySeveritySummaryViewData, get/set,
  = new()
- `DashboardViewData.RuntimeWarningCount` — public int, get/set
- `DashboardViewData.RuntimeWarnings` — public IReadOnlyList<DashboardRuntimeWarningItemData>, get/set, = []

Deleted: its members ActiveUpdateFindingCount, OwnImageBaseRuntimeWarningCount, ActiveVulnerabilityFindingCount and
VulnerabilitySeveritySummary.

New classes in DockerUpdateGuard.UI, one file each, auto-properties with public getters and setters (JSON
persistence), non-null strings initialized to string.Empty and lists to []:

- `public class DashboardUpdateItemData` — Guid DockerInstanceId, string ContainerId, string ContainerName, string
  DockerInstanceName, string CurrentTag, string? ResolvedVersionTag, string? AvailableUpdateVersionTag
- `public class DashboardVulnerabilityItemData` — string AdvisoryId, string Severity, decimal? CvssScore,
  IReadOnlyList<string> AffectedPackages, IReadOnlyList<string> FixedVersions, int AffectedContainerCount
- `public class DashboardRuntimeWarningItemData` — Guid Id, string Name, string BaseRuntimeAlertSummary
- `public class DashboardHeadlineSegmentData` — string Text, StatusTone Tone
- `public class DashboardScanCountData` — string Status, int Count

- `public static class DashboardTextFormatter`
- `public static IReadOnlyList<DashboardHeadlineSegmentData> GetHeadlineSegments(int updateCount, int runtimeWarningCount, int vulnerabilityCount)`
- `public static string FormatCount(int count, string singular, string plural)`
- `public static string FormatSubLine(DashboardViewData dashboard)`
- `public static string FormatFooterLink(int totalCount, int shownCount, string pageName)`
- `public static string FormatCurrentTag(DashboardUpdateItemData item)`
- `public static string FormatVulnerabilityTitle(DashboardVulnerabilityItemData item)`
- `public static string FormatVulnerabilityDetail(DashboardVulnerabilityItemData item)`

- `public static class DashboardScanStripFormatter`
- `public static IReadOnlyList<DashboardScanCountData> GetStatusCounts(IReadOnlyList<ScanHistoryItemData> scans)`
- `public static string FormatCountText(DashboardScanCountData count)`
- `public static string FormatStripLabel(IReadOnlyList<DashboardScanCountData> counts)`
- `public static string FormatSegmentTitle(ScanHistoryItemData scan)`
- `public static string GetSegmentCssName(string status)`
- `public static ScanHistoryItemData? FindLatestProblemScan(IReadOnlyList<ScanHistoryItemData> scans)`
- `public static string FormatProblemScanLine(ScanHistoryItemData scan)`

DashboardSkeleton is a markup-only component (no code-behind) whose skeleton is an empty file. Deleted: the
MetricGridSkeleton component, both files. Names were checked against *Writing code*: no nested type, at most three
parameters, no parameter named after a keyword.

## Test files

New: `src/Tests/DockerUpdateGuard.Tests/DashboardTextFormatterTests.cs`, `DashboardScanStripFormatterTests.cs`,
`ApplicationViewServiceDashboardTests.cs`, `DashboardSkeletonTests.cs`, `DashboardPersistentStateTests.cs`,
`AppStylesheetDashboardTests.cs`, and the double `Data/SetRecordingDbContext.cs` (a `DockerUpdateGuardDbContext`
whose `Set<TEntity>()` override records the requested entity types). Adapted: `DashboardRenderTests.cs`.

Existing test code on changed signatures, all adapted by the Tester in step 5:

- `DashboardRenderTests.cs`: `DashboardRecentScansDescriptionNamesOnlyRecordedRunTypes` and
  `DashboardRecentScanStatusChipShowsStatusColorAsync` deleted (section gone); `DashboardWithConfiguredAccountRendersMetricTiles`,
  `DashboardWithSharedBaseImagesRendersSharedBaseImagesLabelsAsync` and `DashboardWithRecentScanRendersStartedInUtcAsync`
  replaced by the AC7 and AC2/AC6 tests; the deleted view-data members leave its initializers.
- `ApplicationViewServiceTests.cs`: `ApplicationViewServiceDashboardReturnsAggregateCountsAsync` (asserts the new
  counts of its seed) and `ApplicationViewServiceDashboardExcludesFindingsForInactiveRuntimeImageVersionsAsync`
  (`VulnerabilityCount` 1, advisory summary without the retired critical one).
- `DashboardTests.cs`: DataRow `Shared Base Images` → `Base Images`.
- `MetricGridSkeletonTests.cs`: deleted.

Files no unit test can cover: none.

## Areas

- `docs/areas/web-ui.md` (+480 words; about 4,178 now, so about 4,660 against `AREA_MAX_WORDS` 5000: no split): the
  dashboard row of *Pages and routes*; a new *Dashboard* subsection under *Behavior* with the spec's rules (headline,
  sub line, the three lists with limits, orders, row content, links, footers and empty texts, the hidden runtime
  panel, the all-clear state, the scan strip and its texts, the inventory cells); *General*: the scan status chip
  sentence without the dashboard; *Light and dark mode*: "the figures of the dashboard's inventory strip" instead of
  "metric cards"; *Related decisions*: 0080.

## Documentation updates

- `docs/areas/web-ui.md` — as *Areas* (Dev).
- `docs/UNIT_TESTS.md` (Test doubles +16 words): `SetRecordingDbContext` (`Data/`) — a database that records which
  entity sets the code asks for; and the bUnit example's assert message no longer says "metric tile" (Tester).
- `docs/ARCHITECTURE.md`: none (section 9 names no dashboard content). No changelog exists.

## Architecture check

Pages read only through `IApplicationViewService` (section 9): kept, the interface is unchanged. The dashboard keeps
`DashboardRefreshState` and its persisted state key. No guarantee of `.squad/project.md` is touched.

## Security considerations

- [x] No limits on parsed input.
- [x] Exceptions: a load failure keeps the existing fixed text `Loading the dashboard failed: <reason>`
  (`PageLoader`); no new path reaches the user. Texts from Docker, registries and scanners are bound as Razor text
  (encoded), never as `MarkupString` (E10).

## Decision records

- `docs/decisions/0080-the-dashboard-counts-the-containers-advisories-and-own-images-it-lists.md` (Proposed)

## Out of scope / follow-ups

- Removing the old dashboard styles and their `AppStylesheetTests`: #459.
- `docs/ui-concept/README.md` (an older concept describing metric tiles) stays as a historical concept.

## Challenge notes

The plan holds up. I found no major objections and five minor ones, each written as an instruction the Dev and Tester can follow. Plan checked: /home/user/DockerUpdateGuard/specs/feature-453-dashboard-attention/plan.md (with spec.md, tasks.md and docs/decisions/0080-the-dashboard-counts-the-containers-advisories-and-own-images-it-lists.md).

**Fact 15 and the test seam: confirmed.**
- I loaded EF Core 11.0.0's `Microsoft.EntityFrameworkCore.dll` in a scratch console app and checked `DbContext` by reflection. `DbSet<TEntity> Set<TEntity>()` is `virtual=True final=False`, and so is `Set<TEntity>(string)`.
- Every `DbSet` property in `src/DockerUpdateGuard.Data/DockerUpdateGuardDbContext.cs:30-100` calls `Set<T>()`.
- No entity has a navigation to `DockerInstanceResourceSample` or `RuntimeContainerResourceSample`. So samples can only be read through `_dbContext.RuntimeContainerResourceSamples` (`ApplicationViewService.cs:828`, `:924`) or `DockerInstanceResourceSamples` (`:850`, `:945`), and the override sees every such read.
- A subclass that takes `DbContextOptions<DockerUpdateGuardDbContext>` already works: `src/Tests/DockerUpdateGuard.Tests/Data/GatedSaveChangesDbContext.cs` does exactly that. `ApplicationViewService` takes the context directly (`ApplicationViewService.cs:83`).
- Fact 17 (SQLite cannot order by `DateTimeOffset`) stands: `SqliteTestDatabase.cs` sets up no `DateTimeOffset` converter.

**Other facts I checked: all confirmed.**
- Fact 3: tag fallback at `:1235-1243`.
- Fact 4: resource histories are loaded at `:413`.
- Fact 5: the overview at `:1109-1180`.
- Fact 6: alert lookups at `:283-307` and `:1360-1363`.
- Fact 7: `GetScanHistoryCoreAsync` at `:540-552`.
- Fact 8: protected assets in `MainLayout.razor.cs` around line 368.
- Fact 9: `TimestampFormatter.cs:15` uses `yyyy-MM-dd HH:mm 'UTC'`.
- Facts 12 to 14: `SeverityBar.razor.cs:37` folds `OtherCount` into low; `SectionPanel` has the parameters the plan names; `AppStylesheetTests.cs:446-467` asserts the `metric-card`/`summary-card` rules.
- `StatusTone` has `Neutral`, `Warning`, `Danger` and `Success`, and `StatusToneFormatter.GetSeverityTone` exists.
- The prescribed assertion for `ApplicationViewServiceDashboardExcludesFindingsForInactiveRuntimeImageVersionsAsync` (`VulnerabilityCount` 1, summary without the retired critical finding) matches its fixture. The retired finding has its own advisory id, CVE-2026-0002, at `ApplicationViewServiceTests.cs:805`, so E6 does not merge it.
- `DashboardFailedRefreshKeepsDashboardAndLogs` still holds, because `kept-scan-subject` ends up in the new segment `title`.
- `DashboardTests.cs:32-36` has no DataRow for `Vulnerabilities`, so removing that case breaks no test.
- Tag selections (`:1621`) are read only on the detail page, so the list page and the dashboard agree on `Update available`.

**Objections (all minor):**

1. **The vulnerability query loads every active finding.** The *Vulnerabilities* step (plan, *Approach* step 2) loads all active `VulnerabilityFindings` across the fleet as full entities on every dashboard load and every refresh signal. Today's dashboard only runs a database-side grouped count limited to the running image versions (`ApplicationViewService.cs:753-767`). That makes the landing page's load grow with findings on images no container runs, against the spirit of N1. Instruction to the Dev:
   - First query the distinct `AdvisoryId`s of active findings whose `ImageVersionId` is a running image version.
   - Then load only the active findings of those advisories.
   - Project to the columns the helpers need: `AdvisoryId`, `ImageVersionId`, `Severity`, `CvssScore`, `AffectedPackage`, `FixedVersion`.
   - Compare advisory ids case-insensitively, as the `OrdinalIgnoreCase` grouping does.
   - E6 results stay the same.

2. **The resource test needs a positive control.** `ApplicationViewServiceDashboardRequestsNoResourceSampleSetsAsync` only asserts that something is absent, and today's `GetDashboardAsync` (`:1806-1863`) reads no samples either. So the test is green before the change and would stay green if the override recorded nothing, for example if it were declared `new` instead of `override`. Instruction to the Tester: also assert that `ContainerSnapshot` is among the recorded entity types, then assert that neither resource sample type is.

3. **`PageHeaderSkeleton` would be left unused.** The dashboard is its only user (`Components/Pages/Dashboard.razor:14`; a grep of `src` finds no other page). The plan drops it from the dashboard and leaves the component and `src/Tests/DockerUpdateGuard.Tests/PageHeaderSkeletonTests.cs` orphaned. Instruction: delete `PageHeaderSkeleton.razor(.cs)` and its tests in the same task that deletes `MetricGridSkeleton` (tasks 7 and 8), or keep using it inside `DashboardSkeleton`.

4. **`DashboardSkeleton` should have a code-behind.** The plan makes it markup-only, but every component under `Components/Common` has one, the skeletons included (`PageHeaderSkeleton.razor.cs:6` is `public sealed partial class PageHeaderSkeleton;`). Only `App`, `Routes`, `NotFound`, `Error` and `_Imports` have none. Instruction to the Dev: add `Components/Common/DashboardSkeleton.razor.cs` with a documented `public sealed partial class DashboardSkeleton;`, as `PageHeaderSkeleton` does.

5. **`README.md` describes the old dashboard.** `README.md:20` says "**Dashboard**: summary view of the current inventory", which no longer describes the page. Instruction to the Dev: update that line in task 11, for example "what needs attention: containers with updates, advisories in running containers, own base runtime warnings and the last scans".

I edited no files; the only thing I created is the reflection check project under `/tmp/claude-0/-home-user-DockerUpdateGuard/707101a9-b836-5ed5-ab6e-85e65ff789e1/scratchpad/efcheck`.
