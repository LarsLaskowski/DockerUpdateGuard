Issue #626 is tier `patch`. I wrote no `plan.md`. The text below is the result for `result.md`. The change is about 5 lines in one test file, stays well under `PATCH_MAX_LINES` (30) and touches no production code.

**Tier:** `patch`. One `Task.Delay` in a test is replaced by the existing `ScanLockObserver` helper. This changes no production logic, adds no dependency, permission or schema, and touches no security area, CI or build file. Security areas touched: none.

**Grouping:** one issue, no Triage groups to confirm.

**Verified facts** (all checked by reading the code):
- F1: `src/Tests/DockerUpdateGuard.Tests/ImageScanOrchestratorTests.cs:1607`, in `ImageScanOrchestratorScanAsyncConcurrentRunsForSameObservedImageAreSerializedAsync`, runs `await Task.Delay(100, TestContext.CancellationToken).ConfigureAwait(false);` before `Assert.AreEqual(1, Volatile.Read(ref resolveCallCount), ...)`. It is the only `Task.Delay` in the file. Status: confirmed.
- F2: `ImageScanOrchestrator.ScanAsync` (`src/DockerUpdateGuard/Images/ImageScanOrchestrator.cs:849`) takes `ObservedImageScanLocks.WaitAsync(observedImageId, ...)`. The key is the observed image id, which the test already holds as `observedImageId`. `ObservedImageScanLocks` is `internal static KeyedScanLock`. The test project can already see it: line 1697 of the same file uses it. Status: confirmed.
- F3: `KeyedScanLock.WaitAsync` raises the key's reference count (`AcquireReference`) before it awaits the semaphore. While the first scan is held inside `ResolveAsync` (`releaseFirstResolve`), a reference count of 2 therefore means the second scan is queued behind the holder. `ScanLockObserver.WaitUntilWaitingAsync(KeyedScanLock, Guid, Task, CancellationToken)` in `src/Tests/DockerUpdateGuard.Tests/Helper/ScanLockObserver.cs` waits for exactly that condition (or the run's completion). It never waits on the clock. Status: confirmed.
- F4: The helper's namespace is `DockerUpdateGuard.Tests.Helper`. The test file does not import it yet. Status: confirmed.
- F5: The test assembly has `[assembly: DoNotParallelize]` (`MSTestSettings.cs`), and every test keys the static registry with its own new Guid, so no other test raises this key's count. Status: confirmed.
- F6: The same pattern is already used, with this call layout, in `RuntimeContainerScanOrchestratorTests.cs:2800` and `VulnerabilityEnrichmentServiceTests.cs:2813`. Status: confirmed.

**Exact edits** (Orchestrator, all in `src/Tests/DockerUpdateGuard.Tests/ImageScanOrchestratorTests.cs`):
1. Add `using DockerUpdateGuard.Tests.Helper;` directly after `using DockerUpdateGuard.Tests.Data;` (line 12), in the own-project using group.
2. Replace line 1607 (`await Task.Delay(100, TestContext.CancellationToken).ConfigureAwait(false);`) with:
```
await ScanLockObserver.WaitUntilWaitingAsync(ImageScanOrchestrator.ObservedImageScanLocks, observedImageId, secondScanTask, TestContext.CancellationToken)
                      .ConfigureAwait(false);

Assert.IsFalse(secondScanTask.IsCompleted, "The second scan of the observed image must wait while the first one holds its scan lock");
```
   Keep the existing `Assert.AreEqual(1, Volatile.Read(ref resolveCallCount), ...)` after it unchanged. Following *Blank Lines Between Statement Types*, keep one blank line between the awaited call and the asserts. *Format* settles the layout.

**Acceptance criteria:**
- AC1: `ImageScanOrchestratorTests.cs` contains no `Task.Delay` and no `Thread.Sleep`. Check: `grep -nE "Task\.Delay|Thread\.Sleep" src/Tests/DockerUpdateGuard.Tests/ImageScanOrchestratorTests.cs` returns nothing. Reviewer.
- AC2: `ImageScanOrchestratorScanAsyncConcurrentRunsForSameObservedImageAreSerializedAsync` waits until the second scan is queued on `ImageScanOrchestrator.ObservedImageScanLocks` for `observedImageId`, through `ScanLockObserver.WaitUntilWaitingAsync`. It then asserts that the second scan has not completed and that `resolveCallCount` is still 1, and it passes. Covered by: that test itself, under *Test (project)* for `DockerUpdateGuard.Tests`.

**Tests / checks per edit:**
- Edit 1 is covered by the Build in the gates.
- Edit 2 is covered by the test named in AC2 plus the AC1 grep.

**Gates:** the *test code only* row of *Gates of a patch*: *Format check*, *Analyzer gate*, *Test (project)* for `src/Tests/DockerUpdateGuard.Tests`.

**Documentation updates:** none. `docs/UNIT_TESTS.md` already lists `ScanLockObserver` (line 85) and the timing rule. A test-only change needs no changelog entry.

**Decision records:** none; this does not meet the threshold.

**Options considered:** one option. The issue names the existing project helper, and the sibling tests use it for the same purpose. A `TaskCompletionSource` hook in production code would change product code for a test, which is not warranted.

**Related observation (not in scope, no issue proposed):** the test's final `Task.WhenAll(firstScanTask, secondScanTask)` has no `.WaitAsync(TestContext.CancellationToken)`, unlike the sibling tests. MSTest's test timeout already ends a hang, so I left it out.

RESULT: DONE
