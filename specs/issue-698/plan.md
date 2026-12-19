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
| 8 | Image runs are scoped to the image; only My Image detail shows them (Observed Image detail never: issue premise refuted) | `ImageScanOrchestrator.cs:216-226` creates one run per observed image with `ObservedImageId`; `GetObservedImageScanHistoryAsync` filters on it (`ApplicationViewService.cs:1013-1023`); `ImageDetailView.razor:153` renders the panel only for `isMyImage` with runs; `detail-pages.md:128` | confirmed |
| 8a | The scoping holds on real data, seen on the My Image detail page | to verify: Product Manager on their instance, step 9 (the session has no live database); a wrong scoping becomes a linked issue | unverified |
| 9 | `ScanHistoryTable` is used by the runtime container page and `ImageDetailView` (My Image detail) only; the Scan History list renders its own table | grep `ScanHistoryTable` in `src/DockerUpdateGuard` | confirmed |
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
  newest `RecordedAtUtc` first, at most 20; `Trigger` is the enum name of the stored run's trigger source (any
  `ScanTriggerSource` value) and `—` for a snapshot without a stored run.
- AC4: The My Image and Observed Image detail pages and the Scan History list are unchanged (`ScanHistoryTable`,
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
| AC3 | `ApplicationViewServiceGetRuntimeContainerDetailAsyncCheckHistoryLoadsTwentyMostRecentSnapshotsOfContainerAsync` (22 snapshots of the container, one of another container, one on another instance; ordering, count, `TriggerSource` equal to the stored run's enum name, e.g. `Manual` and `Startup`, null without run) | `ApplicationViewServiceTests.cs` |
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
5. `ScanHistoryTable`, `ScanHistoryItemData`, `MapScanRun`, `ImageDetailView` and the Scan History page are not touched.

Early draft PR: no

## Options considered

- **Chosen: dedicated row type and inline table.** Only fields true for the container can reach the page.
- *Reduced `ScanHistoryItemData` mapping in the shared `ScanHistoryTable`*: lost — the table's `Status` column renders
  `ScanStatusIndicator` (run statuses) and its headers are `Started`/`Error`; showing assessment statuses would need
  parameters on the table My Image detail uses (AC4 risk), and the type would still carry run fields a later edit could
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
- `docs/areas/web-ui.md (+3 words)`: line 320, "the detail pages" → "the My Image detail page".

## Documentation updates

Dev, once the code is green:
- `docs/areas/detail-pages.md`, item 7: *Check history* with `Recorded`, `Update status` (status chip in the tone of
  the update status), `Trigger` (`—` without a stored run) and `Message` (the stored update assessment message) of
  the container's 20 most recent snapshots on its instance, newest first; no scan run status or error, which the Scan
  History page shows.
- `docs/areas/web-ui.md:320`: run error messages show on the My Image detail page, not the runtime container page.
- `docs/ARCHITECTURE.md:459`: the list of shared components no longer calls the scan history table shared by the
  detail pages; it names it as the table of My Image detail (`ImageDetailView`), its only user.
- Swept without change: `scan-engine.md`, `update-detection.md`, `container-actions.md`, `README.md` (none names the section). No changelog
  file exists; the PR carries its release-notes label (`bug`).

## Architecture check

Layering unchanged (view data in `UI/`, query in `ApplicationViewService`); no guarantee of `.squad/project.md` is
touched. The page shows less run data; the messages it shows are the stored assessment messages already shown in its
*Details* panel (`UpdateMessage`).

## Security considerations

- [x] No limits.
- [x] Exceptions reaching a user-visible message: none new; `UpdateAssessmentMessage` is the scan's summary and
  details (which carry registry tag text) or the failure text built through `FailureReason` ([Integration failures](../../docs/areas/integration-failures.md)), already shown in the *Details* panel and rendered Razor-encoded as today.

## Decision records

- none: no decision beyond the obvious fix

## Out of scope / follow-ups

- Real-data check of the image run scoping on the My Image detail page (fact 8a): Product Manager in step 9; a wrong scoping becomes a linked issue.
- #697 (Manual review for two-part tags), the Scan History page, scan runs and their retention.

## Challenge

1. minor (web-ui.md:320, ARCHITECTURE.md:459, fact 8a assume both image pages show runs): accepted — facts 8, 8a and 9,
   AC4, *Areas* and *Documentation updates* now name My Image detail as the only image page with a scan history.
2. minor (trigger values beyond `Manual`/`Scheduled`): accepted — AC3 and its test row name any `ScanTriggerSource`
   enum name, null (`—`) without a run.

### Challenge notes (as received)

Devil's Advocate, plan mode, issue #698 (`/home/user/DockerUpdateGuard/specs/issue-698/plan.md`)

The plan holds up. I checked its root cause, facts 1–7 and 9, and the refutation of the issue's "existing empty text" against the code, and they are correct. The query and mapping are at `ApplicationViewService.cs:1032-1055`. The not-found path works because `LoadLatestRuntimeSnapshotAsync` uses the same filter (`ApplicationViewService.cs:1720-1730`, `1806-1811`). The status texts are at `:227-239` and the tones at `StatusToneFormatter.cs`. `StatusChip` renders `dug-chip` and `ScanStatusIndicator` renders `dug-status`, so the render assertions in the plan can tell the two apart. Choosing a dedicated row type and an inline table is the less invasive option, and it leaves AC4 untouched. Both objections are minor documentation and wording points.

Objections:

1. minor: The rewording of `docs/areas/web-ui.md:320` and the swept-unchanged claim for `docs/ARCHITECTURE.md:459` both assume both image pages show a scan history. Only My Image detail does.
   - Evidence: `src/DockerUpdateGuard/Components/Common/ImageDetailView.razor:153` renders the panel only when `isMyImage && Detail.ScanHistory.Count > 0`. `docs/areas/detail-pages.md:128` says *Scan history* is shown on Observed Image detail "never".
   - Instruction for the Dev:
     - At `web-ui.md:320`, write "the My Image detail page" instead of "the image detail pages".
     - At `docs/ARCHITECTURE.md:459`, which lists "scan history tables … shared by the detail pages and lists": after this change `ScanHistoryTable` has one user, `ImageDetailView` for My Image detail. Make the wording match that instead of leaving the line unchanged.
     - The real-data scoping check of fact 8a (step 9) should look at the My Image detail page. The issue's "observed image detail page keeps showing runs" premise does not hold for the Observed Image page.

2. minor: AC3 and its test name the trigger values as `Manual` and `Scheduled`, but `ScanTriggerSource` also has `NotSet`, `Startup` and `Discovery` (`src/DockerUpdateGuard.Data/Entities/ScanTriggerSource.cs`). The mapping `entity.ScanRun?.TriggerSource.ToString()` passes any of these through.
   - Instruction for the Tester: assert that `TriggerSource` equals the stored run's enum name, and null when there is no run (rendered `—`). Do not treat Manual and Scheduled as the only values that can appear.

## Security review

- Finding 1 (NON-BLOCKING, fix now: source of `UpdateAssessmentMessage`): resolved — the *Security considerations*
  bullet carries Security's wording verbatim. No other choice was left open.

### Security notes (as received)

Security plan review for `/home/user/DockerUpdateGuard/specs/issue-698/plan.md` (Issue #698, mode `plan`). I ran no probes or measurements: the plan claims no security property or test double that depends on measured behaviour.

**Tier and listed areas**
- The `standard` tier is correct. The change remaps one read-only query, `GetRuntimeContainerScanHistoryAsync` at `src/DockerUpdateGuard/UI/ApplicationViewService.cs:1032-1056`, into a new view type and replaces a shared table with an inline table on the runtime container page. No security control (authentication, guard, limit, transport, action authorization) is created, changed or removed.
- *Security areas touched* is complete:
  - **Failure messages and remote text** is listed. This is the area the change touches.
  - **Container actions** is mentioned because `Components/Pages/RuntimeContainerDetail.razor` is in that entry's file list. Step 4 edits only the history panel and copies only the table's look from the actions panel, so action execution is not touched.
  - **Database and migrations** is not touched: the query keeps the same `DockerInstanceId`/`ContainerId` filter, `Take(20)` and `AsNoTracking`, has no new user input in it, and needs no migration.

**What is exposed**
- Exposure goes down. Today a row shows `ScanRun.ErrorMessage`, which is about the whole instance and can name or describe other containers' failures, falling back to `UpdateAssessmentMessage`. After the change only the snapshot's own `UpdateAssessmentMessage` is shown.
- That message already reaches the same row today through the fallback, and the *Details* panel shows it too (`RuntimeContainerDetail.razor:89-91`, `@_detail.UpdateMessage`). So no new text reaches the page.
- Step 4 renders `TriggerSource` and `UpdateMessage` as plain Razor expressions, which are HTML-encoded. The plan adds no `MarkupString`.
- The new `ContainerCheckViewData` has no run-error field, so a later edit cannot quietly route run errors back into this table. That fits the area's aim of limiting what a page carries.
- Bypass enumeration and resource-bound checks do not apply: the plan adds no input guard, and the 20-row bound is unchanged.

**Findings**

1. [NON-BLOCKING] The plan's *Security considerations* describe the source of the message inaccurately. It says `UpdateAssessmentMessage` "is written by the scan from fixed reasons". In fact `RuntimeContainerScanOrchestrator.cs:279-281` builds it from `evaluation.Summary` and `evaluation.Details`, which contain registry tag and version text (`UpdateDetectionService.cs:208`, `:279`). `MarkSnapshotFailed` at `:583` stores the failure message built at `:771`: the container name plus `FailureReason.FromException(...)`. The conclusion still holds, because this is text that has already passed through `FailureReason` and the remote parts are displayed encoded, exactly as the *Details* panel shows them today. Only the wording should be corrected so the record is accurate. Smallest fix, replacing the bullet verbatim:
   `- [x] Exceptions reaching a user-visible message: none new; \`UpdateAssessmentMessage\` is the scan's summary and`
   `  details (which carry registry tag text) or the failure text built through \`FailureReason\` ([Integration failures](../../docs/areas/integration-failures.md)), already shown in the *Details* panel and rendered Razor-encoded as today.`
   Recommendation: fix now

No blocking findings.
