# Plan: Test the runtime container detail when a rescan's reload finds no container

Source: Issue #605
Tier: tests — the change adds one bUnit test to `src/Tests/DockerUpdateGuard.Tests/RuntimeContainerDetailTests.cs` and touches no production code.
Security areas touched: none

## Problem / root cause

No test covers a manual rescan on the Runtime Container detail whose reload answers no detail. The page's
`HandleRescannedAsync` reloads through `LoadAsync` (`RuntimeContainerDetail.razor.cs`), which sets `_detail` to null
through `DetailLoadState.Found` when the view service answers null. The rescan control's `LeadingContent` fragment
reads the page's `_detail` lazily (`RuntimeContainerDetail.razor`, line 118), so it is guarded by `_detail?.`; a
regression that drops the `?.` goes unnoticed today.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The Vulnerabilities entry passes `_detail?.VulnerabilityAssessment` to the embedded `VulnerabilityAssessmentCard` inside the rescan control's `LeadingContent` | `RuntimeContainerDetail.razor` lines 112–120; introduced by 6d0ff4f (#607) | confirmed |
| 2 | `VulnerabilityAssessmentCard` accepts a null assessment and then renders nothing | `VulnerabilityAssessmentCard.razor` line 1 (`@if (Assessment is not null)`), `.razor.cs` line 51 (nullable parameter) | confirmed |
| 3 | A rescan reloads through `HandleRescannedAsync` → `LoadAsync`; a null answer for the current route clears `_detail` and sets `IsNotFound`, so the page shows the not-found panel | `RuntimeContainerDetail.razor.cs` `HandleRescannedAsync`, `LoadAsync`; `.razor` lines 314–320; `DetailLoadStateFoundForEarlierRouteKeepsShownDetail` pins `Found` | confirmed |
| 4 | The rescan control logs a failure of the refresh or of `OnRescanned` as `VulnerabilityRescan` to `ILogger<VulnerabilityRescanControl>` and shows `Vulnerability rescan failed: {reason}` | `VulnerabilityRescanControl.razor.cs` `RescanAsync` catch block | confirmed |
| 5 | Without the `?.`, this path throws a `NullReferenceException` while the control renders its leading content (issue text) | to verify: Tester, step 6 (reading cannot settle the render order of page and control once `_detail` is null) — with the test green, remove the `?` on line 118 in the working tree, run the test, confirm it fails, restore the line (`git diff` on `src/DockerUpdateGuard` empty afterwards); report the failure message | unverified |
| 6 | The existing helpers cover the test: `CreateLoadContext` (with enrichment service and control logger), `RenderLoadPage`, `CreateRescanDetail`, `FindButton`, `DetailPageAssert.AssertLoadedAsync` / `AssertNotFoundAsync`, `TestLogger<T>.Entries`; an unconfigured NSubstitute `RefreshImageVersionAsync` returns a completed task | `RuntimeContainerDetailTests.cs` lines 905–926, 1771–1798, 1854–1867, 2265–2289; `DetailPageAssert` line 40; `RuntimeContainerDetailRescanReloadFailureShowsRescanPrefixAsync` leaves the refresh unconfigured | confirmed |
| 7 | The model test `RuntimeContainerDetailSelectReloadWithoutDetailShowsNotFoundPanel` exists as the issue names it | `RuntimeContainerDetailTests.cs` line 905 | confirmed |

## Acceptance criteria

- AC1: On the Runtime Container detail, a first load that answers a detail with an image version, then a `Rescan`
  click whose reload answers no detail, shows the not-found panel (`This container is not known on this Docker
  instance.` with the link `Back to Runtime Containers` to `/runtime-containers`); neither the page's logger nor the
  rescan control's logger receives an entry, the markup holds no `Vulnerability rescan failed`, and the view service
  was asked for the container twice.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `RuntimeContainerDetailRescanReloadWithoutDetailShowsNotFoundPanelAsync` | `src/Tests/DockerUpdateGuard.Tests/RuntimeContainerDetailTests.cs` |

## Approach

The Tester (step 6, mode `coverage`) adds the test beside the other rescan tests, after
`RuntimeContainerDetailRescanReloadFailureShowsRescanPrefixAsync`, with `[TestMethod]` and `[TestCategory("AC1")]`,
modelled on `RuntimeContainerDetailSelectReloadWithoutDetailShowsNotFoundPanel`:

1. Substitutes for `IApplicationViewService` and `IVulnerabilityEnrichmentService` (refresh left unconfigured), a
   `TestLogger<RuntimeContainerDetail>` and a `TestLogger<VulnerabilityRescanControl>`, passed to `CreateLoadContext`.
2. The first load returns `CreateRescanDetail(Guid.NewGuid(), "Findings detected")`; `AssertLoadedAsync(page,
   "load-api", …)`.
3. The view service is re-configured to return `Task.FromResult<RuntimeContainerDetailViewData?>(null)`; then
   `await FindButton(page, "Rescan").ClickAsync()`.
4. `DetailPageAssert.AssertNotFoundAsync(page, "This container is not known on this Docker instance.", "Back to
   Runtime Containers", "/runtime-containers")`; `Assert.IsEmpty` on both loggers' `Entries`;
   `Assert.DoesNotContain("Vulnerability rescan failed", page.Markup, …)`; `viewService.Received(2)
   .GetRuntimeContainerDetailAsync(_loadInstanceId, LoadContainerId, Arg.Any<CancellationToken>())`.

Then the Tester runs the mutation check of fact 5 and reports its result. If the test still passes with the `?.`
removed, the Tester reports it and the Lead decides (mode `decide`) whether the test stands as a pin of the
not-found outcome; the production file stays unchanged either way.

No user-visible output changes.

Early draft PR: no — a single test, nothing for CI to show early

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard.Tests | `RuntimeContainerDetailTests` | one new test method |

## Signatures (for the Dev's skeleton)

None: no production API changes, and the test needs no new helper.

## Test files

`src/Tests/DockerUpdateGuard.Tests/RuntimeContainerDetailTests.cs`.

Existing test code that calls a changed signature: none.

Files of the change no unit test can cover: none.

## Areas

None (no change in behavior): `docs/areas/detail-pages.md` already states that a rescan reloads the page and the
not-found note of the load state.

## Documentation updates

None. A test-only change; `docs/UNIT_TESTS.md` gains nothing.

## Architecture check

No guarantee of `docs/ARCHITECTURE.md` or `.squad/project.md` is touched: test code only.

## Security considerations

- [x] No limits.
- [x] None: no production code changes.

## Decision records

- none: no decision beyond the obvious test.

## Out of scope / follow-ups

- Any change to `RuntimeContainerDetail.razor` or `VulnerabilityRescanControl`.
