# Plan: Runtime container detail shows run-level scan history that is not about the container

Source: Issue #698
Tier: standard — the page changes which data a section shows (a behavior change of the UI and its view data), no security control is created, changed or removed.
Security areas touched: Failure messages and remote text (the section stops showing scan-run error messages and shows the container's stored update assessment messages instead; `RuntimeContainerDetail.razor`, also listed under *Container actions*, is edited outside the actions panel)

## Problem / root cause

`ApplicationViewService.GetRuntimeContainerScanHistoryAsync` (`src/DockerUpdateGuard/UI/ApplicationViewService.cs:1032-1055`)
maps each of the container's latest 20 snapshots to a `ScanHistoryItemData` whose `Status`, `TriggerSource`,
`StartedAtUtc`, `CompletedAtUtc` and `ErrorMessage` come from the snapshot's `ScanRun` (line 1050: `ErrorMessage =
entity.ScanRun?.ErrorMessage ?? entity.UpdateAssessmentMessage`). A runtime scan run covers every container of the
instance (`RuntimeContainerScanOrchestrator.cs:526-533` sets only `DockerInstanceId`), so a run made *Partial* or
*Failed* by another container shows that status and message on this container's page, rendered by the shared
`ScanHistoryTable` (`RuntimeContainerDetail.razor:308-310`).

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | Rows take status, trigger, times and error from the run; the error falls back to `UpdateAssessmentMessage` | `ApplicationViewService.cs:1036-1052` | confirmed |
| 2 | A runtime scan run is per Docker instance, not per container | `RuntimeContainerScanOrchestrator.cs:526-533` (`DockerInstanceId`, no container id) | confirmed |
| 3 | Snapshots are filtered by `DockerInstanceId` + `ContainerId`, newest `RecordedAtUtc` first, 20 rows | `ApplicationViewService.cs:1036-1043` | confirmed |
| 4 | The snapshot carries its own `UpdateAssessmentStatus` (7 values) and `UpdateAssessmentMessage` | `ContainerSnapshot.cs:68,73`; `UpdateAssessmentStatus.cs` | confirmed |
| 5 | `FormatUpdateAssessmentStatus` already turns the status into the page's texts (`Up to date` … `Not evaluated`), and `StatusToneFormatter` has a tone for each (`Failed` danger, `Update available` warning, `Up to date` success, `Manual review required` info, the rest neutral) | `ApplicationViewService.cs:227-239`; `StatusToneFormatter.cs:15-28` | confirmed |
| 6 | `ScanRunId` is nullable and set to null when the run is deleted | `ContainerSnapshot.cs:28`; `ContainerSnapshotConfiguration.cs:76-79` (`SetNull`) | confirmed |
| 7 | Issue: "a container without snapshots shows the existing empty text" | `ScanHistoryTable.razor` has no empty text (`ScanHistoryTableTests.ScanHistoryTableWithoutScansShowsNoRows`: header only); and the detail is `null` (not-found page) when the container has no snapshot, because the latest snapshot is loaded by the same filter first (`ApplicationViewService.cs:1806-1811`, `1720-1730`) — a loaded page always has ≥ 1 row; AC3 reworded | refuted |
| 8 | Observed image runs are scoped to the image | `ImageScanOrchestrator.cs:216-226` creates one run per observed image with `ObservedImageId`; `GetObservedImageScanHistoryAsync` filters on it (`ApplicationViewService.cs:1013-1023`) | confirmed |
| 8a | The scoping holds on real data | to verify: Product Manager on their instance, step 9 (the session has no live database); a wrong scoping becomes a linked issue | unverified |
| 9 | `ScanHistoryTable` is used by the runtime container page and `ImageDetailView` only; the Scan History list renders its own table | grep `ScanHistoryTable` in `src/DockerUpdateGuard` | confirmed |
| 10 | The section is described in `docs/areas/detail-pages.md:77`, not in `web-ui.md`; `web-ui.md:320` says run error messages show "in … the detail pages" | the files | confirmed |
| 11 | The changed files carry no analyzer diagnostic today | each passed the *Analyzer gate* in its last change (`ApplicationViewService.cs` #678, `RuntimeContainerDetail.razor` #663); the Code Officer's gate run re-checks | confirmed |

## Acceptance criteria

- AC1: A container whose snapshot belongs to a run that ended *Partial* or *Failed* with a run error message (caused
  by another container) shows neither the run's status nor its error message in its *Check history*; its row shows the
  snapshot's own update status text (`Up to date` …) and the snapshot's `UpdateAssessmentMessage` (nothing when null).
  The section has exactly the columns `Recorded`, `Update status`, `Trigger`, `Message`.
- AC2: A snapshot whose own assessment is *Failed* shows the row status `Failed` as a status chip in the danger tone
  and its assessment message.
- AC3: The rows are the container's snapshots on its Docker instance only (other containers and instances excluded),
  newest `RecordedAtUtc` first, at most 20; `Trigger` is the run's trigger source (`Manual`, `Scheduled`) and `—` for a
  snapshot without a stored run.
- AC4: The observed/own image detail pages and the Scan History list are unchanged (`ScanHistoryTable`,
  `ScanHistoryItemData` and their callers untouched).
- AC5: Page, area documents and tests use the name *Check history*; no text under `docs/areas/`, `docs/ARCHITECTURE.md`,
  `README.md` or `src/` still describes the runtime container section as scan history of runs (the design concepts
  under `docs/ui-concept/` are historical and stay).

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `ApplicationViewServiceGetRuntimeContainerDetailAsyncCheckHistoryShowsSnapshotAssessmentNotRunOutcomeAsync` (DataRow `Partial`, `Failed`: run with `ErrorMessage` "other container failed", snapshot `UpToDate` with message, and a second snapshot with null message → row status `Up to date`, message as stored / null) | `ApplicationViewServiceTests.cs` |
| AC1 | `RuntimeContainerDetailCheckHistoryShowsAssessmentColumns` (header texts in order, row values, no `.dug-status` scan indicator in the panel) | `RuntimeContainerDetailRenderTests.cs` |
| AC2 | `ApplicationViewServiceGetRuntimeContainerDetailAsyncCheckHistoryShowsFailedAssessmentAsync` | `ApplicationViewServiceTests.cs` |
| AC2 | `RuntimeContainerDetailCheckHistoryShowsUpdateStatusChipAsync` (DataRow `Failed`/danger, `Update available`/warning, `Up to date`/success) — replaces `RuntimeContainerDetailScanHistoryShowsStatusIndicatorAsync` | `RuntimeContainerDetailTests.cs` |
| AC3 | `ApplicationViewServiceGetRuntimeContainerDetailAsyncCheckHistoryLoadsTwentyMostRecentSnapshotsOfContainerAsync` (22 snapshots of the container, one of another container, one on another instance; ordering, count, trigger `Manual`/`Scheduled`, `TriggerSource` null without run) | `ApplicationViewServiceTests.cs` |
| AC3 | `RuntimeContainerDetailCheckHistoryWithoutRunShowsDash` | `RuntimeContainerDetailRenderTests.cs` |
| AC4 | existing, unchanged and green: `ScanHistoryTableTests`, `ScanHistoryRenderTests`, `MyImageDetailTests`, `ImageDetailPageHelper` users; check: Reviewer confirms `ScanHistoryTable.*`, `ScanHistoryItemData.cs`, `ImageDetailView.razor` and `ScanHistory.razor*` are not in the diff | — |
| AC5 | `RuntimeContainerDetailRenderTests` panel order test (line ~602) expects `Check history`; check: Reviewer greps `docs/areas`, `docs/ARCHITECTURE.md`, `README.md`, `src/` for `Scan history`/`ScanHistory` near the runtime container page | `RuntimeContainerDetailRenderTests.cs` |

## Approach

1. New view type `ContainerCheckViewData` (`src/DockerUpdateGuard/UI/`), beside `ContainerActionRunViewData`; it has
   no run status, no run error and no run times.
2. `RuntimeContainerDetailViewData.ScanHistory` is replaced by `CheckHistory`.
3. The private `GetRuntimeContainerScanHistoryAsync` becomes `GetRuntimeContainerCheckHistoryAsync`: same query
   (`Include(ScanRun)`, filter, order, `Take(20)`, `AsNoTracking`), mapping `RecordedAtUtc`, `UpdateStatus =
   FormatUpdateAssessmentStatus(entity.UpdateAssessmentStatus)`, `UpdateMessage = entity.UpdateAssessmentMessage`,
   `TriggerSource = entity.ScanRun?.TriggerSource.ToString()`. Call site `ApplicationViewService.cs:1818` assigns
   `detail.CheckHistory`. Method length stays as today.
4. `RuntimeContainerDetail.razor`: the panel `Scan history` becomes `<SectionPanel Title="Check history">` with an
   inline `MudTable` as the *Container actions* table (`Hover="true" Dense="true" Breakpoint="Breakpoint.Sm"
   Class="section-table"`). Layout, columns in this order, `DataLabel` equal to the header:
   `Recorded` (`TimestampFormatter.Format(RecordedAtUtc)`), `Update status` (`StatusChip` with
   `StatusToneFormatter.GetStatusTone(UpdateStatus)`), `Trigger` (`TriggerSource`, `—` when null), `Message`
   (`UpdateMessage`, empty when null). No meta text, no description line, no empty text (fact 7: a loaded page has a
   row). The panel stays last in the main column.
5. `ScanHistoryTable`, `ScanHistoryItemData`, `MapScanRun` and the image/list pages are not touched.

Early draft PR: no

## Options considered

- **Chosen: dedicated row type and inline table.** Only fields true for the container can reach the page.
- *Reduced `ScanHistoryItemData` mapping in the shared `ScanHistoryTable`*: lost — the table's `Status` column renders
  `ScanStatusIndicator` (run statuses) and its headers are `Started`/`Error`; showing assessment statuses would need
  parameters on a table the image pages share (AC4 risk), and the type would still carry run fields a later edit could
  fill again.
- *New shared component `ContainerCheckHistoryTable`*: lost — one user; the page already renders its *Container
  actions* table inline, and render tests of the page cover it.
- *Keep the title "Scan history"*: lost — the rows are no scans but the container's update checks; the issue leaves
  the name to the Lead.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `UI/ContainerCheckViewData.cs` | new |
| DockerUpdateGuard | `UI/RuntimeContainerDetailViewData.cs` | `ScanHistory` → `CheckHistory` |
| DockerUpdateGuard | `UI/ApplicationViewService.cs` | history method renamed and remapped, call site |
| DockerUpdateGuard | `Components/Pages/RuntimeContainerDetail.razor` | *Check history* panel |

## Signatures (for the Dev's skeleton)

- `public class ContainerCheckViewData` with, in `#region Properties`:
  `public DateTimeOffset RecordedAtUtc { get; set; }`,
  `public string UpdateStatus { get; set; } = "Not evaluated";`,
  `public string? UpdateMessage { get; set; }`,
  `public string? TriggerSource { get; set; }`
- `public IReadOnlyList<ContainerCheckViewData> CheckHistory { get; set; } = [];` on `RuntimeContainerDetailViewData`
- Deleted: `RuntimeContainerDetailViewData.ScanHistory` is removed.

The renamed private method is described in *Approach* step 3. All names pass the *Analyzer gate* rules (PascalCase,
`ViewData` suffix as the sibling types, no new parameters).

## Test files

- `src/Tests/DockerUpdateGuard.Tests/ApplicationViewServiceTests.cs`
- `src/Tests/DockerUpdateGuard.Tests/RuntimeContainerDetailRenderTests.cs`
- `src/Tests/DockerUpdateGuard.Tests/RuntimeContainerDetailTests.cs`

Existing test code that calls the changed signature, adapted by the Tester:
`RuntimeContainerDetailRenderTests.RuntimeContainerDetailWithSelectionAndScanHistoryRendersUtcTimestampsAsync`
(`detail.ScanHistory` → `CheckHistory` with `RecordedAtUtc`, renamed `…WithSelectionAndCheckHistory…`), the panel
order list at `RuntimeContainerDetailRenderTests.cs:602` (`Check history`),
`RuntimeContainerDetailTests.RuntimeContainerDetailScanHistoryShowsStatusIndicatorAsync` and its helper
`FindScanHistoryIndicators` (replaced by the AC2 chip test and a helper for the *Check history* panel).

Files of the change no unit test can cover: none.

## Areas

- `docs/areas/detail-pages.md (+40 words)`: *Main column* item 7 of the Runtime Container detail.
- `docs/areas/web-ui.md (+1 word)`: line 320, "the detail pages" → "the image detail pages".

## Documentation updates

Dev, once the code is green:
- `docs/areas/detail-pages.md`, item 7: *Check history* with `Recorded`, `Update status` (status chip in the tone of
  the update status), `Trigger` (`—` without a stored run) and `Message` (the stored update assessment message) of
  the container's 20 most recent snapshots on its instance, newest first; no scan run status or error, which the Scan
  History page shows.
- `docs/areas/web-ui.md:320`: run error messages show on the image detail pages, not the runtime container page.
- Swept without change: `docs/ARCHITECTURE.md:459` (the scan history table stays shared, by the two image pages),
  `scan-engine.md`, `update-detection.md`, `container-actions.md`, `README.md` (none names the section). No changelog
  file exists; the PR carries its release-notes label (`bug`).

## Architecture check

Layering unchanged (view data in `UI/`, query in `ApplicationViewService`); no guarantee of `.squad/project.md` is
touched. The page shows less run data; the messages it shows are the stored assessment messages already shown in its
*Details* panel (`UpdateMessage`).

## Security considerations

- [x] No limits.
- [x] Exceptions reaching a user-visible message: none new; `UpdateAssessmentMessage` is written by the scan from fixed
  reasons ([Integration failures](../../docs/areas/integration-failures.md)) and rendered Razor-encoded as today.

## Decision records

- none: no decision beyond the obvious fix

## Out of scope / follow-ups

- Real-data check of the observed image run scoping (fact 8): Product Manager in step 9; a wrong scoping becomes a linked issue.
- #697 (Manual review for two-part tags), the Scan History page, scan runs and their retention.
