# Plan: Make the concurrent same-image refresh tests deterministic

Source: Issue #619
Tier: tests — the race is in the test setup (two contexts on one shared SQLite connection used from two flows at once); only a test double, two tests and `docs/UNIT_TESTS.md` change.
Security areas touched: none

## Problem / root cause

`SqliteTestDatabase` (`src/Tests/DockerUpdateGuard.Tests/Data/SqliteTestDatabase.cs`, lines 15–27, 38–47, 69–79)
hands every context the same open `SqliteConnection`, which is not thread-safe. In
`...ProviderCallDoesNotWaitForGuardAsync` (test file, line 2967) the first refresh releases the image version's
scan lock in `ScanBatchesAsync` (`VulnerabilityEnrichmentService.cs`, line 653) and then still uses the database:
`SaveCompletedScanRunAsync` (line 584) and `RefreshInventoryMetricsAsync` (line 586). The release wakes the second
refresh on a pool thread, which runs `ApplyAndSaveImageVulnerabilitiesAsync`, its completion save and its metrics
query on the same connection at the same time: the `List<SqliteCommand>` of the connection is changed from two
threads (the issue's `RemoveCommand` trace at line 586).

Related defect, same cause: `VulnerabilityEnrichmentServiceConcurrentRefreshesOfSameImageVersionDoNotDuplicateFindingsAsync`
(line 2788) has the identical sequence (release at 2819, `Task.WhenAll` at 2821).

The service is correct: in production each scope (`ServiceCollectionExtensions.cs`, line 161) has its own context
and connection.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | Trace lines 586 and 779 are `RefreshInventoryMetricsAsync` in `RunRefreshAsync` and the call in `RefreshImageVersionAsync` | `VulnerabilityEnrichmentService.cs` 586, 779 | confirmed |
| 2 | All contexts of one `SqliteTestDatabase` share one connection | `SqliteTestDatabase.cs` 26, 40, 56, 72 | confirmed |
| 3 | The first refresh uses the database after releasing the lock, with no database access between release and its completion save | `VulnerabilityEnrichmentService.cs` 653–665, 563–584 (`liveImageVersionIdsForDeactivation` is null on this path) | confirmed |
| 4 | Two flows touched the connection at once | the issue's trace (`RemoveCommand` index out of range) | confirmed |
| 5 | The other gated tests (2901, 3017) run their two refreshes one after the other; `ImageScanOrchestrator` and `RuntimeContainerScanOrchestrator` release their scan locks after all database work (`ImageScanOrchestrator.cs` 857–862, `RuntimeContainerScanOrchestrator.cs` 605–608, 1651–1690) | read | confirmed |
| 6 | The completion save is the first save of the first context after the held finding save whose tracked `ScanRun` is `Modified` with `CompletedAtUtc` set | `ScanRunCompletion.cs` 20–22; the start save adds the run (`Added`), the finding save leaves it unchanged | confirmed |

## Acceptance criteria

- AC1: In `...ProviderCallDoesNotWaitForGuardAsync` the first refresh's completion save is held until the second
  refresh has completed; the test asserts the hold was reached and the first refresh had not completed while the
  second finished, then releases it. Its existing assertions stay unchanged.
- AC2: The same for `...ConcurrentRefreshesOfSameImageVersionDoNotDuplicateFindingsAsync`, its finding assertions
  unchanged.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | VulnerabilityEnrichmentServiceRefreshImageVersionAsyncProviderCallDoesNotWaitForGuardAsync (adapted, adds `[TestCategory("AC1")]` beside its existing category) | src/Tests/DockerUpdateGuard.Tests/VulnerabilityEnrichmentServiceTests.cs |
| AC2 | VulnerabilityEnrichmentServiceConcurrentRefreshesOfSameImageVersionDoNotDuplicateFindingsAsync (adapted, adds `[TestCategory("AC2")]`) | src/Tests/DockerUpdateGuard.Tests/VulnerabilityEnrichmentServiceTests.cs |

## Approach

`GatedSaveChangesDbContext` gets a second, opt-in gate. After `HoldCompletionSave()` its `SaveChangesAsync` holds
the first save whose tracked `ScanRun` entries include one `Modified` with `CompletedAtUtc` set (fact 6): it
signals `CompletionSaveEntered` and waits for `ReleaseCompletionSave()` before `base.SaveChangesAsync`. Not armed,
the context behaves as today, so the tests at 2901 and 3017 are unchanged. Both gates are taken once
(`Interlocked`, as the existing one).

Each of the two tests, after the existing pre-release assertions: `gatedContext.HoldCompletionSave()` before
`ReleaseSave()`; then await `gatedContext.CompletionSaveEntered` and `secondRefresh` (each with
`WaitAsync(TestContext.CancellationToken)`); assert `firstRefresh.IsCompleted` is false; `ReleaseCompletionSave()`;
await `firstRefresh`; the existing final assertions. The connection is then used by one flow at a time.

Verification beyond the gates (Tester, step 6, report only): both tests run 200 times in a loop with *Test
(project)* filtered to them, all passing.

Early draft PR: no

## Options considered

- One connection per context (shared-cache in-memory database): changes the double behind 133 tests and adds
  unmeasured shared-cache table locking (`SQLITE_LOCKED`). Lost.
- An EF interceptor serializing commands: does not cover a data reader's lifetime. Lost.
- Releasing the scan lock only after completion in the service: a production change for a test defect. Lost.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard.Tests | `Data/GatedSaveChangesDbContext.cs` | opt-in completion-save gate |
| DockerUpdateGuard.Tests | `VulnerabilityEnrichmentServiceTests.cs` | the two tests adapted |

## Signatures (for the Dev's skeleton)

In `GatedSaveChangesDbContext` (region *Properties*, *Methods*), no skeleton on this tier:

- `public Task CompletionSaveEntered => _completionSaveEntered.Task;`
- `public void HoldCompletionSave()`
- `public void ReleaseCompletionSave()`

## Test files

`src/Tests/DockerUpdateGuard.Tests/VulnerabilityEnrichmentServiceTests.cs` and
`src/Tests/DockerUpdateGuard.Tests/Data/GatedSaveChangesDbContext.cs`, both by the Tester.

Existing test code that calls a changed signature: none.

Files of the change no unit test can cover: none.

## Areas

none (no change in behavior)

## Documentation updates

- `docs/UNIT_TESTS.md (Test doubles +40 words)`, Tester: the `GatedSaveChangesDbContext` entry names the opt-in
  completion-save hold (`HoldCompletionSave`, `CompletionSaveEntered`, `ReleaseCompletionSave`); the
  `SqliteTestDatabase` entry says all its contexts share one connection, which two flows may not use at once.

## Architecture check

No guarantee touched; production code is unchanged.

## Security considerations

- [x] no limits
- [x] none

## Decision records

none: no decision beyond the obvious fix

## Out of scope / follow-ups

- `ImageScanOrchestratorTests` line 1607 observes the scan lock with `Task.Delay(100)` on the real clock instead
  of `ScanLockObserver`; unrelated to this race. Proposed issue: "ImageScanOrchestrator concurrent-scan test waits
  on the real clock" — replace the delay at line 1607 by `ScanLockObserver.WaitUntilWaitingAsync`
  (`docs/UNIT_TESTS.md`, timing).
