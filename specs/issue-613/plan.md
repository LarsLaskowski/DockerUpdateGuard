# Plan: Docker Instance detail loads a resource history it does not show

Source: Issue #613
Tier: standard — the Docker Instance detail gains a visible *Resource usage* panel (a behavior change) and three pages move their usage cells into one shared component; no security control is touched.
Security areas touched: none

## Problem / root cause

`ApplicationViewService.GetDockerInstanceDetailAsync` (`src/DockerUpdateGuard/UI/ApplicationViewService.cs:2170-2210`)
reads the instance's resource history (line 2185, `GetDockerInstanceResourceHistoryAsync`, at most 48 samples of the
last 24 hours) and sets `CurrentResourceUsage` and `ResourceUsageHistory` (lines 2203-2204). Commit `64f8ffc` removed
the summary and charts from `DockerInstanceDetail.razor` and moved them to `DockerInstances.razor`, shown only while
exactly one instance is configured. Since then the detail route discards both values, and with two or more instances
the stored instance history is shown on no page. #459 specified a *Resource usage* panel for the detail page only
"when the page shows usage for the instance today", so the flat refresh left it out (`docs/areas/detail-pages.md`:
"no resource usage panel").

Decision ([0086](../../docs/decisions/0086-the-docker-instance-detail-shows-the-resource-usage-of-its-instance.md)):
show the panel; the query stays.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | `GetDockerInstanceDetailAsync` reads the history and current usage (issue: "around lines 2167 and 2185-2186") | `ApplicationViewService.cs:2185` reads the history, `:2203-2204` sets both properties; the method starts at 2170 | confirmed |
| 2 | No page has shown them since `64f8ffc` (issue) | `DockerInstanceDetail.razor` renders neither; but `DockerInstances.razor:28-56` renders both from `GetDockerInstanceDetailAsync` (called in `DockerInstances.razor.cs:139-140` when `instances.Count == 1`), added by `64f8ffc` itself; true for the detail page only | refuted |
| 3 | Dropping the query from `GetDockerInstanceDetailAsync` would break the list's single-instance panel | fact 2 | confirmed |
| 4 | The page already persists the history in its prerender state | `DockerInstanceDetail.razor.cs` `PersistDetail` persists the whole `DockerInstanceDetailViewData` | confirmed |
| 5 | The usage cells markup is identical on Runtime Container detail and Docker Instances, differing only in the empty text | `RuntimeContainerDetail.razor:213-236`, `DockerInstances.razor:31-55` | confirmed |
| 6 | The null-to-`n/a` formatters `FormatCpu`, `FormatMemory`, `FormatNetwork` exist as identical private copies in four pages | `DockerInstanceDetail.razor.cs:85-110`, `DockerInstances.razor.cs:79-105`, `RuntimeContainerDetail.razor.cs:194-219`, `RuntimeContainers.razor.cs:109-134` | confirmed |
| 7 | `.dug-usage` styles are global, not scoped to the two-column detail grid | `wwwroot/app.css:1142-1190` | confirmed |
| 8 | The README promises resource usage over time for Docker instances | `README.md:13` | confirmed |
| 9 | Related defect (follow-up issue): the detail's `LatestScanStatus`, `LatestScanCompletedAtUtc` (its own `ScanRuns` query), `PortainerEnabled` and `RuntimeContainerCount` are rendered by no page | `DockerInstanceDetail.razor` and `DockerInstances.razor` read only `Name`, `EndpointUri`, the two usage properties and `RuntimeContainers` of the detail | confirmed |
| 10 | An existing test pins the absence of the panel | `DockerInstanceDetailRenderTests.DockerInstanceDetailShowsNoDetailsColumnOrResourcePanel` | confirmed |

## Acceptance criteria

- AC1: The Docker Instance detail shows, between the page header and the *Containers* panel, a panel titled `Resource
  usage` with the meta text `Current value and the last 24 hours`, holding the cells `CPU`, `Memory` and `Network` in
  this order; each cell shows the instance's current value formatted as the Docker Instances list's single-instance
  panel does and, with stored samples, its history chart.
- AC2: Without a current sample each cell shows `n/a`; without stored samples the cells show no chart and the panel
  shows `No resource history is currently stored for this Docker instance.`, which is absent with samples.
- AC3: The *Resource usage* panel of the Runtime Container detail and the single-instance panel of the Docker Instances
  list render as before (labels, values, charts, empty texts `No resource history is currently stored for this
  container.` and `… for this Docker instance.`).
- AC4: `ResourceUsageFormatter.FormatCurrentCpu`, `FormatCurrentMemory` and `FormatCurrentNetwork` return `n/a` for
  no usage and otherwise `FormatCpuPercent(cpu)`, `FormatMemory(usage, limit)` and `{FormatBytesPerSecond(rx)} ↓ /
  {FormatBytesPerSecond(tx)} ↑`.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `DockerInstanceDetailShowsResourceUsagePanelBeforeContainers` (panel titles `Resource usage|Containers`, meta, labels, values, three charts); the adapted `DockerInstanceDetailShowsNoDetailsColumn` | `src/Tests/DockerUpdateGuard.Tests/DockerInstanceDetailRenderTests.cs` |
| AC2 | `DockerInstanceDetailResourceUsageWithoutSamplesShowsNotAvailableAndEmptyNote`; `ResourceUsageCellsWithSamplesShowsNoEmptyNote` | `DockerInstanceDetailRenderTests.cs`; `src/Tests/DockerUpdateGuard.Tests/ResourceUsageCellsTests.cs` |
| AC3 | existing, unchanged: `RuntimeContainerDetailUsageCellsShowValuesAndCharts`, `RuntimeContainerDetailUsageWithoutSamplesShowsNoChartAndEmptyText`, `DockerInstancesSingleInstanceWithHistoryRendersResponsiveCharts`, `DockerInstancesRenderSingleInstanceWithoutHistoryShowsEmptyHistoryText` | `RuntimeContainerDetailRenderTests.cs`, `DockerInstancesRenderTests.cs` |
| AC4 | `ResourceUsageFormatterFormatCurrentValuesWithoutUsageReturnNotAvailable`, `ResourceUsageFormatterFormatCurrentValuesWithUsageMatchExistingFormats` | `src/Tests/DockerUpdateGuard.Tests/ResourceUsageFormatterTests.cs` |

## Approach

1. **Formatter.** Add the three `FormatCurrent…` methods (*Signatures*) to `UI/ResourceUsageFormatter.cs`, bodies
   as the private copies of fact 6. Delete the private `FormatCpu`, `FormatMemory`, `FormatNetwork` of the four pages
   and call the shared methods at their remaining call sites (the table cells of `DockerInstanceDetail.razor`,
   `DockerInstances.razor`, `RuntimeContainers.razor`).
2. **Shared cells.** New `Components/Common/ResourceUsageCells.razor` (+ `.razor.cs`) renders exactly today's markup
   of fact 5: `div.dug-usage` with three `div.dug-usage__cell` (`span.dug-usage__label`, `span.dug-usage__value` from
   `FormatCurrent…(CurrentUsage)`, `ResourceHistoryChart` with `History` and the kind), then, when `History.Count ==
   0`, the `MudPaper.empty-state-panel` with `EmptyText`. `RuntimeContainerDetail.razor` and `DockerInstances.razor`
   replace their copies with it inside their existing `SectionPanel`s; no markup or class changes.
3. **Detail page.** `DockerInstanceDetail.razor` adds `<SectionPanel Title="Resource usage" Meta="Current value and
   the last 24 hours">` with `ResourceUsageCells` (`_detail.CurrentResourceUsage`, `_detail.ResourceUsageHistory`,
   `No resource history is currently stored for this Docker instance.`) before the *Containers* panel. Layout: two
   full-width panels in that order, no details column; the loading skeleton (header and one panel) stays.
4. **Service, view data, persisted state, CSS:** unchanged.
5. The Dev runs the *Image build check* before step 8 (new `.razor` content items).

Early draft PR: no

## Options considered

- **Show the panel (chosen).** Makes the loaded history visible for every instance; fulfils README's promise and the
  panel #459 sketched.
- **Drop the history from the detail's load.** Lost: the list's single-instance panel needs it (fact 3), so a second
  service method or a flag is needed, and with two or more instances the history stays invisible; it saves only one
  query of at most 48 rows.
- **No change.** Lost: keeps a discarded load and the gap for several instances.
- **Copy the cells into the detail page.** Lost: a third copy of the block (fact 5); one shared component instead.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `UI/ResourceUsageFormatter.cs` | three methods added |
| DockerUpdateGuard | `Components/Common/ResourceUsageCells.razor`, `.razor.cs` | new |
| DockerUpdateGuard | `Components/Pages/DockerInstanceDetail.razor`, `.razor.cs` | panel added; private formatters deleted |
| DockerUpdateGuard | `Components/Pages/DockerInstances.razor`, `.razor.cs` | cells → component; private formatters deleted |
| DockerUpdateGuard | `Components/Pages/RuntimeContainerDetail.razor`, `.razor.cs` | cells → component; private formatters deleted |
| DockerUpdateGuard | `Components/Pages/RuntimeContainers.razor`, `.razor.cs` | private formatters deleted |

## Signatures (for the Dev's skeleton)

In `DockerUpdateGuard.UI.ResourceUsageFormatter`:

- `public static string FormatCurrentCpu(ResourceUsagePointViewData? usage)`
- `public static string FormatCurrentMemory(ResourceUsagePointViewData? usage)`
- `public static string FormatCurrentNetwork(ResourceUsagePointViewData? usage)`

In `DockerUpdateGuard.Components.Common`:

- `public partial class ResourceUsageCells`
- `[Parameter] public ResourceUsagePointViewData? CurrentUsage { get; set; }`
- `[Parameter] public IReadOnlyList<ResourceUsagePointViewData> History { get; set; } = [];`
- `[Parameter] public string EmptyText { get; set; } = string.Empty;`

Deleted: the private static `FormatCpu`, `FormatMemory` and `FormatNetwork` of `DockerInstanceDetail`,
`DockerInstances`, `RuntimeContainerDetail` and `RuntimeContainers`; the Dev deletes them in step 4 together with the
switch of their call sites, so the skeleton builds. The skeleton's `ResourceUsageCells.razor` is empty, so the AC1/AC2
page tests fail until step 6.

## Test files

`DockerInstanceDetailRenderTests.cs`, `ResourceUsageCellsTests.cs` (new), `ResourceUsageFormatterTests.cs`.

Existing test code: `DockerInstanceDetailShowsNoDetailsColumnOrResourcePanel` asserts the panel is absent; the Tester
adapts it in step 5 to `DockerInstanceDetailShowsNoDetailsColumn` (panel titles `Resource usage|Containers`, the
`Resource usage` absence assertion dropped, the details-column assertions kept). No signature a test calls changes.

Files no unit test can cover: none.

## Areas

- `docs/areas/detail-pages.md` (+45 words): *Docker Instance detail* names the *Resource usage* panel before
  *Containers* (meta, cells as the Runtime Container detail, the empty text of AC2), and "There is no *Details* column
  and no resource usage panel." becomes "There is no *Details* column.".

## Documentation updates

- `docs/areas/detail-pages.md` as *Areas* (Dev).
- `docs/ARCHITECTURE.md`, the `Components\Common` list: add the resource usage cells shared by the Runtime Container
  detail, the Docker Instance detail and the Docker Instances list (Dev).
- Swept, no change: `docs/areas/list-pages.md` (the single-instance panel is unchanged), `docs/areas/web-ui.md`
  (route row and the 48-sample rule still hold), `README.md:13`.

## Architecture check

No guarantee of `.squad/project.md` is touched: read-only display of data already loaded; the endpoint stays masked.

## Security considerations

- [x] No limits: no parsed input.
- [x] None: no exception reaches a new message.

## Decision records

- `docs/decisions/0086-the-docker-instance-detail-shows-the-resource-usage-of-its-instance.md` (Proposed)

## Out of scope / follow-ups

- Follow-up issue — title: `[UI] Docker Instance detail loads scan status, Portainer flag and container count it does
  not show`; body: `GetDockerInstanceDetailAsync` sets `LatestScanStatus`, `LatestScanCompletedAtUtc` (a `ScanRuns`
  query), `PortainerEnabled` and `RuntimeContainerCount`, which neither the Docker Instance detail nor the Docker
  Instances list renders; decide whether to show them or drop them. Found while planning #613.

## Challenge notes

Devil's Advocate, mode `plan`, issue #613 (`/home/user/DockerUpdateGuard/specs/issue-613/plan.md`)

The plan holds up. I checked its claims against the code and found nothing wrong:
- **Fact 1, the load.** `src/DockerUpdateGuard/UI/ApplicationViewService.cs:2185` reads the history and `:2203-2204` sets both properties. `GetCurrentResourceUsage` (`:206-209`) is `history[0]`, the newest sample. So with real data, a current value without a history cannot happen, and AC2's "n/a + empty note" is the single state with no samples.
- **Facts 2 and 3, the list still needs the query.** `DockerInstances.razor:28-56` renders both values from the single-instance detail, so dropping the query would break the list. The *Options considered* entry is correct.
- **Fact 6, the four formatter copies are identical.** I compared them in `DockerInstanceDetail.razor.cs:85-110`, `DockerInstances.razor.cs:79-105`, `RuntimeContainerDetail.razor.cs:194-219` and `RuntimeContainers.razor.cs:109-134`. Their other call sites are the table cells the plan lists (grep).
- **Moving markup into a child component.** There is no scoped CSS: no `*.razor.css` exists. The `.dug-usage` rules are global (`wwwroot/app.css:1142-1190`). The existing selectors still match, because a Blazor component adds no wrapper element: `.dug-usage > *` in `RuntimeContainerDetailRenderTests.cs:72` and `.dug-panel__body .empty-state-panel` in `DockerInstancesRenderTests.cs:277`.
- **Charts with one sample.** `ResourceHistoryChart.razor.cs:145` draws a chart for `Count > 0`. So "with stored samples, its history chart" in AC1 holds with the one-sample fixture of the test being adapted (`DockerInstanceDetailRenderTests.cs:170-177`).
- **AC3 tests.** All four exist (`RuntimeContainerDetailRenderTests.cs:59,106`, `DockerInstancesRenderTests.cs:240,266`). `plan-check.py issue-613 --matrix` marks AC3 `pass`; AC1, AC2 and AC4 are MISSING, as expected before the Tester runs.
- **Decision records.** No accepted record conflicts with 0086 (grep of `docs/decisions` for the Docker Instance detail and the single instance). The README index lists 0086.

Objections:

1. `minor`: Once the three private formatters are deleted, the `#region Static methods` of `src/DockerUpdateGuard/Components/Pages/DockerInstanceDetail.razor.cs` (lines 79-112) is empty, because they are its only members. Why it matters: an empty region would be left behind, and the Reviewer and the analyzer gate flag those. Instruction for the Dev: remove the empty `#region Static methods` / `#endregion // Static methods` pair from `DockerInstanceDetail.razor.cs` in the same step that deletes the formatters. After the deletion, check the same region in the other three pages; they still hold other static methods, but confirm none is left empty.
