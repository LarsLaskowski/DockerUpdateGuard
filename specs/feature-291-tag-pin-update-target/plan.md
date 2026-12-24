# Plan: A pinned tag is the update target of a runtime container

Source: Issue #291 | [spec.md](spec.md)
Tier: standard — a behavior change of evaluation, scan and UI that creates, changes or removes no security control
Plan size: 18 criteria over evaluation, scan and UI in three groups; facts, test table, signatures and documentation list take over two fifths
Security areas touched: Registry and Docker Scout calls (a stored, user-chosen tag becomes the tag of a registry lookup; the clients and their checks stay unchanged); Failure messages and remote text, Logging and telemetry of external data (P5 stores and logs the registry client's message for the pinned tag, with a fixed prefix)

## Problem / root cause

The stored tag selection is read for display only; see *Problem* in [spec.md](spec.md).

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The evaluation gets no selection | `RuntimeContainerScanOrchestrator.EvaluateContainerUpdateAsync` calls `Evaluate(parsedReference, availableTags)` | confirmed |
| 2 | An older pinned tag is usually missing from the tag list | `FilterAvailableTags`, `RegistryTagQueryHelper.ShouldKeepTag` | confirmed |
| 3 | The detail page hides candidates older than the running image | `ApplicationViewService.CreateAvailableTagCandidates` → `TagCandidateViewHelper.FilterRuntimeAvailableTagCandidates` | confirmed |
| 4 | A container ID is the Engine's ID; a replacement gets a new one | `DockerInstanceClient` reads `Id`; `container-actions.md` (*recreated or removed since the scan*) | confirmed |
| 5 | `GetTagAsync` answers *not found* for a missing or malformed tag, and refuses a malformed one before any request | `DockerHubClient.GetTagAsync`, `OciRegistryClient.GetTagAsync` (`IsValidTag`) | confirmed |
| 6 | `LoadContainerTagDataAsync` drops the status of the running tag's lookup, which reuse for P4 and P5 needs | its return tuple | confirmed |
| 7 | A failed end-of-scan save discards every tracked change of the instance | `ScanRunSaver.SaveAsync` clears the change tracker | confirmed |
| 8 | A pin row gone at save time raises `DbUpdateConcurrencyException`, on SQLite as on PostgreSQL | to verify: the Tester, step 5 of G2, with the AC18 test on SQLite | unverified |
| 9 | The orchestrator tests use the real `UpdateDetectionService`, so a new interface overload breaks no double | no `Substitute.For<IUpdateDetectionService>` in `src/Tests` | confirmed |
| 10 | The files this plan edits carry no analyzer diagnostic today | *Analyzer gate* in a scratch worktree with each file touched: 0 diagnostics | confirmed |
| 11 | `HasPendingModelChanges` works without a database connection | to verify: the Tester, step 5 of G2, with the AC17 test | unverified |
| 12 | A constructor change of the orchestrator breaks its S107 suppression and about 24 test call sites | `src/GlobalSuppressions.cs`; `new RuntimeContainerScanOrchestrator(` in `src/Tests` | confirmed |
| 13 | After a failed scan the new snapshot is *Failed* and holds the earlier active finding with its candidates | `MarkSnapshotFailed`, `KeepActiveFindings` | confirmed |
| 14 | The pin service reads tracked rows from a scoped context, which lives as long as the circuit, and detaches nothing after a failed save | `RuntimeContainerTagSelectionService`, `ServiceCollectionExtensions` | confirmed |

## Tests per criterion

Files are under `src/Tests/DockerUpdateGuard.Tests/` unless a path is given.

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `PinnedUpdateEvaluatorRunningRegistryDigestIsUpToDate`, `PinnedUpdateEvaluatorRunningPinnedDigestWithoutRegistryDigestIsUpToDate`, `PinnedUpdateEvaluatorUnknownRunningDigestIsUpdateTarget`; `RuntimeContainerScanOrchestratorPinnedRunningTagCreatesNoFindingAsync` | `PinnedUpdateEvaluatorTests.cs`; `RuntimeContainerScanOrchestratorPinTests.cs` |
| AC2 | `UpdateDetectionServicePinnedIgnoresMajorUpgradePolicy`, `UpdateDetectionServicePinnedOlderTagRecommendsDowngrade`, `UpdateDetectionServicePinnedOtherVariantIsUpdateTarget`, `PinnedUpdateEvaluatorMissingRegistryDigestRecommendsPinnedDigest` | `UpdateDetectionServicePinTests.cs`; `PinnedUpdateEvaluatorTests.cs` |
| AC3 | `PinnedUpdateEvaluatorDowngradeNoteFollowsOrdering` (rows: semantic, version line `16.4`/`16.3`, running `latest` resolved to `16.4.2` with pin `16.3.1`, calendar years; without a note: higher pin, other variant, unresolvable alias, `2022-CU12-x`/`2019-CU12-x`) | `PinnedUpdateEvaluatorTests.cs` |
| AC4 | `UpdateDetectionServicePinnedTagWithMovedDigestNeedsReview`; `RuntimeContainerScanOrchestratorMovedPinConfirmedEndsReviewAsync`; `ApplicationViewServiceMovedPinCandidateIsNotSelected` | `UpdateDetectionServicePinTests.cs`; `RuntimeContainerScanOrchestratorPinTests.cs`; `ApplicationViewServicePinTests.cs` |
| AC5 | `UpdateDetectionServicePinnedTagMissingNeedsReview` (also running the pinned digest); `RuntimeContainerScanOrchestratorMissingPinnedTagKeepsPinAsync` | `UpdateDetectionServicePinTests.cs`; `RuntimeContainerScanOrchestratorPinTests.cs` |
| AC6 | `RuntimeContainerScanOrchestratorPinnedTagLookupFailureKeepsFindingsActiveAsync`, `RuntimeContainerScanOrchestratorPinnedListingFailureKeepsTodaysOutcomeAsync` (failed, not found, unsupported; no pinned lookup sent) | `RuntimeContainerScanOrchestratorPinTests.cs` |
| AC7 | `PinnedUpdateEvaluatorCandidatesStartWithPinnedTarget`, `PinnedUpdateEvaluatorCandidatesHoldPinnedTagOnceAndAtMostFifty`, `PinnedUpdateEvaluatorEmptyListingHoldsOnlyPinnedTarget`; `RuntimeContainerScanOrchestratorPinnedFindingStoresReasonPerCandidateAsync`, `RuntimeContainerScanOrchestratorPinnedTargetWithoutDigestStoresNoCandidateAsync` | `PinnedUpdateEvaluatorTests.cs`; `RuntimeContainerScanOrchestratorPinTests.cs` |
| AC8 | `RuntimeContainerScanOrchestratorPinnedAvailableVersionIsResolvedOrPinnedTagAsync` (semantic, alias, unresolvable `16.3`; P2 and P3), `RuntimeContainerScanOrchestratorPinnedMessageStartsWithPrefixAsync` (P1 to P5) | `RuntimeContainerScanOrchestratorPinTests.cs` |
| AC9 | `UpdateDetectionServiceWithoutPinMatchesUnpinnedEvaluation`; `RuntimeContainerScanOrchestratorPinForOtherRepositoryIsIgnoredAsync`, `RuntimeContainerScanOrchestratorClearedPinRestoresNormalEvaluationAsync`, `RuntimeContainerScanOrchestratorClearedPinStaysClearedAcrossReplacementAsync` | `UpdateDetectionServicePinTests.cs`; `RuntimeContainerScanOrchestratorPinTests.cs` |
| AC10 | `RuntimeContainerScanOrchestratorPinsAreReadWithOneQueryAsync`, `RuntimeContainerScanOrchestratorPinnedContainerLooksUpPinnedTagAsync`, `RuntimeContainerScanOrchestratorPinOnRunningTagSendsNoExtraLookupAsync` | `RuntimeContainerScanOrchestratorPinTests.cs` |
| AC11 | `ContainerPinAssessmentGetStateMapsSnapshot` (every state, one row per condition); `ApplicationViewServiceDetailHoldsPinState`; `RuntimeContainerDetailRenderShowsPinLineAndStateChip` | `ContainerPinAssessmentTests.cs`; `ApplicationViewServicePinTests.cs`; `RuntimeContainerDetailRenderTests.cs` |
| AC12 | `ApplicationViewServiceDetailListsOlderPinnedTarget`, `ApplicationViewServiceFailedScanKeepsOlderPinnedTargetListed` (failed snapshot without the prefix, kept pinned finding), `ApplicationViewServiceFailedScanWithoutPinHidesOlderCandidate`, `ApplicationViewServiceCandidateReadsPinnedDirectlyAfterSaving`, `ApplicationViewServiceDetailOffersPinCurrentTag` (offered, already pinned, digest unknown); `RuntimeContainerDetailRenderShowsPinButtons`, `RuntimeContainerDetailRenderWithPinWithoutCandidatesNamesClearPin`; `RuntimeContainerDetailPinCurrentTagSavesRunningTagAndDigestAsync`; `RuntimeContainerTagSelectionServiceSaveStoresTrimmedPinAndTimeAsync`, `RuntimeContainerTagSelectionServiceSaveReadsPinFreshAsync` (another context changed the pin in between; the first tag is pinned again) | `ApplicationViewServicePinTests.cs`; `RuntimeContainerDetailRenderTests.cs`; `RuntimeContainerDetailTests.cs`; `RuntimeContainerTagSelectionServiceTests.cs` |
| AC13 | the two existing failure tests of `RuntimeContainerDetailTests.cs`, with the new texts; `RuntimeContainerTagSelectionServiceFailedSaveIsNotWrittenLaterAsync` (the next save, for another container, stores only its own pin), `RuntimeContainerTagSelectionServiceFailedClearIsNotWrittenLaterAsync`, `RuntimeContainerTagSelectionServiceClearAfterFailedSaveLeavesNoPinAsync` | `RuntimeContainerDetailTests.cs`; `RuntimeContainerTagSelectionServiceTests.cs` |
| AC14 | `ApplicationViewServiceListMarksPinsOfCurrentRepositoryOnly` (marked: `Applies`, `NotChecked`, `TagMoved`, `TagMissing`; not: `None`, `OtherRepository`); `RuntimeContainersRenderShowsPinnedMarkerForPinnedContainersOnly` | `ApplicationViewServicePinTests.cs`; `RuntimeContainersRenderTests.cs` |
| AC15 | `RuntimeContainerTagSelectionServiceEffectiveTargetIsPinnedTagAndDigestAsync`, `RuntimeContainerTagSelectionServiceEffectiveTargetIsNullOutsideP2Async` (each other rule, other repository, unchecked, pre-upgrade snapshot, no pin) | `RuntimeContainerTagSelectionServiceTests.cs` |
| AC16 | `RuntimeContainerScanOrchestratorReplacementTakesPredecessorsPinAsync`, `RuntimeContainerScanOrchestratorPinDoesNotMoveAsync` (cleared pin on a known container, unpinned direct predecessor, predecessor still found, other name) | `RuntimeContainerScanOrchestratorPinTests.cs` |
| AC17 | `DockerUpdateGuardDbContextModelHasNoPendingChanges`; `RuntimeContainerScanOrchestratorSelectionFromEarlierVersionIsEvaluatedAsPinAsync` | `src/Tests/DockerUpdateGuard.Data.Tests/DockerUpdateGuardDbContextModelTests.cs`; `RuntimeContainerScanOrchestratorPinTests.cs` |
| AC18 | `RuntimeContainerScanOrchestratorPinChangedDuringScanStaysAsMadeAsync` (changed and cleared from the pinned lookup's callback), `RuntimeContainerScanOrchestratorPinClearedDuringMoveKeepsScanAsync` (row deleted just before the move is saved: only the concurrency guard passes it) | `RuntimeContainerScanOrchestratorPinTests.cs` |

## Approach

Early draft PR: no

**Evaluation (pure).** The new overload of `Evaluate` returns the two-argument result for a null pin; otherwise it
passes that result to `PinnedUpdateEvaluator`, with `MaxCandidateCount` as the limit. Rules in this order, digests
compared trimmed and ignoring case:

1. `RegistryTag` is null: P4.
2. Running digest known and equal to the registry digest, else (none reported) to the pinned digest: P1.
3. Registry digest and pinned digest both known and different: P3, details `The pinned digest was '<old>', the registry
   now reports '<new>'. Pin the tag again to confirm the new digest`.
4. Otherwise P2 with the registry digest, else the pinned one. Details `Pinned by the user on <yyyy-MM-dd>` (UTC,
   invariant), then `. This is a downgrade from '<running tag>'` where it applies.

The downgrade note tries `TryCompareVersionLineTags` first, then compares the display versions of both tags
(`ResolveDisplayVersionTag` over the available tags plus the pinned tag's registry data) with `TryCompareVersionTags`,
then as year-prefixed tags only when `IsMatchingYearPrefixedVariantFamily` and `IsMatchingYearPrefixedLine` both hold.
Candidates of P2 and P3: the pinned target with the pinned summary as `Reason`, then the unpinned candidates without the
pinned tag; of P4 the unpinned ones. Every unpinned candidate gets the unpinned summary as `Reason`. `IsPinned` is true
on every result with a pin.

**Scan.** `ProcessDiscoveredContainersAsync` calls `ContainerPinLoader.LoadAsync` before the first container and puts
the result into `RuntimeContainerScanContext.Pins`. The loader reads the instance's pins with one query. Only when a
pin belongs to a container the discovery did not find does it look at replacements: discovered containers without a
pin and without any stored snapshot. For each it takes the container ID of the latest snapshot with that name on the
instance (names compared exactly, latest chosen in memory, as `LoadPreviousSnapshotAsync` does: SQLite cannot order a
`DateTimeOffset`). If that container is not discovered and has a pin, the loader sets the row's `ContainerId` and
saves at once, before anything else is tracked. EF Core then writes that column only, so a tag changed meanwhile
survives. It catches `DbUpdateConcurrencyException` alone (the user cleared the pin), detaches the row and goes on
without a pin; any other error fails the scan as today, and the next scan is again the first one that records the
container. The scan writes no pin row afterwards, so the end save cannot fail on one.

`LoadContainerTagDataAsync` returns an internal class `RuntimeContainerTagData` (`Images/Data/`: the result of the
running tag's lookup, the listing result, the pin data) instead of a tuple; `EvaluateContainerUpdateAsync` takes it for
its two tag parameters and so stays within seven. After a successful listing, and only when the pin's
`RegistryRepositoryId` is that of the running image version, the pinned tag is looked up: the running tag's result
when both tags are equal (ordinal), else one `GetTagAsync` with the container's platform. *Succeeded* with data and
*not found* go into the evaluation; every other answer is P5: snapshot *Failed*, message `Pinned: <registry message>`
(also the scan run's message), logged with the existing `RuntimeContainerRegistryEvaluationIncomplete`, findings kept.
`ApplyUpdateAssessment` prefixes the message when `IsPinned`. `PopulateResolvedVersionTags` sets the available version
for a pinned result with a recommended tag, falling back to that tag. Candidates store `Reason ?? Summary`. 

**State of a pin.** `ContainerPinAssessment.GetState` is the only place that derives it, from the pin and the latest
snapshot: no pin `None`; other repository `OtherRepository`; `NotChecked` when the snapshot has no scan run, the pin
was saved after that run started, or the snapshot was not evaluated with a pin (its message lacks the prefix, or its
status is *Failed*); else *Manual review required* is `TagMoved` with and `TagMissing` without an available version, and
the rest `Applies`. The writer and this reader share the constant `MessagePrefix`.

Two questions, never mixed: *does the pin apply* in the spec's sense (it belongs to the current image's repository) is
`IsForCurrentImage(state)`, true for every state but `None` and `OtherRepository`; *did the latest scan confirm it as
target* (P1, P2) is the enum value `Applies`, which only the state chip and `GetEffectiveTargetAsync` use.

**UI.** `LoadManualTagSelectionAsync` loads the pin of any repository with its repository. The list's marker, the
`Pinned` chip and button of a candidate and the empty-list text that names `Clear pin` rest on `IsForCurrentImage`; a
candidate matches by tag and digest, or by tag when the pin has no digest. `LoadLatestRuntimeSnapshotAsync` includes
the scan run. `CreateAvailableTagCandidates` keeps the recommended candidate past the age filter when the snapshot was
evaluated with a pin, or when a pin for the current repository exists and the candidate has its tag (a failed scan
keeps the earlier finding, fact 13), and only then (N3). The *Update findings* table stays as it is; the candidates'
own reasons stand in the `Reason` column of *Available tag candidates* (record 0114). The list loads all pins with one query. The effective target is
the recommended image version of the snapshot's active *runtime image update* finding, returned only for `Applies` with
*Update available*.

**Pin service.** Its context lives as long as the circuit (fact 14). Save and clear read the snapshot without tracking
and detach every tracked `RuntimeContainerTagSelection` in a `finally`, through one shared private helper, so each call
reads the stored row afresh and a failed write is never repeated by a later save. `GetEffectiveTargetAsync` reads
without tracking.

Layout of *Available tag candidates*: panel header buttons `Pin current tag` (when `CanPinCurrentTag`), then `Clear pin`
(when a pin exists), both outlined like today's. Then the muted line of S8, the state chip (`Applies` info, `TagMoved`
and `TagMissing` warning, the others neutral), for `OtherRepository` the sentence of E1 as a muted line, then the
existing content. Runtime Containers: chip `Pinned` (info) directly after the status chip, before the version.
The names of the service, its save and clear methods, the logged actions and the table stay.

## Options considered

1. **Store the pin's state in a new column or table** — explicit, but the issue rules out a migration, and the state is a
   function of the pin and the latest snapshot. Lost (record 0113).
2. **Move a pin after the scan's save, or within it** — within it a pin cleared meanwhile fails the save of the whole
   instance (fact 7); after it a crash between both saves loses the pin for good. Lost against moving before the scan.
3. **Add the pinned tag to the tag list and filter the evaluation** — the rules would still drop older tags and other
   variants, and *not found* could not be told from *not listed*. Lost (record 0111).
4. **A new injected service for the pins** — a 14th constructor parameter (fact 12). Lost against static helpers.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| Host, `Images/` | `UpdateDetectionService`, `IUpdateDetectionService`, `RuntimeContainerScanOrchestrator`, `UpdateCandidateData`, `UpdateEvaluationResult`, `RuntimeContainerScanContext` | see *Approach* |
| Host, `Images/` | `PinnedUpdateEvaluator`, `ContainerPinAssessment`, `ContainerPinLoader`, `UpdatePinData`, `RuntimeContainerTagData`, `ContainerPinState` | new |
| Host, `UI/` | `ApplicationViewService`, `RuntimeContainerTagSelectionService` and its interface, `RuntimeContainerDetailViewData`, `RuntimeContainerListItemData` | see *Approach* |
| Host, `UI/` | `ContainerUpdateTargetData` | new |
| Host, `Components/Pages/` | `RuntimeContainerDetail.razor`, `RuntimeContainerDetail.razor.cs`, `RuntimeContainers.razor` | texts, chip, buttons, marker |

`DockerUpdateGuard.Data` stays unchanged.

## Signatures (for the Dev's skeleton)

G1, `Images/`:

- `UpdateEvaluationResult Evaluate(ImageReference currentImage, IReadOnlyList<DockerHubTagData> availableTags, UpdatePinData? pin)`
- `public class UpdatePinData` with the properties `Tag` (string), `Digest` (nullable string), `PinnedAtUtc`
  (DateTimeOffset) and `RegistryTag` (nullable DockerHubTagData; null: not found)
- `internal static class PinnedUpdateEvaluator` with `public static UpdateEvaluationResult Evaluate(ImageReference currentImage, IReadOnlyList<DockerHubTagData> availableTags, UpdatePinData pin, UpdateEvaluationResult unpinnedResult, int maximumCandidateCount)`
- a nullable string `Reason` on the candidate class and a bool `IsPinned` on the evaluation result

G2, `Images/`:

- `public enum ContainerPinState`: None (0), NotChecked, Applies, TagMoved, TagMissing, OtherRepository
- `internal static class ContainerPinAssessment` with the public string constant `MessagePrefix` ("Pinned: "),
  `public static bool IsEvaluatedWithPin(ContainerSnapshot snapshot)`,
  `public static bool IsForCurrentImage(ContainerPinState state)` and
  `public static ContainerPinState GetState(RuntimeContainerTagSelection? pin, ContainerSnapshot snapshot)`
- `internal static class ContainerPinLoader` with `public static Task<IReadOnlyDictionary<string, RuntimeContainerTagSelection>> LoadAsync(DockerUpdateGuardDbContext dbContext, Guid dockerInstanceId, IReadOnlyList<RuntimeContainerDescriptor> containers, CancellationToken cancellationToken)`
- a settable `Pins` on the scan context: read-only dictionary of the pins by container ID, empty by default

G3, `UI/`:

- `public class ContainerUpdateTargetData` with `Tag` (string) and `Digest` (nullable string)
- `Task<ContainerUpdateTargetData?> GetEffectiveTargetAsync(Guid dockerInstanceId, string containerId, CancellationToken cancellationToken = default)`
- `public RuntimeContainerTagSelectionService(DockerUpdateGuardDbContext dbContext, TimeProvider timeProvider)`
- on the detail view data: `PinState` (the enum), `PinnedRepository` and `CurrentDigest` (nullable strings) and
  `CanPinCurrentTag` (bool); on the list item: `IsPinned` (bool)

The skeleton holds the enum, the data properties and the constructor for real. The service is registered already.

## Test files

New: `PinnedUpdateEvaluatorTests.cs`, `UpdateDetectionServicePinTests.cs`, `ContainerPinAssessmentTests.cs`,
`RuntimeContainerScanOrchestratorPinTests.cs`, `ApplicationViewServicePinTests.cs`,
`RuntimeContainerTagSelectionServiceTests.cs` (EF Core InMemory, since the service orders snapshots in the query) and
`DockerUpdateGuardDbContextModelTests.cs` (the design-time factory's context). The scan's tests use `SqliteTestDatabase`
and a new command interceptor `TagSelectionCommandInterceptor` (`Helper/`): it counts the reads of the pin table (AC10)
and, when armed, deletes the row just before its update (AC18). The service's tests keep one context over several
calls, as a circuit does, and use a new `TagSelectionWriteFailingInterceptor` (`Helper/`, a `SaveChangesInterceptor`)
that fails one save writing a pin when armed.

Existing test code: no test constructs `RuntimeContainerTagSelectionService`, and no other signature changes. The
Tester adapts in step 5 of G3 the assertions on the old texts (`Manual tag preference`, `Selected`, `Select`, `Saved`,
`Clear selection`, both failure texts) in `RuntimeContainerDetailRenderTests.cs` and `RuntimeContainerDetailTests.cs`; a
button is then found by its exact text, since `Pin` is part of `Pinned` and `Pin current tag`.

Files no unit test can cover: none.

## Areas

- `docs/areas/update-detection.md` (+730 words)
- `docs/areas/web-ui.md` (-5 words): it stands at 4998 of 5000, so the edited rows get shorter
- `docs/areas/detail-pages.md` (+190 words)
- `docs/areas/list-pages.md` (+30 words)
- `docs/areas/container-actions.md` (+45 words)

## Documentation updates

By the Dev in G3, against the green code; `docs/UNIT_TESTS.md` by the Tester:

- `docs/areas/update-detection.md`: *Scope*; *Manual tag selection* becomes *Pinned tag* (when it applies, moving to a
  replacement, states, effective target); a new *Pinned evaluation* after *Major-upgrade policy* with P1 to P5 and the
  downgrade comparison; *Alias resolution*'s sentence on the available update version; *Input of an evaluation* (the
  direct lookup); the statement that the policy applies to rules 3 and 6; that
  an older pinned alias (`16.3` under a running `16.4.2`) usually cannot be resolved, because the tag list holds no
  older version, and then has no downgrade note and shows itself as the available version; the assessment table (*Manual review
  required*, *Failed*) and the prefix; the candidates' reason, rank and *recommended* flag; *Limits and errors*; the
  *Known gaps* section goes; *Related decisions* gets 0111 to 0113; *Not here*.
- `docs/areas/web-ui.md`: the *Select / Clear selection* row of *Actions* and the two rows of the failure table.
- `docs/areas/detail-pages.md`: item 3 of *Main column* and the sentence on a list without candidates; in item 2 of the
  image pages' *Main column* the reason is the finding's summary on these pages (they have no pins), while a pinned
  container's finding has candidates with a reason of their own, shown under *Available tag candidates*; in *Related
  decisions* the same correction in the line of 0092, and a line for 0114.
- `docs/areas/README.md`: in the row of Update detection `manual tag selection` becomes `pinned tag`.
- `docs/areas/list-pages.md`: the *Update* column of Runtime Containers.
- `docs/areas/container-actions.md`: a later update action reads the effective target; no action uses it yet.
- `docs/ARCHITECTURE.md`: the `RuntimeContainerTagSelection` row of the entity table and the scan's flow where it lists the
  tag lookups.
- `docs/UNIT_TESTS.md` (Test doubles +40 words): `TagSelectionCommandInterceptor`, `TagSelectionWriteFailingInterceptor`.

Swept and left unchanged, because their statement about the stored selection stays true: `hosting.md`,
`image-catalog.md`, `scan-engine.md`.

## Architecture check

- *Update evaluation and tag comparison perform no I/O*: kept; the evaluator receives plain data (N2).
- *Conservative major-upgrade gating*: unchanged for the normal evaluation. A pin overrides it by the Product
  Manager's decision in the issue (record 0111).
- *One write path for the catalog*: kept; the recommended version still goes through `IImageCatalogRepository`.
- *One scanning instance*: moves run under the existing lock of the Docker instance.

## Security considerations

- The stored tag reaches a request path only through `GetTagAsync`, which checks it against the tag grammar and
  refuses a malformed one without a request (fact 5); such a pin ends in P4. Registry and repository of the lookup are
  those of the running image, never of the pin, so a pin cannot direct a request elsewhere.
- [x] No limits: no new parser. Tag (200) and digest (255) keep their stored lengths; the message holds one tag and two
  digests at most and fits 2000 characters.
- [x] Exceptions that can reach a user: P5 shows the registry client's fixed message; a failed save or clear shows
  `FailureReason.FromException`; `DbUpdateConcurrencyException` is caught and shown nowhere.
- Tags and digests are rendered as text by Blazor. No container action is triggered.

## Decision records

- `docs/decisions/0111-a-pinned-tag-replaces-the-update-target-and-the-major-upgrade-policy.md` (Proposed)
- `docs/decisions/0112-a-pin-moves-to-the-direct-replacement-of-its-container-by-name.md` (Proposed)
- `docs/decisions/0113-the-state-of-a-pin-is-derived-from-the-latest-snapshot.md` (Proposed)
- `docs/decisions/0114-a-pinned-findings-other-candidates-show-their-reason-only-in-the-available-tag-candidates-panel.md`
  (Proposed; amends the released 0092, which stays unedited)

## Challenge

- M1 (the plan breaks record 0092): accepted. Record 0114 amends 0092: the *Update findings* table keeps its chips, and
  the own reasons stand in the panel on the same page. A second place in the table would repeat one sentence up to 49
  times. Both passages of `detail-pages.md` are corrected.
- m1 (two meanings of *applies*): accepted. `IsForCurrentImage` answers the spec's question, the enum value `Applies`
  only the chip's and the effective target's; the AC14 test covers all six states, an AC12 test the moment after saving.
- m2 (older pinned target vanishes after a failed scan): accepted; the second condition in *UI*, with a test for each
  side (kept with the pin, hidden without one).
- m3 (circuit-long context): accepted; *Pin service*. One correction: `Clear pin` after a failed first save writes
  nothing even today, since its query finds no row and it returns before saving. That test is kept as the user's view,
  but the tests that fail without the detaching are the save for another container and the failed clear.
- m4 (downgrade note of an older alias): accepted; the test row uses running `latest`, and `update-detection.md` states
  the limit. E8 and AC3 hold as worded.
- m5 (`docs/areas/README.md`): accepted; added to *Documentation updates*.

## Security review

- Areas missing in *Security areas touched*: fixed; the line names *Failure messages and remote text* and *Logging and
  telemetry of external data*. P5 stores and logs the message
  on the path of today's failed tag lookups.

## Out of scope / follow-ups

- The Portainer update action: #474. No new issue.
