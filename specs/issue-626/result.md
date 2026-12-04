Issue #626 is tier `patch`. I wrote no `plan.md`. The text below is the result for `result.md`. The change is +2/-1 lines in one test file, well under `PATCH_MAX_LINES` (30), and touches no production code.

**Tier:** `patch`. One `Task.Delay` in a test is replaced by the existing `ScanLockObserver` helper. This changes no production logic, adds no dependency, permission or schema, and touches no security area, CI or build file. Security areas touched: none.

**Grouping:** one issue, no Triage groups to confirm.

**Verified facts** (all checked by reading the code):
- F1: `src/Tests/DockerUpdateGuard.Tests/ImageScanOrchestratorTests.cs:1607` (base), in `ImageScanOrchestratorScanAsyncConcurrentRunsForSameObservedImageAreSerializedAsync`, runs `await Task.Delay(100, TestContext.CancellationToken).ConfigureAwait(false);` before `Assert.AreEqual(1, Volatile.Read(ref resolveCallCount), ...)`. It is the only `Task.Delay` in the file. Status: confirmed.
- F2: `ImageScanOrchestrator.ScanAsync` (`src/DockerUpdateGuard/Images/ImageScanOrchestrator.cs:849`) takes `ObservedImageScanLocks.WaitAsync(observedImageId, ...)`. The key is the observed image id, which the test already holds as `observedImageId`. `ObservedImageScanLocks` is `internal static KeyedScanLock`, and the test project already uses it in the same file. Status: confirmed.
- F3: `KeyedScanLock.WaitAsync` raises the key's reference count before it awaits the semaphore. While the first scan is held inside `ResolveAsync` (`releaseFirstResolve`), a count of 2 therefore means the second scan is queued behind the holder. `ScanLockObserver.WaitUntilWaitingAsync(KeyedScanLock, Guid, Task, CancellationToken)` (`src/Tests/DockerUpdateGuard.Tests/Helper/ScanLockObserver.cs`) waits for exactly that condition or for the run to complete. It never waits on the clock. Status: confirmed.
- F4: The helper's namespace is `DockerUpdateGuard.Tests.Helper`. The test file did not import it. Status: confirmed.
- F5: The test assembly has `[assembly: DoNotParallelize]`, and every test keys the static registry with its own new Guid. Status: confirmed.
- F6: The same pattern is already used in `RuntimeContainerScanOrchestratorTests.cs` and `VulnerabilityEnrichmentServiceTests.cs`. Status: confirmed.
- F7: In the base, the test method is exactly 120 lines, which is RH2008's limit. An edit that adds a line to the method fails the *Analyzer gate*. Status: confirmed by the gate run on 13510a5.

**Exact edits** (Orchestrator, all in `src/Tests/DockerUpdateGuard.Tests/ImageScanOrchestratorTests.cs`):
1. Add `using DockerUpdateGuard.Tests.Helper;` directly after `using DockerUpdateGuard.Tests.Data;`, in the own-project using group.
2. Replace the `Task.Delay` line, on one line so the method stays at 120 lines, with:
```
await ScanLockObserver.WaitUntilWaitingAsync(ImageScanOrchestrator.ObservedImageScanLocks, observedImageId, secondScanTask, TestContext.CancellationToken).ConfigureAwait(false);
```
 The existing `Assert.AreEqual(1, Volatile.Read(ref resolveCallCount), ...)` that follows stays unchanged. No new assert is added.

**Acceptance criteria:**
- AC1: `ImageScanOrchestratorTests.cs` contains no `Task.Delay` and no `Thread.Sleep`. Check: `grep -nE "Task\.Delay|Thread\.Sleep" src/Tests/DockerUpdateGuard.Tests/ImageScanOrchestratorTests.cs` returns nothing. Reviewer.
- AC2: `ImageScanOrchestratorScanAsyncConcurrentRunsForSameObservedImageAreSerializedAsync` uses `ScanLockObserver.WaitUntilWaitingAsync` to wait until the second scan is queued on `ImageScanOrchestrator.ObservedImageScanLocks` for `observedImageId`. It then asserts, as before, that `resolveCallCount` is still 1, and it passes. Covered by: that test itself, under *Test (project)* for `DockerUpdateGuard.Tests`.
- AC3: the test method keeps its base length of 120 lines (no RH2008 finding in the *Analyzer gate*), and the diff outside `specs/` stays within `PATCH_MAX_LINES` (`scope-check.py --tier patch` passes). Check: *Analyzer gate* and `scope-check.py --tier patch` in the gate stamp. Orchestrator.

**Amendments:**

| Criterion | Change | Reason | Decided |
| --------- | ------ | ------ | ------- |
| AC2 | Dropped the added `Assert.IsFalse(secondScanTask.IsCompleted, ...)`. The criterion now asserts only the unchanged `resolveCallCount == 1` after the observer wait. | The extra assert pushed the method past RH2008's 120 lines. The helper extraction that fixed this pushed the diff past `PATCH_MAX_LINES`. The `resolveCallCount` assert after a deterministic wait already shows that the second scan is serialized. | Lead, mode `decide`, 2026-12-04 07:16 |
| AC3 | Added (07:16), then amended (07:17): the method keeps its base length of 120 lines, by putting the observer call on one line, and the diff outside `specs/` stays within `PATCH_MAX_LINES`. | The two-line call layout still failed RH2008 on 13510a5. A single line gives a +2/-1 diff and passes both gates. | Lead, mode `decide`, 2026-12-04 07:16 and 07:17 |

**Tests / checks per edit:**
- Edit 1: Build in the gates.
- Edit 2: the test named in AC2, the AC1 grep, and the AC3 gates.

**Gates:** the *test code only* row of *Gates of a patch*: *Format check*, *Analyzer gate*, *Test (project)* for `src/Tests/DockerUpdateGuard.Tests`, and `scope-check.py --tier patch`.

**Documentation updates:** none. `docs/UNIT_TESTS.md` already lists `ScanLockObserver` and the timing rule. A test-only change needs no changelog entry.

**Decision records:** none; this does not meet the threshold.

**Options considered:**
- Chosen: the existing `ScanLockObserver` helper. The issue names it, and the sibling tests use it for the same purpose.
- Rejected: a `TaskCompletionSource` hook in production code. It would change product code for a test.
- Rejected: an added `Assert.IsFalse` with a `SeedSingleObservedImageAsync` helper extracted to satisfy RH2008. It took the diff past the patch limit (`PATCH_MAX_LINES`), and the assert adds nothing that the `resolveCallCount` assert does not already show.

**Related observation (not in scope, no issue proposed):** the test's final `Task.WhenAll(firstScanTask, secondScanTask)` has no `.WaitAsync(TestContext.CancellationToken)`, unlike the sibling tests. MSTest's test timeout already ends a hang, so I left it out.

RESULT: DONE
