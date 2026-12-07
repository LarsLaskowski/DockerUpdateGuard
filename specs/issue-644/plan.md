# Plan: Small visual defects: not-found spacing, nested empty state, idle chart

Source: Issue #644
Tier: standard — the all-zero sparkline is a behavior change in `SparklinePathBuilder` and two pages change their markup; no security control is involved.
Security areas touched: none

## Problem / root cause

1. **Not-found gap.** `MessagePanel.razor:5` renders `@ChildContent` directly after `<p class="dug-message-panel__text">`,
   and `app.css:2079-2082` sets `margin: 0` on that text; no rule spaces the content, so *Back to dashboard*
   (`NotFound.razor:6`) touches the paragraph.
2. **Nested empty state.** `ObservedImages.razor:81-87` puts `<MudPaper Class="empty-state-panel">` (bordered box,
   `app.css:331-337`) inside the non-flush `SectionPanel` *Manual images*, whose body has 20 px padding
   (`app.css:783-789`): a box inside a box.
3. **Idle chart.** `SparklinePathBuilder.GetY` (`UI/SparklinePathBuilder.cs:102-115`) returns `frame.Height / 2` whenever
   the frame's range is ≤ 0. Every caller builds its frame with `SparklineFrame.ForValues` (min..max of the drawn
   values), so an all-zero series has range 0 and is drawn at mid-height; `BuildAreaPath` then fills to the bottom.
4. **Card indirection.** `VulnerabilityAssessmentCard.razor:3-42` declares a local `RenderFragment content` and renders
   it once inside `<div class="dug-assessment-embedded">`.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | `.dug-message-panel__text { margin: 0 }` and no rule spaces the child content | `app.css:2068-2082` (the issue's "around 1947-1950" is stale; content matches); `grep dug-message-panel` finds three rules only | confirmed |
| 2 | *Back to dashboard* is the panel's child content | `NotFound.razor:5-7`, `MessagePanel.razor:1-7`; `Error.razor:5` uses the panel without content | confirmed |
| 3 | `AppStylesheetMessagePanelIsCenteredNarrowAndBelowHeader` pins `margin: 0` on the text, nothing about the gap | `AppStylesheetSharedComponentsTests.cs:795-819` | confirmed |
| 4 | Observed Images shows the empty state as `.empty-state-panel` inside a non-flush `SectionPanel` | `ObservedImages.razor:81-87`; `SectionPanel.razor` body `div.dug-panel__body`; `app.css:783-789` | confirmed |
| 5 | "The other four list pages show the bare empty state" | My Images, Base Images, Docker Instances, Scan History (also Runtime Containers, Vulnerabilities) render `.empty-state-panel` with no `SectionPanel` around it (`MyImages.razor:20-25`, `SharedBaseImages.razor:22`, `DockerInstances.razor:22`, `ScanHistory.razor:56`) — one frame each, not a frameless text | confirmed |
| 6 | The area documents keep Observed Images' empty text and alert inside the *Manual images* panel | `docs/areas/list-pages.md:44-47`, `docs/areas/web-ui.md:20-23` | confirmed |
| 7 | All-equal series are drawn at mid-height, the area filled to the bottom | `SparklinePathBuilder.cs:86-94, 102-115` | confirmed |
| 8 | Every sparkline frame spans the drawn values, so all-zero means range 0 | `ResourceHistoryChart.razor.cs:103, 126`; `RuntimeContainers.razor.cs:173` | confirmed |
| 9 | Values are never negative (CPU %, bytes, bytes/s) | `ResourceUsagePointViewData` sources in `ResourceHistoryChart.razor.cs:101-131`, `RuntimeContainers.razor.cs:121-161` | confirmed |
| 10 | `docs/areas/detail-pages.md` documents the mid-height line | `detail-pages.md:164-165` (issue said "around 160") | confirmed |
| 11 | Decision 0083 states the mid-height rule and is unreleased | its *Decision*; `git merge-base --is-ancestor 6d0ff4f8 <tag>` false for every tag of `git ls-remote --tags origin` | confirmed |
| 12 | The card's `content` fragment is rendered exactly once | `VulnerabilityAssessmentCard.razor:3, 40-42` | confirmed |
| 13 | `SparklinePathBuilderEqualValuesDrawMidHeightLine` asserts mid-height for `DataRow(0d)` | `SparklinePathBuilderTests.cs:59-72` | confirmed |
| 14 | `ObservedImagesRenderEmptyListShowsEmptyStateWithoutTable` reads the text from `.empty-state-panel` | `ObservedImagesRenderTests.cs:92`; the loading test asserts its absence at `:227` | confirmed |
| 15 | `ResourceHistoryChartEqualValuesDrawFlatLineAtMidHeight` uses non-zero values only (5 %, 1 MB, 1 KB/s) | `ResourceHistoryChartTests.cs:186-222` | confirmed |

## Acceptance criteria

- AC1: The message panel renders its child content inside `<div class="dug-message-panel__actions">` after the text,
  and renders no such element without child content; the stylesheet gives `.dug-message-panel__actions` a
  `margin-top` of `16px`, and the text keeps `margin: 0`.
- AC2: Observed Images with an empty list shows `No manual observed images are registered yet.` directly in the body of
  the *Manual images* panel: no `.empty-state-panel` (nor any `MudPaper`) inside that panel; no table, no meta; the form
  stays. The failed-load alert inside the panel is unchanged.
- AC3: A series whose values are all zero (one sample or more) draws every point of its line on the bottom line
  `y = Height − Padding` (where a series with a range draws its smallest value), and its area path starts with that line
  and closes along the bottom edge as today. A series of equal non-zero values and a single non-zero sample stay at
  mid-height (`Height / 2`). This holds for the detail charts (both network lines of an all-zero network history) and
  the list sparklines, which share the builder.
- AC4: `VulnerabilityAssessmentCard.razor` has no local `RenderFragment`; the content stands directly in
  `div.dug-assessment-embedded`, and the rendered markup is unchanged.
- AC5: `docs/areas/detail-pages.md` states both rules of AC3; decision 0083 states the same (done in this plan).

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `AppStylesheetMessagePanelActionsStand16PxBelowText` (new); `MessagePanelRendersContentInActionsAfterText` (new); `MessagePanelWithoutContentRendersTitleAndTextOnly` (existing, gets the assertion of no `.dug-message-panel__actions`; cannot fail yet: deferred to step 6) | `AppStylesheetSharedComponentsTests.cs`; `MessagePanelTests.cs` |
| AC2 | `ObservedImagesRenderEmptyListShowsEmptyStateWithoutTable` (existing, adapted in step 5: text from the panel's `.dug-panel__body`, no `.empty-state-panel`/`.mud-paper` in the panel, category `AC2` added) | `ObservedImagesRenderTests.cs` |
| AC3 | `SparklinePathBuilderZeroValuesDrawBottomLine` (new, `DataRow(1)`, `DataRow(3)` samples on `ForValues(100, 26, 2, …)`: every line point `y = 24`; the area path starts with the line and ends `… L 98,26 L 2,26 Z` / `… L 100,26 L 0,26 Z`); `ResourceHistoryChartZeroValuesDrawLinesOnBottomLine` (new, `DataRow(Cpu)`, `DataRow(Network)`, 3 zero samples: every line ordinate `70` of the 72 px chart); mid-height for non-zero: `SparklinePathBuilderEqualValuesDrawMidHeightLine` (`DataRow(0d)` removed in step 5, `7d` stays), `SparklinePathBuilderSingleValueDrawsMidHeightLine`, `ResourceHistoryChartEqualValuesDrawFlatLineAtMidHeight` (unchanged) | `SparklinePathBuilderTests.cs`; `ResourceHistoryChartTests.cs` |
| AC4 | check: `VulnerabilityAssessmentCardTests` pass unchanged (Tester, step 6) and the Reviewer confirms no `RenderFragment` local in the diff (step 8) | `VulnerabilityAssessmentCardTests.cs` |
| AC5 | check: Reviewer reads `detail-pages.md` and decision 0083 against the code as built (step 8) | — |

## Approach

1. **Message panel.** In `MessagePanel.razor`, replace `@ChildContent` by
   `@if (ChildContent is not null) { <div class="dug-message-panel__actions">@ChildContent</div> }`. In `app.css`, right
   after `.dug-message-panel__text`, add `.dug-message-panel__actions { margin-top: 16px; }` (a block after a
   zero-margin paragraph: the gap is exactly 16 px). Layout: the actions block is the last child of the panel body;
   the error page, without content, renders nothing new.
2. **Observed Images empty state.** In `ObservedImages.razor:84-86` replace the `MudPaper` by the bare
   `<MudText>No manual observed images are registered yet.</MudText>` inside the same non-flush `SectionPanel` (no
   meta). Layout: the text is the panel body's only child, 20 px in from the border by the body's padding, in the
   default body typography as before. The load-error branch is untouched.
3. **Sparkline.** In `GetY`, when `range <= 0d`: return `frame.Height - frame.Padding` if `frame.Maximum <= 0d`,
   else `frame.Height / 2d` (two `if` statements, no `==` on doubles: S1244). The XML summary says "at mid-height
   when the frame has no range, on the bottom line when that range is zero". `BuildAreaPath` stays.
4. **Card.** Delete the `RenderFragment content = @<text>…</text>;` wrapper and move its markup unchanged into
   `<div class="dug-assessment-embedded">`.

Order for the Dev: 3, 1, 2, 4, then *Format*, *Build*, *Test*, and the *Image build check* (the change touches `.razor`
files and the static web asset `app.css`; `.squad/stack.md`, *Image build check*; owner Dev, before step 7).

Early draft PR: no

## Options considered

- Gap (1): **actions wrapper with `margin-top`** (chosen: exact 16 px, nothing on the error page) vs.
  `.dug-message-panel__text { margin: 0 0 16px }` (adds 16 px of empty space under the error page's text and breaks the
  pinned `margin: 0`) vs. `.dug-message-panel__text + * { margin-top: 16px }` (lands on MudBlazor's inline-flex
  anchor, whose margin adds to a line box: the gap is not exactly 16 px, and it depends on the child's display).
- Empty state (2): **plain text inside the kept panel** (chosen: matches `list-pages.md` and `web-ui.md`, which keep text
  and alert inside *Manual images*, and keeps the panel title under the form) vs. dropping the `SectionPanel` for a bare
  `.empty-state-panel` as on My Images (loses the title that separates the list from the form, and the alert would be
  the only thing left inside a panel) vs. a CSS rule removing the frame of every `.empty-state-panel` inside
  `.dug-panel__body` (also restyles the detail pages' empty notes, which the issue does not cover: see *Out of scope*).
- Idle chart (3): **zeros on the bottom line, other constant series at mid-height** (chosen, the issue's expected
  behavior) vs. every constant series at the bottom (a constant load would read as none) vs. a range starting at zero
  for every frame (flattens series that vary far above zero; gives up the own scales decision 0083 keeps). Recorded
  in decision 0083.
- Card (4): one option: inlining is the only change that removes the indirection.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Components/Common/MessagePanel.razor` | actions wrapper |
| DockerUpdateGuard | `wwwroot/app.css` | `.dug-message-panel__actions` rule |
| DockerUpdateGuard | `Components/Pages/ObservedImages.razor` | empty text without `MudPaper` |
| DockerUpdateGuard | `UI/SparklinePathBuilder.cs` | `GetY` zero case, its summary |
| DockerUpdateGuard | `Components/Common/VulnerabilityAssessmentCard.razor` | fragment inlined |

## Signatures (for the Dev's skeleton)

None: no new or changed API member; `GetY` is private, and `MessagePanel`'s parameters stay. No skeleton.

## Test files

`src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs`, `MessagePanelTests.cs`,
`ObservedImagesRenderTests.cs`, `SparklinePathBuilderTests.cs`, `ResourceHistoryChartTests.cs` (same folder).

Existing test code affected (no signature changes): `SparklinePathBuilderEqualValuesDrawMidHeightLine` loses
`DataRow(0d)`, and `ObservedImagesRenderEmptyListShowsEmptyStateWithoutTable` is adapted (both Tester, step 5);
`ObservedImagesRenderLoadingShowsSkeletonWithPanelTitle` (`:227`) asserts the absence of the empty text instead of
`.empty-state-panel`, which no longer exists there (Tester, step 6). `NotFoundTests` and the other `MessagePanelTests`
query descendants and stay unchanged.

Files no unit test can cover: none.

## Areas

- `docs/areas/detail-pages.md` (2327 words, +30): *Resource history charts* — a series of zeros draws its line on the
  bottom line, where a series with a range draws its smallest value; one sample or equal non-zero samples stay at
  mid-height; still "the same holds for the sparklines of the Runtime Containers list". *Error and not-found pages*:
  `Back to dashboard` stands 16 px below the text (+5).
- `docs/areas/list-pages.md` (2392 words, +6): *Observed Images* — the empty text stands in the panel without a frame
  of its own.

## Documentation updates

- `docs/areas/detail-pages.md`, `docs/areas/list-pages.md`: as *Areas* (Dev, after the code is green).
- `docs/decisions/0083-…`: done by the Lead in this plan (Source, context, options 4-6, decision, consequence).
- Sweep: `ARCHITECTURE.md:457-461` and `web-ui.md:353` name 0083 and the shared builder only — unchanged;
  `web-ui.md:20-23` (alert inside *Manual images*) stays true; `list-pages.md:19-20` ("empty-state text in a panel")
  stays true. No README, configuration or changelog entry (the repository has no changelog; the release-notes label is
  the orchestrator's).

## Architecture check

No guarantee of `.squad/project.md` or `docs/ARCHITECTURE.md` is touched: UI rendering only, no I/O, no layering
change; the shared path builder of decision 0083 stays the one place the rule lives.

## Security considerations

- [x] No limits.
- [x] None: no exception reaches a user-visible message.

## Decision records

- `docs/decisions/0083-resource-histories-are-drawn-as-svg-sparklines-from-one-shared-path-builder.md` — unreleased,
  edited in place by the Lead (status stays `Accepted`): a series of zeros lies on the bottom line.

## Out of scope / follow-ups

- Related defect, same box-in-box: the detail pages put `.empty-state-panel` inside `SectionPanel`s
  (`DockerInstanceDetail.razor:21` *Containers*, `RuntimeContainerDetail.razor:182` action history and `:238` tag
  candidates, `ImageDetailView.razor:105` *Running containers*, `ResourceUsageCells.razor:21` inside the usage panels).
  Proposed issue: "[UI] Detail pages nest bordered empty notes inside their panels" — body: list those sites, expected
  one frame per panel as on Observed Images after #644, with a decision whether a shared rule or each site changes.

## Challenge notes

I found no major objections and one minor one. The plan's factual claims match the code.

**What I checked:**
- **Sparkline (item 3).** In `/home/user/DockerUpdateGuard/src/DockerUpdateGuard/UI/SparklinePathBuilder.cs:102-115`, `GetY` returns `Height / 2` whenever the range is ≤ 0, and `BuildAreaPath` closes along `frame.Height`.
  - All three callers build their frame with `SparklineFrame.ForValues`, so a series of all zeros has range 0. The callers are `ResourceHistoryChart.razor.cs:103` and `:126`, and `RuntimeContainers.razor.cs:173`.
  - The network chart shares one frame for both lines, so it reaches the zero case only when both lines are zero. That matches AC3.
  - The expected test values are right. The detail chart is 100×72 with padding 2 (`ResourceHistoryChart.razor.cs:17-27`), so its bottom line is at 70. The list sparkline is 100×26 with padding 2 (`RuntimeContainers.razor.cs:25-35`), so its line is at 24 and its area ends `L 98,26 L 2,26 Z`, or `L 100,26 L 0,26 Z` for a single sample.
  - The `Maximum <= 0` condition is correct because values are never negative.
- **Message panel (item 1).** `MessagePanel.razor` renders `@ChildContent` bare after the text, and `app.css:2081-2082` sets `margin: 0` on the text.
  - Wrapping the content in a block only when content is given leaves `Error.razor` unchanged.
  - `NotFoundTests` and `ErrorTests` query descendants only. `MessagePanelTests.cs:43-44` compares markup order, which the wrapper keeps.
- **Observed Images (item 2).** `ObservedImages.razor:81-87` matches the plan. Removing the frame here only, and leaving the detail pages' nested empty notes to a follow-up issue, is an acceptable scope for this issue.
- **Card (item 4).** `VulnerabilityAssessmentCard.razor:3-42` has one local `content` fragment, rendered once.
- **Docs.** The only doc text stating the mid-height rule is `docs/areas/detail-pages.md:164`, and the plan updates it. Decision 0083 already carries the Lead's edit (lines 28-46).

**Objection 1 (minor) — the reused Observed Images test keeps a stale criterion id.**
`ObservedImagesRenderEmptyListShowsEmptyStateWithoutTable` already carries `[TestCategory("AC1")]` from an earlier plan (`/home/user/DockerUpdateGuard/src/Tests/DockerUpdateGuard.Tests/ObservedImagesRenderTests.cs:82`). Under the convention in `docs/UNIT_TESTS.md:140-145`, `plan-check.py --matrix` would list it under this plan's AC1, the message panel.
- Instruction for the Tester: in step 5, replace that `AC1` category with `AC2` instead of adding `AC2` next to it.
