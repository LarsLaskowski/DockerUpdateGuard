# Plan: Code and test quality points from the flat refresh review

Source: Issue #646
Tier: standard — item 1 changes behavior: after a successful rescan the control stops showing a spurious
`Vulnerability rescan failed: …` (production control flow in `VulnerabilityRescanControl`); items 2–7 are
refactors and test edits without behavior change.
Security areas touched: none

## Problem / root cause

Item 1 is a real defect, not only a test gap. `VulnerabilityRescanControl.RescanAsync`
(`Components/Common/VulnerabilityRescanControl.razor.cs:115-120`) awaits the refresh with `ConfigureAwait(false)` and
then calls `OnRescanned.InvokeAsync()` on whatever thread the refresh completed on. When the receiver is a component
(`RuntimeContainerDetail`, and the list pages through `VulnerabilityListCell`), `ComponentBase.HandleEventAsync` starts
the handler and then calls `StateHasChanged()` synchronously; `RenderHandle.Render` asserts dispatcher access and
throws `InvalidOperationException` off the dispatcher. The catch (`:122-127`) then logs and shows `Vulnerability rescan
failed: …` although the reload already started. With a refresh that completes synchronously (most tests) nothing
switches threads, so the defect stays hidden; in production the refresh does I/O and completes asynchronously.
`ImageDetailView` already avoids it by forwarding through `InvokeAsync(() => OnRescanned.InvokeAsync())`
(`Components/Common/ImageDetailView.razor.cs:51-54`).

Items 2–7: see *Approach*.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The success test asserts reload and re-enabled button, never the absence of an error | `RuntimeContainerDetailTests.cs:1688-1723` | confirmed |
| 2 | `gate.SetResult()` runs the control's continuation inline on the test thread (no `RunContinuationsAsynchronously`, `ConfigureAwait(false)`) | `RuntimeContainerDetailTests.cs:1692,1717`; control `:115-116` | confirmed |
| 3 | `OnRescanned.InvokeAsync()` off the dispatcher throws in `StateHasChanged` and the catch shows the error | to verify: the Tester's extended AC1 test fails on the unfixed head (Tester, step 5); read: control `:119-127`, ASP.NET Core `ComponentBase.HandleEventAsync`, `RenderHandle.Render` → `Dispatcher.AssertAccess` | unverified |
| 4 | Receivers affected: `RuntimeContainerDetail.razor:116`, and `MyImages`, `ObservedImages`, `RuntimeContainers` via `VulnerabilityListCell.razor:4`; `ImageDetailView` already marshals | grep `OnRescanned=` in `Components/` | confirmed |
| 5 | Six `[TestMethod]`s sit in `#region Helper methods` | `RuntimeContainersRenderTests.cs:545-715` (tests at 551, 574, 598, 619, 654, 681) | confirmed |
| 6 | The tag is the whole text of `span.table-secondary`; without a resolved version it renders `@Container.CurrentTag` with no surrounding whitespace | `Components/Common/RuntimeContainerCell.razor:2-5` | confirmed |
| 7 | `"Findings detected"` is a literal in the four files the issue names, and also as chip text in `RuntimeContainerDetail.razor:128` and `ImageDetailView.razor:90` (not named by the issue) | grep in `src/DockerUpdateGuard` | confirmed |
| 8 | Scan status strings are `ScanRunStatus.ToString()`, so `nameof(ScanRunStatus.X)` is the same text | `ApplicationViewService.cs:1050,1115`; `Data/Entities/ScanRunStatus.cs` | confirmed |
| 9 | Literals: `Dashboard.razor:48` (`"Failed"`), `DashboardScanStripFormatter.cs:13,22,96` | file read | confirmed |
| 10 | `DashboardTextFormatter` has `Methods` (public static) before `Static methods` (private static); the other two hold only statics in `Methods` | `DashboardTextFormatter.cs:8,155-174`; `DashboardScanStripFormatter.cs:26-112`; `DashboardVulnerabilityQuery.cs:13-37` | confirmed |
| 11 | `DashboardTests.cs` says "metric-card"/"metric card(s)" at lines 20, 27, 43; the route test lacks `AC7`, its sibling has it | file read | confirmed |
| 12 | `SeverityBar.Segments` builds a new list per access and is read four times per render (`Count`, `Label`, two loops) | `SeverityBar.razor.cs:23-46`, `SeverityBar.razor:1,4,5,11` | confirmed |
| 13 | No area document states anything that changes: `detail-pages.md:52-53` and `web-ui.md:102` already say a rescan reloads and only a failure shows the error | grep `rescan` in `docs/areas/` | confirmed |
| 14 | #605 (the related reload-without-detail test) is closed and its test exists | `log.md`; `RuntimeContainerDetailTests.cs:1806` | confirmed |

## Acceptance criteria

- AC1: After a successful rescan whose refresh completes asynchronously, the Runtime Container detail page shows the
  reloaded assessment, the `Rescan` button is enabled again, the page contains no `Vulnerability rescan failed` text
  and the control logs nothing. The text is decided by the catch of `VulnerabilityRescanControl.RescanAsync`; the
  fix invokes `OnRescanned` through the component's `InvokeAsync`. A reload that fails still shows `Vulnerability
  rescan failed: unexpected error` (existing behavior kept).
- AC2: Test code: the six tests of fact 5 stand in `#region Methods` of `RuntimeContainersRenderTests` (helpers only
  in `Helper methods`); the tag assertion compares the exact text `16` of the single `span.table-secondary`;
  `DashboardTests` speaks of inventory cells, and the route test carries `[TestCategory("AC7")]`.
- AC3: `"Findings detected"` occurs once in `src/DockerUpdateGuard`, as `VulnerabilityViewMapper.FindingsDetectedStatus`;
  every site of fact 7 uses it; behavior unchanged.
- AC4: `Dashboard.razor`, `DashboardScanStripFormatter` and `ScanHistory.razor.cs` (`GetErrorClass`) contain no scan-status string literal; they use
  `nameof(ScanRunStatus.X)`; behavior unchanged.
- AC5: `DashboardTextFormatter`, `DashboardScanStripFormatter` and `DashboardVulnerabilityQuery` hold their members in
  one `#region Static methods` (public before private); no `#region Methods` remains in them.
- AC6: `SeverityBar` computes its segments once per parameter set in `OnParametersSet`; the markup and label are
  unchanged and follow a changed `Summary`.
- AC7: *Format*, the *Analyzer gate* and the *Coverage gate* pass.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `RuntimeContainerDetailRescanRefreshesImageVersionAndReloadsAsync` extended (step 5, must fail on the unfixed head): passes a `TestLogger<VulnerabilityRescanControl>` to `CreateLoadContext`, then `Assert.DoesNotContain("Vulnerability rescan failed", page.Markup, …)` and `Assert.IsEmpty(controlLogger.Entries, …)`, category `AC1` added beside `AC4`; kept unchanged and green: `RuntimeContainerDetailRescanReloadFailureShowsRescanPrefixAsync`, `RuntimeContainerDetailRescanReloadWithoutDetailShowsNotFoundPanelAsync`, `RuntimeContainerDetailFailedRescanShowsFixedReasonAndLogsAsync` | `src/Tests/DockerUpdateGuard.Tests/RuntimeContainerDetailTests.cs` |
| AC2 | check: Reviewer reads the region layout, the exact assertion and the wording; tests green | `RuntimeContainersRenderTests.cs`, `DashboardTests.cs` |
| AC3 | check: `grep -rn "Findings detected" src/DockerUpdateGuard` yields only the constant; existing `StatusToneFormatterTests`, `VulnerabilityCellFormatterTests`, `VulnerabilityAssessmentCard` and `VulnerabilityViewMapper` tests green | existing |
| AC4 | check: grep of `"Failed"`, `"Partial"`, `"Succeeded"`, `"Running"`, `"Pending"` in these three files yields none; existing `DashboardScanStripFormatterTests` and `DashboardRenderTests` green | existing |
| AC5 | check: Reviewer reads the regions; *Analyzer gate* | — |
| AC6 | `SeverityBarChangedSummaryRendersNewSegmentsAndLabel` (renders a summary, then `component.Render(parameters => parameters.Add(bar => bar.Summary, other))`, asserts the new segment weights, legend and `aria-label`; deferred to step 6: it passes on the current code); existing `SeverityBarTests` green | `src/Tests/DockerUpdateGuard.Tests/SeverityBarTests.cs` |
| AC7 | CI: step 7 `gate-stamp.py` (*Format check*, *Analyzer gate*, *Coverage gate*) | — |

## Approach

1. **Rescan control (Dev).** In `RescanAsync` replace `await OnRescanned.InvokeAsync().ConfigureAwait(false);` by
   `await InvokeAsync(() => OnRescanned.InvokeAsync()).ConfigureAwait(false);` inside the existing `try`, so a
   failing reload still reaches the catch (the dispatcher's `InvokeAsync(Func<Task>)` propagates the handler's
   exception). `ImageDetailView`'s own forwarding stays (harmless double marshaling; *Out of scope*).
2. **Test regions and assertion (Tester).** Move the six tests, unchanged, to the end of `#region Methods`. Replace
   `Assert.Contains("16", cell.TextContent, …)` by an exact comparison of the one `span.table-secondary` element's
   `TextContent` with `"16"` (assert there is exactly one such span first).
3. **`DashboardTests` (Tester).** "metric-card navigation" → "inventory-cell navigation", "metric cards" →
   "inventory cells", "metric card '…'" → "inventory cell '…'"; add `[TestCategory("AC7")]` to
   `DashboardGetMetricNavigationTargetKnownMetricReturnsExpectedRoute`. Method names stay (they name the production
   method `GetMetricNavigationTarget`, which is not renamed).
4. **Shared status text (Dev).** Add a `#region Constants` with `FindingsDetectedStatus` to `VulnerabilityViewMapper`
   and use it in its `FormatVulnerabilityAssessmentStatus` arm, `VulnerabilityCellFormatter.IsStatusShownBesideSeverity`,
   `StatusToneFormatter` (its private `FindingsDetected` constant is removed) and `VulnerabilityAssessmentCard` (its
   private `FindingsDetectedStatus` is removed), and as `Text="@VulnerabilityViewMapper.FindingsDetectedStatus"` in
   `RuntimeContainerDetail.razor:128` and `ImageDetailView.razor:90`. The mapper produces the text, so it owns it.
5. **Scan statuses (Dev).** `DashboardScanStripFormatter`: `using DockerUpdateGuard.Data.Entities;`,
   `PendingStatus = nameof(ScanRunStatus.Pending)`, `_statusOrder` and `FindLatestProblemScan` with
   `nameof(ScanRunStatus.…)`. `Dashboard.razor`: `@using DockerUpdateGuard.Data.Entities` under `@page` (as
   `RuntimeContainerDetail.razor:3`) and `nameof(ScanRunStatus.Failed)` at line 48.
6. **Regions (Dev).** Rename `#region Methods` to `#region Static methods` in the three files; in
   `DashboardTextFormatter` merge the private `CreateSegment` into that region after the public methods, so one
   `Static methods` region remains.
7. **SeverityBar (Dev).** New field `_segments` (initialized `[]`); `OnParametersSet` sets it from a private static
   `CreateSegments(VulnerabilitySeveritySummaryViewData? summary)` holding today's getter body; the `Segments`
   property is removed and the markup reads `_segments`; `Label` reads `_segments`. Regions: `Fields`, `Properties`,
   `Static methods`, `ComponentBase` (as `ResourceHistoryChart.razor.cs:137`).

No new user-visible output.

Early draft PR: no — no criterion needs CI before step 9

## Options considered

- Item 1, chosen: marshal in the control. Lost: (a) wrap at each receiver as `ImageDetailView` does — four receivers
  plus `VulnerabilityListCell`, and any new one repeats the trap; (b) drop `ConfigureAwait(false)` in `RescanAsync` —
  the code relies on `InvokeAsync` for every state change and the project rule asks for `ConfigureAwait(false)`
  (`AGENTS.md`), CA2007 reports a bare await.
- Item 4, the constant's home: a new constants type lost to `VulnerabilityViewMapper`, the type that produces the text.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `VulnerabilityRescanControl.razor.cs` | callback through `InvokeAsync` |
| DockerUpdateGuard | `VulnerabilityViewMapper.cs`, `VulnerabilityCellFormatter.cs`, `StatusToneFormatter.cs`, `VulnerabilityAssessmentCard.razor.cs`, `RuntimeContainerDetail.razor`, `ImageDetailView.razor` | shared constant |
| DockerUpdateGuard | `Dashboard.razor`, `DashboardScanStripFormatter.cs` | `nameof(ScanRunStatus.X)` |
| DockerUpdateGuard | `DashboardTextFormatter.cs`, `DashboardScanStripFormatter.cs`, `DashboardVulnerabilityQuery.cs` | regions |
| DockerUpdateGuard | `SeverityBar.razor.cs`, `SeverityBar.razor` | segments once per parameter set |
| DockerUpdateGuard.Tests | `RuntimeContainerDetailTests.cs`, `RuntimeContainersRenderTests.cs`, `DashboardTests.cs`, `SeverityBarTests.cs` | items 1, 2, 3, 5, 7 |

## Signatures (for the Dev's skeleton)

- `internal const string FindingsDetectedStatus = "Findings detected";` in `VulnerabilityViewMapper` (`#region Constants`).
- Deleted: the private constants `StatusToneFormatter.FindingsDetected` and `VulnerabilityAssessmentCard.FindingsDetectedStatus`.

The `SeverityBar` override and helpers are private or protected overrides (*Approach* 7). Names follow the analyzer
rules (PascalCase constant, no underscores).

## Test files

`RuntimeContainerDetailTests.cs`, `RuntimeContainersRenderTests.cs`, `DashboardTests.cs`, `SeverityBarTests.cs` under
`src/Tests/DockerUpdateGuard.Tests/`, all owned by the Tester.

Existing test code that calls a changed signature: none (only private members change; tests keep the literal
`"Findings detected"` because they check user-visible text).

Files no unit test can cover: none.

## Areas

none (no change in behavior; the documented rescan behavior, fact 13, is what the fix restores).

## Documentation updates

none: no area document, `README.md` or `docs/ARCHITECTURE.md` statement changes; no changelog file in the repository.

## Architecture check

UI layer only. The `.ConfigureAwait(false)` rule (`.squad/project.md`) stays; component state still changes only
through `InvokeAsync`. No guarantee touched.

## Security considerations

- [x] No limits.
- [x] Exceptions reaching the user: unchanged — the catch still renders `FailureReason.FromException`; the fix removes
  the spurious `InvalidOperationException` that reached it.

## Decision records

- none: no decision beyond the obvious fix.

## Out of scope / follow-ups

Proposed linked issues for the orchestrator:

- *[Code] Static-only classes keep their members in `#region Methods`* — about 28 more static classes (e.g.
  `VulnerabilityViewMapper`, `VulnerabilityCellFormatter`, `ImageReferenceFormatter`, `FailureReason`,
  `ServiceCollectionExtensions`) use `Methods` for static members, against `csharp.instructions.md` (*Regions*).
- *[UI] `ImageDetailView` forwards `OnRescanned` through its own `InvokeAsync`* — redundant once the control
  marshals (this PR); remove `RescannedCallback`/`ForwardRescannedAsync` and bind `OnRescanned` directly.
- `StatusToneFormatter._statusTones` keys mix scan-status names with other status texts; not named by the issue,
  left as is.

## Challenge notes

Devil's Advocate, plan mode, issue #646 (`/home/user/DockerUpdateGuard/specs/issue-646/plan.md`)

The plan holds up. I found one minor objection and no major ones.

**Fact 3 (the plan marked it unverified) is confirmed.** I tested it in a throwaway copy of the repository at `/tmp/claude-0/s/364051166396/scratchpad/repo` and left the working tree untouched.
- **Before the fix:** I added `Assert.DoesNotContain("Vulnerability rescan failed", page.Markup, …)` to `RuntimeContainerDetailRescanRefreshesImageVersionAndReloadsAsync`, and the test fails on the current head. The markup shows `<span class="table-secondary">Vulnerability rescan failed: unexpected error</span>` right next to the reloaded "No findings" chip.
- **Why the old test still passed:** the page's `LeadingContent` fragment reads `_detail` again when the control's `finally` re-renders it, so the reload shows up even though the call failed.
- **After the fix:** I applied the change from *Approach* step 1 (`await InvokeAsync(() => OnRescanned.InvokeAsync()).ConfigureAwait(false);` in `src/DockerUpdateGuard/Components/Common/VulnerabilityRescanControl.razor.cs:119`). All 35 tests matching `Rescan` pass, including the extended test, `RuntimeContainerDetailRescanReloadFailureShowsRescanPrefixAsync` and `RuntimeContainerDetailRescanReloadWithoutDetailShowsNotFoundPanelAsync`.
- **What this settles:** the reload failure still reaches the catch through the dispatcher's `InvokeAsync`, and the AC1 test will fail before the fix as step 5 requires.

The other facts I spot-checked hold:
- **Fact 6:** `RuntimeContainerCell.razor:2-5` renders a single `span.table-secondary` holding `@Container.CurrentTag`. The fixture has no own-image link, so exactly one such span is in the cell.
- **Fact 7:** "Findings detected" appears at the six sites listed.
- **Facts 10 and 11:** the region layout and the `DashboardTests` wording and missing category are as the plan describes.

**Objection 1, minor (scope too narrow on item 4).** `src/DockerUpdateGuard/Components/Pages/ScanHistory.razor.cs:119` (`GetErrorClass`) compares the scan-run status with the literal `"Failed"`. The value is `ScanHistoryItemData.Status`, which `ScanHistory.razor:83` passes as `context.Status`. That is the same kind of scan-status literal item 4 is about, and the plan does not list it.
Instruction for the Dev: in step 5, also replace that literal with `nameof(ScanRunStatus.Failed)` (add `using DockerUpdateGuard.Data.Entities;`), and extend the AC4 grep check to `ScanHistory.razor.cs`. Behavior does not change.
It is minor because it is the same one-token refactor and needs no plan change. `StatusToneFormatter`'s keys are already listed as out of scope.
